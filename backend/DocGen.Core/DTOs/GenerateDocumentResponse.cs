namespace DocGen.Core.DTOs;

public record GenerateDocumentResponse(
    Guid DocumentId,
    string FileName,
    string ContentType,
    byte[] Content,
    bool Success,
    string? ErrorMessage
);
