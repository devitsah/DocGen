using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using DocGen.Core.DTOs;
using DocGen.Core.Entities;
using DocGen.Core.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace DocGen.Infrastructure.Services;

public partial class DocumentService(
    ITemplateRepository   templateRepo,
    IDocumentRepository   documentRepo,
    ILibreOfficeConverter libreOffice,
    IPlaceholderResolver  resolver) : IDocumentService
{
    private static readonly XNamespace W    = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace Xml  = "http://www.w3.org/XML/1998/namespace";
    private static readonly XNamespace Rels = "http://schemas.openxmlformats.org/package/2006/relationships";

    [GeneratedRegex(@"\{\{([A-Z][A-Z0-9_]{1,59})\}\}",
        RegexOptions.Compiled, matchTimeoutMilliseconds: 3000)]
    private static partial Regex PlaceholderScanRegex();

    static DocumentService() => QuestPDF.Settings.License = LicenseType.Community;

    // ── Main Generate ─────────────────────────────────────────────────────────

    public async Task<GenerateDocumentResponse> GenerateAsync(
        GenerateDocumentRequest request, Guid userId)
    {
        var template = await templateRepo.GetByIdAsync(request.TemplateId, userId)
            ?? throw new KeyNotFoundException($"Template {request.TemplateId} not found.");

        // SelectedRows is already Dictionary<string, string>  tableName → primaryKeyValue
        // Generic — works for any table, no hardcoded entity names.
        var resolvedValues = await resolver.ResolveAsync(template, request.SelectedRows, userId);

        var templateKeys = template.Placeholders.Select(p => p.PlaceholderKey).ToHashSet();

        var missingValues = templateKeys
            .Where(k => !resolvedValues.TryGetValue(k, out var v) || string.IsNullOrEmpty(v))
            .OrderBy(k => k).ToList();

        var filteredValues = resolvedValues
            .Where(kv => templateKeys.Contains(kv.Key))
            .ToDictionary(kv => kv.Key, kv => kv.Value);

        var processedDocx  = ReplaceInDocx(template.FileContent, filteredValues);
        var unresolvedKeys = ScanForRemainingPlaceholders(processedDocx);

        var (outputBytes, contentType, ext) = request.OutputFormat.ToUpperInvariant() switch
        {
            "PDF" => (ConvertToPdf(processedDocx), "application/pdf", "pdf"),
            "DOC" => (processedDocx, "application/msword", "doc"),
            _     => (processedDocx,
                      "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                      "docx")
        };

        var success      = unresolvedKeys.Count == 0;
        var errorMessage = success ? null : $"{unresolvedKeys.Count} placeholder(s) could not be resolved.";

        var doc = await documentRepo.CreateAsync(new GeneratedDocument
        {
            TemplateId   = request.TemplateId,
            UserId       = userId,
            OutputFormat = request.OutputFormat.ToUpper(),
            Success      = success,
            ErrorMessage = errorMessage
        });

        var fileName = Path.GetFileNameWithoutExtension(template.FileName) + $"_{doc.Id}.{ext}";
        return new GenerateDocumentResponse(doc.Id, fileName, contentType, outputBytes, success, errorMessage);
    }

    // ── History ───────────────────────────────────────────────────────────────

    public async Task<List<GenerationHistoryDto>> GetHistoryAsync(
        Guid userId, Guid? templateId = null, int limit = 50)
    {
        var records = templateId.HasValue
            ? await documentRepo.GetHistoryByTemplateAsync(templateId.Value, userId, limit)
            : await documentRepo.GetRecentHistoryAsync(userId, limit);

        return records.Select(d => new GenerationHistoryDto(
            d.Id,
            d.TemplateId,
            d.Template?.Name ?? "Unknown",
            d.OutputFormat,
            d.CreatedAt,
            d.Success,
            d.ErrorMessage
        )).ToList();
    }

    // ── Post-Generation Verification ─────────────────────────────────────────

    private static List<string> ScanForRemainingPlaceholders(byte[] docxBytes)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            using var ms  = new MemoryStream(docxBytes);
            using var zip = new ZipArchive(ms, ZipArchiveMode.Read);

            foreach (var entry in zip.Entries)
            {
                var n = entry.FullName.ToLowerInvariant();
                if (!n.EndsWith(".xml") || !n.StartsWith("word/")) continue;

                using var stream = entry.Open();
                using var reader = new StreamReader(stream);
                var xml = reader.ReadToEnd();

                try
                {
                    foreach (Match m in PlaceholderScanRegex().Matches(xml))
                        found.Add(m.Groups[1].Value);
                }
                catch (RegexMatchTimeoutException) { }
            }
        }
        catch { }
        return [.. found.OrderBy(k => k)];
    }

    // ── PDF Conversion ────────────────────────────────────────────────────────

    private byte[] ConvertToPdf(byte[] docxBytes)
    {
        var pdf = libreOffice.ConvertToPdf(docxBytes);
        return pdf ?? ConvertToPdfFallback(docxBytes);
    }

    // ── DOCX Replacement ──────────────────────────────────────────────────────

    private static byte[] ReplaceInDocx(byte[] source, Dictionary<string, string> values)
    {
        using var inMs  = new MemoryStream(source);
        using var outMs = new MemoryStream(source.Length);

        using (var inZip  = new ZipArchive(inMs,  ZipArchiveMode.Read))
        using (var outZip = new ZipArchive(outMs, ZipArchiveMode.Create))
        {
            foreach (var entry in inZip.Entries)
            {
                var outEntry = outZip.CreateEntry(entry.FullName, CompressionLevel.NoCompression);
                using var inStream  = entry.Open();
                using var outStream = outEntry.Open();

                if (IsProcessablePart(entry.FullName))
                    outStream.Write(ProcessXmlPart(inStream, values));
                else
                    inStream.CopyTo(outStream);
            }
        }

        return outMs.ToArray();
    }

    private static bool IsProcessablePart(string fullName)
    {
        var n = fullName.ToLowerInvariant();
        if (!n.EndsWith(".xml") || !n.StartsWith("word/")) return false;
        return n == "word/document.xml"
            || n.StartsWith("word/header")
            || n.StartsWith("word/footer")
            || n == "word/footnotes.xml"
            || n == "word/endnotes.xml";
    }

    private static byte[] ProcessXmlPart(Stream stream, Dictionary<string, string> values)
    {
        XDocument doc;
        try   { doc = XDocument.Load(stream, LoadOptions.PreserveWhitespace); }
        catch { return ReadAllBytes(stream); }

        ProcessAllParagraphs(doc, values);

        using var ms = new MemoryStream();
        doc.Save(ms, SaveOptions.DisableFormatting);
        return ms.ToArray();
    }

    private static void ProcessAllParagraphs(XDocument doc, Dictionary<string, string> values)
    {
        foreach (var para in doc.Descendants(W + "p").ToList())
        {
            var allText = string.Concat(para.Descendants(W + "t").Select(t => t.Value));
            if (!allText.Contains("{{")) continue;
            if (!values.Keys.Any(k => allText.Contains($"{{{{{k}}}}}"))) continue;

            // Pass 1 — replace in each run individually (preserves inline formatting)
            foreach (var run in para.Descendants(W + "r").ToList())
            {
                var tEl = run.Element(W + "t");
                if (tEl is null || !tEl.Value.Contains("{{")) continue;
                var newVal = ApplyValues(tEl.Value, values);
                if (newVal == tEl.Value) continue;
                tEl.Value = newVal;
                if (newVal.Length > 0 && (newVal[0] == ' ' || newVal[^1] == ' '))
                    tEl.SetAttributeValue(Xml + "space", "preserve");
                else
                    tEl.Attribute(Xml + "space")?.Remove();
            }

            // Pass 2 — merge-replace for split placeholders
            var textAfterPass1 = string.Concat(para.Descendants(W + "t").Select(t => t.Value));
            if (!values.Keys.Any(k => textAfterPass1.Contains($"{{{{{k}}}}}"))) continue;

            var replaced = ApplyValues(textAfterPass1, values);
            var rPr      = para.Descendants(W + "r").FirstOrDefault()?.Element(W + "rPr");

            para.Descendants(W + "r")
                .Where(r => !r.Descendants(W + "drawing").Any() && !r.Descendants(W + "pict").Any())
                .ToList().ForEach(r => r.Remove());

            para.Elements()
                .Where(e => e.Name != W + "pPr"
                         && e.Name != W + "bookmarkStart"
                         && e.Name != W + "bookmarkEnd"
                         && e.Name != W + "proofErr"
                         && e.Name != W + "permStart"
                         && e.Name != W + "permEnd"
                         && !e.Descendants(W + "drawing").Any()
                         && !e.Descendants(W + "pict").Any()
                         && !e.HasElements
                         && string.IsNullOrWhiteSpace(e.Value))
                .ToList().ForEach(e => e.Remove());

            var newRun = new XElement(W + "r");
            if (rPr != null) newRun.Add(new XElement(rPr));
            var tElem = new XElement(W + "t", replaced);
            if (replaced.Length > 0 && (replaced[0] == ' ' || replaced[^1] == ' '))
                tElem.SetAttributeValue(Xml + "space", "preserve");
            newRun.Add(tElem);
            para.Add(newRun);
        }
    }

    private static string ApplyValues(string text, Dictionary<string, string> values)
    {
        foreach (var (key, val) in values)
            text = text.Replace($"{{{{{key}}}}}", val ?? string.Empty);
        return text;
    }

    private static byte[] ReadAllBytes(Stream stream)
    {
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    // ── QuestPDF Fallback ─────────────────────────────────────────────────────

    private static byte[] ConvertToPdfFallback(byte[] docxBytes)
    {
        var (items, imageMap) = ExtractDocumentContent(docxBytes);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.MarginTop(72); page.MarginBottom(72);
                page.MarginLeft(80); page.MarginRight(80);
                page.DefaultTextStyle(t => t.FontSize(11).FontFamily("Arial").LineHeight(1.6f));

                page.Content().Column(col =>
                {
                    col.Spacing(0);
                    foreach (var item in items)
                    {
                        switch (item)
                        {
                            case TextParagraph tp:
                                if (string.IsNullOrWhiteSpace(tp.Text)) { col.Item().Height(10); break; }
                                col.Item().PaddingBottom(4).Text(txt =>
                                {
                                    var span = txt.Span(tp.Text);
                                    if (tp.IsBold) span.Bold();
                                    if (tp.FontSize > 0 && Math.Abs(tp.FontSize - 11f) > 0.5f)
                                        span.FontSize(tp.FontSize);
                                });
                                break;
                            case ImageParagraph ip when imageMap.TryGetValue(ip.RelId, out var img):
                                try
                                {
                                    col.Item().PaddingBottom(6)
                                       .MaxWidth(ip.WidthEmu > 0 ? (float)(ip.WidthEmu / 914400.0 * 96) : 400)
                                       .Image(img);
                                }
                                catch { }
                                break;
                        }
                    }
                });
            });
        }).GeneratePdf();
    }

    private abstract record DocItem;
    private record TextParagraph(string Text, bool IsBold, float FontSize) : DocItem;
    private record ImageParagraph(string RelId, long WidthEmu, long HeightEmu) : DocItem;

    private static (List<DocItem>, Dictionary<string, byte[]>) ExtractDocumentContent(byte[] bytes)
    {
        var items    = new List<DocItem>();
        var imageMap = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var ms  = new MemoryStream(bytes);
            using var zip = new ZipArchive(ms, ZipArchiveMode.Read);

            var mediaByName = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in zip.Entries.Where(e =>
                e.FullName.StartsWith("word/media/", StringComparison.OrdinalIgnoreCase)))
            {
                using var es = entry.Open();
                mediaByName[Path.GetFileName(entry.FullName)] = ReadAllBytesStatic(es);
            }

            var relsEntry = zip.GetEntry("word/_rels/document.xml.rels");
            if (relsEntry != null)
            {
                using var rs = relsEntry.Open();
                foreach (var rel in XDocument.Load(rs).Descendants(Rels + "Relationship"))
                {
                    var id     = rel.Attribute("Id")?.Value;
                    var target = rel.Attribute("Target")?.Value;
                    if (id != null && target != null &&
                        mediaByName.TryGetValue(Path.GetFileName(target), out var img))
                        imageMap[id] = img;
                }
            }

            var docEntry = zip.GetEntry("word/document.xml");
            if (docEntry is null) return (items, imageMap);

            using var docStream = docEntry.Open();
            foreach (var para in XDocument.Load(docStream).Descendants(W + "p"))
            {
                var drawing = para.Descendants(W + "drawing").FirstOrDefault();
                if (drawing != null)
                {
                    var blip  = drawing.Descendants().FirstOrDefault(e => e.Name.LocalName == "blip");
                    var relId = blip?.Attributes().FirstOrDefault(a => a.Name.LocalName == "embed")?.Value;
                    var ext   = drawing.Descendants().FirstOrDefault(e => e.Name.LocalName == "extent");
                    long.TryParse(ext?.Attribute("cx")?.Value, out var cx);
                    long.TryParse(ext?.Attribute("cy")?.Value, out var cy);
                    if (relId != null) items.Add(new ImageParagraph(relId, cx, cy));
                    continue;
                }

                var sb       = new StringBuilder();
                bool isBold  = para.Element(W + "pPr")?.Element(W + "rPr")?.Element(W + "b") != null;
                float fontSize = 11f;

                foreach (var run in para.Descendants(W + "r"))
                {
                    var rPr = run.Element(W + "rPr");
                    if (rPr != null)
                    {
                        if (rPr.Element(W + "b") != null) isBold = true;
                        var sz = rPr.Element(W + "sz") ?? rPr.Element(W + "szCs");
                        if (sz != null && float.TryParse(
                                sz.Attributes().FirstOrDefault(a => a.Name.LocalName == "val")?.Value,
                                out var v))
                            fontSize = v / 2f;
                    }
                    foreach (var t  in run.Elements(W + "t"))  sb.Append(t.Value);
                    foreach (var br in run.Elements(W + "br")) sb.Append('\n');
                }
                items.Add(new TextParagraph(sb.ToString(), isBold, fontSize));
            }
        }
        catch { }
        return (items, imageMap);
    }

    private static byte[] ReadAllBytesStatic(Stream stream)
    {
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }
}
