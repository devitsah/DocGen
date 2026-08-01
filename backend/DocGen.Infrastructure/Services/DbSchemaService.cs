using System.Data;
using DocGen.Core.DTOs;
using DocGen.Core.Interfaces;
using DocGen.Core.Utils;
using DocGen.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace DocGen.Infrastructure.Services;

/// <summary>
/// Reads live Postgres schema via information_schema and fetches rows from any
/// user table generically.
/// </summary>
public class DbSchemaService(AppDbContext db, IConfiguration config) : IDbSchemaService
{
    private static readonly HashSet<string> InternalTables = new(StringComparer.OrdinalIgnoreCase)
    {
        "users", "templates", "template_placeholders",
        "generated_documents", "__EFMigrationsHistory"
    };

    private string[] DisplayLabelColumns =>
        (config["DocGen:DisplayLabelColumns"] ?? "fullname")
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    // ── Schema discovery ──────────────────────────────────────────────────────

    public async Task<List<TableInfo>> GetTablesAsync()
    {
        const string sql = """
            SELECT table_name
            FROM   information_schema.tables
            WHERE  table_schema = 'public'
              AND  table_type   = 'BASE TABLE'
            ORDER BY table_name
            """;

        var names = await db.Database
            .SqlQueryRaw<string>(sql)
            .ToListAsync();

        var result = new List<TableInfo>();
        foreach (var name in names.Where(n => !InternalTables.Contains(n)))
        {
            var cols = await GetColumnsAsync(name);
            result.Add(new TableInfo(name, cols));
        }
        return result;
    }

    public async Task<List<ColumnInfo>> GetColumnsAsync(string tableName)
    {
        // tableName comes from information_schema or caller validated against schema —
        // sanitise before embedding in SQL.
        var safe = SanitiseIdentifier(tableName);

        var sql = $"""
            SELECT column_name, data_type,
                   CASE WHEN is_nullable = 'YES' THEN true ELSE false END AS is_nullable
            FROM   information_schema.columns
            WHERE  table_schema = 'public'
              AND  table_name   = '{safe}'
            ORDER BY ordinal_position
            """;

        return await db.Database
            .SqlQueryRaw<ColumnInfoRaw>(sql)
            .Select(r => new ColumnInfo(r.column_name, r.data_type, r.is_nullable))
            .ToListAsync();
    }

    // ── Row access ────────────────────────────────────────────────────────────

    public async Task<List<TableRecordItem>> GetRowsAsync(string tableName)
    {
        var columns      = await GetColumnsAsync(tableName);
        var pkCol        = DetectPrimaryKey(columns);
        var columnNames  = columns.Select(c => c.ColumnName).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Use configured label columns that exist in this table, fallback to first text column
        var labelCols = DisplayLabelColumns
            .Where(c => columnNames.Contains(c))
            .ToList();

        if (labelCols.Count == 0)
            labelCols = [columns
                .Where(c => !c.ColumnName.Equals(pkCol, StringComparison.OrdinalIgnoreCase) && IsTextLike(c.DataType))
                .Select(c => c.ColumnName)
                .FirstOrDefault() ?? pkCol];

        var safeTable  = SanitiseIdentifier(tableName);
        var safePk     = SanitiseIdentifier(pkCol);
        var labelExpr  = labelCols.Count == 1
            ? $"\"{SanitiseIdentifier(labelCols[0])}\"::text"
            : string.Join(" || ' (' || ", labelCols.Select(c => $"\"{SanitiseIdentifier(c)}\"::text")) + " || ')'";

        var sql = $"""
            SELECT "{safePk}"::text AS id, {labelExpr} AS label
            FROM   "{safeTable}"
            ORDER BY label
            """;

        return await db.Database
            .SqlQueryRaw<RowItem>(sql)
            .Select(r => new TableRecordItem(r.id, r.label))
            .ToListAsync();
    }

