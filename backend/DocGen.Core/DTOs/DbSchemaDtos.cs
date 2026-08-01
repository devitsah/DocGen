namespace DocGen.Core.DTOs;

// One table discovered from information_schema
public record TableInfo(
    string TableName,
    List<ColumnInfo> Columns
);

// One column inside a table
public record ColumnInfo(
    string ColumnName,
    string DataType,
    bool   IsNullable
);

// A single row from any table — values keyed by column name (as stored in DB)
public record TableRowDto(
    string              TableName,
    string              PrimaryKeyColumn,
    string              PrimaryKeyValue,
    string              DisplayLabel,           // first text-like column value shown in dropdown
    Dictionary<string, string> Values           // column name → string value
);

// Dropdown item for the generate page
public record TableRecordItem(
    string Id,           // primary key value
    string DisplayLabel  // shown in the dropdown
);
