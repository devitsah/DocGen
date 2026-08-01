using DocGen.Core.Entities;

namespace DocGen.Core.Interfaces;

public interface IDocumentRepository
{
    Task<GeneratedDocument> CreateAsync(GeneratedDocument document);
    Task<GeneratedDocument?> GetByIdAsync(Guid id, Guid userId);
    Task<List<GeneratedDocument>> GetHistoryByTemplateAsync(Guid templateId, Guid userId, int limit = 20);
    Task<List<GeneratedDocument>> GetRecentHistoryAsync(Guid userId, int limit = 50);
}
