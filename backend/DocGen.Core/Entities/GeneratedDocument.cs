namespace DocGen.Core.Entities;

public class GeneratedDocument
{
    public Guid    Id              { get; set; } = Guid.NewGuid();
    public Guid    TemplateId      { get; set; }
    public Guid    UserId          { get; set; }
    public string  OutputFormat    { get; set; } = string.Empty;
    public bool    Success         { get; set; } = true;
    public string? ErrorMessage    { get; set; }
    public DateTime CreatedAt      { get; set; } = DateTime.UtcNow;
    public Template Template { get; set; } = null!;
}
