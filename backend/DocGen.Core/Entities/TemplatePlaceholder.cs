namespace DocGen.Core.Entities;

public class TemplatePlaceholder
{
    public Guid   Id             { get; set; } = Guid.NewGuid();
    public Guid   TemplateId     { get; set; }
    public string PlaceholderKey { get; set; } = string.Empty;
    public string? DisplayLabel  { get; set; }
    public string FieldType      { get; set; } = string.Empty;
    public bool   IsRequired     { get; set; } = true;
    public int    SortOrder      { get; set; }
    public Template Template { get; set; } = null!;
}
