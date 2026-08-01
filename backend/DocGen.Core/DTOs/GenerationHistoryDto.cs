namespace DocGen.Core.DTOs;

public record GenerationHistoryDto(
    Guid   Id,
    Guid   TemplateId,
    string TemplateName,
    string OutputFormat,
    DateTime CreatedAt,
    bool   Success,
    string? ErrorMessage
);
