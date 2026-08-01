using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using DocGen.Core.Interfaces;

namespace DocGen.Infrastructure.Services;

public partial class PlaceholderExtractor : IPlaceholderExtractor
{
    private static readonly XNamespace W =
        "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    // Accepts any casing: {{FullName}}, {{FULL_NAME}}, {{fullname}}, {{JoiningDate}}
    // 1–60 characters, letters / digits / underscores only.
    [GeneratedRegex(@"\{\{([A-Za-z][A-Za-z0-9_]{0,59})\}\}",
        RegexOptions.Compiled, matchTimeoutMilliseconds: 3000)]
    private static partial Regex PlaceholderRegex();

    public List<string> Extract(byte[] fileContent, string mimeType)
    {
        if (fileContent is null || fileContent.Length == 0) return [];

        var found = new HashSet<string>(StringComparer.Ordinal);

        using var ms  = new MemoryStream(fileContent);
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);

        foreach (var entry in zip.Entries)
        {
            if (!IsRelevantPart(entry.FullName)) continue;
            try
            {
                using var stream = entry.Open();
                ScanForPlaceholders(ReassembleAllParagraphs(XDocument.Load(stream)), found);
            }
            catch { }
        }

        return [.. found.OrderBy(x => x)];
    }

    private static bool IsRelevantPart(string fullName)
    {
        var n = fullName.ToLowerInvariant();
        return n.EndsWith(".xml") && n.StartsWith("word/") &&
               (n == "word/document.xml"
             || n.StartsWith("word/header")
             || n.StartsWith("word/footer")
             || n == "word/footnotes.xml"
             || n == "word/endnotes.xml");
    }

    private static string ReassembleAllParagraphs(XDocument doc)
    {
        var sb = new StringBuilder();
        foreach (var para in doc.Descendants(W + "p"))
        {
            sb.Append(string.Concat(para.Descendants(W + "t").Select(t => t.Value)));
            sb.Append('\n');
        }
        return sb.ToString();
    }

    private static void ScanForPlaceholders(string text, HashSet<string> found)
    {
        try
        {
            foreach (Match m in PlaceholderRegex().Matches(text))
                found.Add(m.Groups[1].Value);   // stored exactly as written in the template
        }
        catch (RegexMatchTimeoutException) { }
    }
}
