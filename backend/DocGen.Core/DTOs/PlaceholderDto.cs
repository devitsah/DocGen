namespace DocGen.Core.DTOs;

public record PlaceholderDto(
    Guid   Id,
    string PlaceholderKey,
    string? DisplayLabel,
    string FieldType,
    bool   IsRequired,
    int    SortOrder
);
