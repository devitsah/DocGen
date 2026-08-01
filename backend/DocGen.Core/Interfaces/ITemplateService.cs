using DocGen.Core.DTOs;

namespace DocGen.Core.Interfaces;

public interface ITemplateService
{
    Task<List<TemplateDto>> GetAllAsync(Guid userId);
    Task<TemplateDto?> GetByIdAsync(Guid id, Guid userId);
    Task<TemplateDto> UploadAsync(Stream fileStream, string fileName, string mimeType,
        string name, string? description, Guid userId);
    Task DeleteAsync(Guid id, Guid userId);
}
