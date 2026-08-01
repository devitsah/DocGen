using DocGen.Core.Entities;

namespace DocGen.Core.Interfaces;

public interface ITemplateRepository
{
    Task<List<Template>> GetAllAsync(Guid userId);
    Task<Template?> GetByIdAsync(Guid id, Guid userId);
    Task<Template> CreateAsync(Template template);
    Task DeleteAsync(Guid id, Guid userId);
}
