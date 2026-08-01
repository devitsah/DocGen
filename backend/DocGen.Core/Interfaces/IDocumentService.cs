using DocGen.Core.DTOs;

namespace DocGen.Core.Interfaces;

public interface IDocumentService
{
    Task<GenerateDocumentResponse> GenerateAsync(GenerateDocumentRequest request, Guid userId);
    Task<List<GenerationHistoryDto>> GetHistoryAsync(Guid userId, Guid? templateId = null, int limit = 50);
}
