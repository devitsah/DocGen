namespace DocGen.Core.DTOs;

public record TemplateDto(
    Guid   Id,
    string Name,
    string? Description,
    string FileName,
    string MimeType,
    DateTime CreatedAt,
    List<PlaceholderDto> Placeholders
);
