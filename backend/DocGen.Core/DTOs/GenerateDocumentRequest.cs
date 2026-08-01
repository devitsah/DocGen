namespace DocGen.Core.DTOs;

public record GenerateDocumentRequest(
    Guid   TemplateId,
    string OutputFormat,                        // "DOCX" | "DOC" | "PDF"
    // Key   = table name  (e.g. "employees")
    // Value = primary key value of the selected row (e.g. "EMP001" or "42")
    Dictionary<string, string> SelectedRows
);
