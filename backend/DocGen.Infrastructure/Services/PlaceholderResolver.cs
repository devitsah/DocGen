using DocGen.Core.Entities;
using DocGen.Core.Interfaces;
using DocGen.Core.Utils;
using Microsoft.Extensions.Caching.Memory;

namespace DocGen.Infrastructure.Services;

public class PlaceholderResolver(IDbSchemaService schema, IMemoryCache cache) : IPlaceholderResolver
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);

    public async Task<Dictionary<string, string>> ResolveAsync(
        Template                   template,
        Dictionary<string, string> selectedRows,
        Guid                       userId)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var neededColumns = template.Placeholders
            .Select(p => PlaceholderNormalizer.Normalize(p.PlaceholderKey))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var allColumns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (table, pkValue) in selectedRows)
        {
            if (string.IsNullOrWhiteSpace(pkValue)) continue;
            var row = await LoadRowCachedAsync(table, pkValue, neededColumns);
            foreach (var (col, val) in row)
                allColumns.TryAdd(col, val);
        }

        foreach (var ph in template.Placeholders)
        {
            var normalizedKey = PlaceholderNormalizer.Normalize(ph.PlaceholderKey);
            allColumns.TryGetValue(normalizedKey, out var rawValue);
            result[ph.PlaceholderKey] = rawValue ?? string.Empty;
        }

        return result;
    }

    private async Task<Dictionary<string, string>> LoadRowCachedAsync(
        string tableName, string pkValue, IReadOnlySet<string> neededColumns)
    {
        var key = $"row_{tableName}_{pkValue}";
        if (cache.TryGetValue(key, out Dictionary<string, string>? hit) && hit is not null)
            return hit;

        var dict = await schema.GetRowValuesAsync(tableName, pkValue, neededColumns);
        cache.Set(key, dict, CacheTtl);
        return dict;
    }
}
