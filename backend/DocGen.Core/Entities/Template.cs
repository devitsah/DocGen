namespace DocGen.Core.Entities;

public class Template
{
    public Guid    Id          { get; set; } = Guid.NewGuid();
    public Guid    UserId      { get; set; }
    public string  Name        { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string  FileName    { get; set; } = string.Empty;
    public byte[]  FileContent { get; set; } = [];
    public string  MimeType    { get; set; } = string.Empty;
    public DateTime  CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public List<TemplatePlaceholder> Placeholders { get; set; } = [];
}
