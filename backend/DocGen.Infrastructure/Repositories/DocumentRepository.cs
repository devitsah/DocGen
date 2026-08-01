using DocGen.Core.Entities;
using DocGen.Core.Interfaces;
using DocGen.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DocGen.Infrastructure.Repositories;

public class DocumentRepository(AppDbContext db) : IDocumentRepository
{
    public async Task<GeneratedDocument> CreateAsync(GeneratedDocument document)
    {
        db.GeneratedDocuments.Add(document);
        await db.SaveChangesAsync();
        return document;
    }

    public Task<GeneratedDocument?> GetByIdAsync(Guid id, Guid userId) =>
        db.GeneratedDocuments
          .Include(d => d.Template)
          .FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId);

    public Task<List<GeneratedDocument>> GetHistoryByTemplateAsync(Guid templateId, Guid userId, int limit = 20) =>
        db.GeneratedDocuments
          .Include(d => d.Template)
          .Where(d => d.TemplateId == templateId && d.UserId == userId)
          .OrderByDescending(d => d.CreatedAt)
          .Take(limit)
          .ToListAsync();

    public Task<List<GeneratedDocument>> GetRecentHistoryAsync(Guid userId, int limit = 50) =>
        db.GeneratedDocuments
          .Include(d => d.Template)
          .Where(d => d.UserId == userId)
          .OrderByDescending(d => d.CreatedAt)
          .Take(limit)
          .ToListAsync();
}
