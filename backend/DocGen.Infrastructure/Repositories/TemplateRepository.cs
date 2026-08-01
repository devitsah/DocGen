using DocGen.Core.Entities;
using DocGen.Core.Interfaces;
using DocGen.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DocGen.Infrastructure.Repositories;

public class TemplateRepository(AppDbContext db) : ITemplateRepository
{
    public Task<List<Template>> GetAllAsync(Guid userId) =>
        db.Templates
          .Where(t => t.UserId == userId)
          .Select(t => new Template
          {
              Id          = t.Id,
              UserId      = t.UserId,
              Name        = t.Name,
              Description = t.Description,
              FileName    = t.FileName,
              MimeType    = t.MimeType,
              CreatedAt   = t.CreatedAt,
              UpdatedAt   = t.UpdatedAt,
              Placeholders = t.Placeholders.OrderBy(p => p.SortOrder).ToList()
          })
          .OrderByDescending(t => t.CreatedAt)
          .ToListAsync();

    public Task<Template?> GetByIdAsync(Guid id, Guid userId) =>
        db.Templates
          .Include(t => t.Placeholders.OrderBy(p => p.SortOrder))
          .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId);

    public async Task<Template> CreateAsync(Template template)
    {
        db.Templates.Add(template);
        await db.SaveChangesAsync();
        return template;
    }

    public async Task DeleteAsync(Guid id, Guid userId)
    {
        var t = await db.Templates.FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId);
        if (t is null) return;
        db.Templates.Remove(t);
        await db.SaveChangesAsync();
    }
}