    public async Task<Dictionary<string, string>> GetRowValuesAsync(
        string tableName, string primaryKeyValue, IReadOnlySet<string>? neededNormalizedColumns = null)
    {
        var columns = await GetColumnsAsync(tableName);
        var pkCol   = DetectPrimaryKey(columns);

        // Prune to only the columns the template actually needs (matched by NORMALIZED name).
        // This is what keeps the query cheap on wide tables — we never SELECT columns
        // that no placeholder will ever read.
        if (neededNormalizedColumns is { Count: > 0 })
        {
            columns = columns
                .Where(c => neededNormalizedColumns.Contains(PlaceholderNormalizer.Normalize(c.ColumnName)))
                .ToList();

            // Nothing on this table matches any placeholder — skip the query entirely.
            if (columns.Count == 0)
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        var safeTable = SanitiseIdentifier(tableName);
        var safePk    = SanitiseIdentifier(pkCol);

        return await ReadRowAsDictionaryAsync(safeTable, safePk, primaryKeyValue, columns);
    }

    public async Task<Dictionary<string, string>> GetColumnTypesAsync(string tableName)
    {
        var columns = await GetColumnsAsync(tableName);
        return columns.ToDictionary(
            c => PlaceholderNormalizer.Normalize(c.ColumnName),
            c => c.DataType,
            StringComparer.OrdinalIgnoreCase);
    }

    // ── Private helpers ───────────────────────────────────────────────────────

    private async Task<Dictionary<string, string>> ReadRowAsDictionaryAsync(
        string safeTable,
        string safePk,
        string pkValue,
        List<ColumnInfo> columns)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        var colList = string.Join(", ",
            columns.Select(c => $"\"{SanitiseIdentifier(c.ColumnName)}\"::text"));

        var conn   = db.Database.GetDbConnection();
        var opened = conn.State != ConnectionState.Open;
        if (opened) await conn.OpenAsync();

        try
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText =
                $"""SELECT {colList} FROM "{safeTable}" WHERE "{safePk}"::text = @pkv LIMIT 1""";

            var p = cmd.CreateParameter();
            p.ParameterName = "pkv";
            p.Value         = pkValue;
            cmd.Parameters.Add(p);

            await using var reader = await cmd.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                for (int i = 0; i < reader.FieldCount; i++)
                {
                    var normalized = PlaceholderNormalizer.Normalize(reader.GetName(i));
                    dict[normalized] = reader.IsDBNull(i) ? string.Empty : reader.GetString(i);
                }
            }
        }
        finally
        {
            if (opened) await conn.CloseAsync();
        }

        return dict;
    }

    private static string DetectPrimaryKey(List<ColumnInfo> columns) =>
        columns.FirstOrDefault(c =>
            c.ColumnName.Equals("id", StringComparison.OrdinalIgnoreCase) ||
            c.ColumnName.EndsWith("id", StringComparison.OrdinalIgnoreCase))?.ColumnName
        ?? columns.First().ColumnName;

    private static bool IsTextLike(string dataType)
    {
        var t = dataType.ToLowerInvariant();
        return t.Contains("char") || t.Contains("text") || t == "name";
    }

    /// <summary>
    /// Removes any character that is not a letter, digit, or underscore.
    /// Identifiers come from information_schema — this is defence-in-depth.
    /// </summary>
    private static string SanitiseIdentifier(string id) =>
        new(id.Where(c => char.IsLetterOrDigit(c) || c == '_').ToArray());

    // ── Private projection types used by SqlQueryRaw ──────────────────────────

    private sealed class ColumnInfoRaw
    {
        public string column_name { get; set; } = string.Empty;
        public string data_type   { get; set; } = string.Empty;
        public bool   is_nullable { get; set; }
    }

    private sealed class RowItem
    {
        public string id    { get; set; } = string.Empty;
        public string label { get; set; } = string.Empty;
    }
}