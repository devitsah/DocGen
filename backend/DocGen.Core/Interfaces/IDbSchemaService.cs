using DocGen.Core.DTOs;

namespace DocGen.Core.Interfaces;

public interface IDbSchemaService
{
    Task<List<TableInfo>> GetTablesAsync();
    Task<List<ColumnInfo>> GetColumnsAsync(string tableName);
    Task<List<TableRecordItem>> GetRowsAsync(string tableName);
    Task<Dictionary<string, string>> GetRowValuesAsync(
        string tableName,
        string primaryKeyValue,
        IReadOnlySet<string>? neededNormalizedColumns = null);

    /// <summary>
    /// Returns all columns with their postgres data_type for a table.
    /// Keyed by NORMALIZED column name so it matches placeholder keys.
    /// </summary>
    Task<Dictionary<string, string>> GetColumnTypesAsync(string tableName);
}
