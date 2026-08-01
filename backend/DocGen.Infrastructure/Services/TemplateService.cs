using DocGen.Core.DTOs;
using DocGen.Core.Entities;
using DocGen.Core.Interfaces;
using DocGen.Core.Utils;
using Microsoft.Extensions.Configuration;

namespace DocGen.Infrastructure.Services;

public class TemplateService(
    ITemplateRepository   repo,
    IPlaceholderExtractor extractor,
    IDbSchemaService      schema,
    IConfiguration        config) : ITemplateService
{
    public async Task<List<TemplateDto>> GetAllAsync(Guid userId)
    {
        var templates = await repo.GetAllAsync(userId);
        return templates.Select(ToDto).ToList();
    }

    public async Task<TemplateDto?> GetByIdAsync(Guid id, Guid userId)
    {
        var t = await repo.GetByIdAsync(id, userId);
        return t is null ? null : ToDto(t);
    }

    public async Task<TemplateDto> UploadAsync(
        Stream fileStream, string fileName, string mimeType,
        string name, string? description, Guid userId)
    {
        using var ms = new MemoryStream();
        await fileStream.CopyToAsync(ms);
        var bytes = ms.ToArray();

        var keys = extractor.Extract(bytes, mimeType);

        // Load DB column types from the primary data table generically
        var primaryTable = config["DocGen:PrimaryDataTable"] ?? string.Empty;
        var columnTypes  = string.IsNullOrWhiteSpace(primaryTable)
            ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            : await schema.GetColumnTypesAsync(primaryTable);

        var template = new Template
        {
            UserId      = userId,
            Name        = name,
            Description = description,
            FileName    = fileName,
            FileContent = bytes,
            MimeType    = mimeType,
            Placeholders = keys.Select((k, i) => new TemplatePlaceholder
            {
                PlaceholderKey = k,
                DisplayLabel   = ToLabel(k),
                FieldType      = ResolveFieldType(k, columnTypes),
                SortOrder      = i,
                IsRequired     = true
            }).ToList()
        };

        var saved = await repo.CreateAsync(template);
        return ToDto(saved);
    }

    public Task DeleteAsync(Guid id, Guid userId) => repo.DeleteAsync(id, userId);

    // ── Helpers ───────────────────────────────────────────────────────────────

    internal static TemplateDto ToDto(Template t) => new(
        t.Id,
        t.Name,
        t.Description,
        t.FileName,
        t.MimeType,
        t.CreatedAt,
        t.Placeholders
            .OrderBy(p => p.SortOrder)
            .Select(p => new PlaceholderDto(
                p.Id,
                p.PlaceholderKey,
                p.DisplayLabel,
                p.FieldType,
                p.IsRequired,
                p.SortOrder))
            .ToList()
    );

    private static string ToLabel(string key) =>
        string.Join(" ", key.Split('_')
            .Where(w => w.Length > 0)
            .Select(w => char.ToUpper(w[0]) + w[1..].ToLower()));

    /// <summary>
    /// First tries to match the placeholder key against actual DB column types.
    /// Falls back to keyword inference if no DB column matches.
    /// </summary>
    private static string ResolveFieldType(string key, Dictionary<string, string> columnTypes)
    {
        var normalizedKey = PlaceholderNormalizer.Normalize(key);

        if (columnTypes.TryGetValue(normalizedKey, out var dbType))
            return MapDbTypeToFieldType(dbType);

        return InferFieldType(key);
    }

    /// <summary>
    /// Maps PostgreSQL data_type from information_schema to a FieldType.
    /// </summary>
    private static string MapDbTypeToFieldType(string dbType) =>
        dbType.ToLowerInvariant() switch
        {
            "date"
            or "timestamp without time zone"
            or "timestamp with time zone"
            or "time without time zone"
            or "time with time zone"    => "date",

            "integer"
            or "bigint"
            or "smallint"
            or "numeric"
            or "decimal"
            or "real"
            or "double precision"       => "number",

            "bytea"
            or "oid"                    => "image",

            _                           => "text"
        };

    /// <summary>
    /// Keyword-based fallback when no DB column matches the placeholder key.
    /// </summary>
    private static string InferFieldType(string key)
    {
        var normalized = key.Replace("_", "").ToUpperInvariant();

        if (normalized.Contains("DATE") || normalized.Contains("DOB")
            || normalized.Contains("DOJ") || normalized.Contains("SINCE")
            || normalized.Contains("UNTIL"))
            return "date";

        if (normalized.Contains("IMAGE") || normalized.Contains("PHOTO")
            || normalized.Contains("SIGNATURE") || normalized.Contains("LOGO")
            || normalized.Contains("STAMP"))
            return "image";

        if (normalized.Contains("AMOUNT") || normalized.Contains("SALARY")
            || normalized.Contains("STIPEND") || normalized.Contains("NUMBER")
            || normalized.Contains("COUNT")   || normalized.Contains("AGE")
            || normalized.Contains("RATE")    || normalized.Contains("PRICE")
            || normalized.Contains("FEE")     || normalized.Contains("COST")
            || normalized.Contains("DAYS")    || normalized.Contains("MONTHS")
            || normalized.Contains("YEARS"))
            return "number";

        return "text";
    }
}
