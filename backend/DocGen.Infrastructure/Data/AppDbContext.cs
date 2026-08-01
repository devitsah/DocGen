using DocGen.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace DocGen.Infrastructure.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Template>            Templates            => Set<Template>();
    public DbSet<TemplatePlaceholder> TemplatePlaceholders => Set<TemplatePlaceholder>();
    public DbSet<GeneratedDocument>   GeneratedDocuments   => Set<GeneratedDocument>();
    public DbSet<AppUser>             Users                => Set<AppUser>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        // ── AppUser ───────────────────────────────────────────────────────────
        mb.Entity<AppUser>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.Email).HasColumnName("email").IsRequired();
            e.Property(x => x.FullName).HasColumnName("full_name").IsRequired();
            e.Property(x => x.PasswordHash).HasColumnName("password_hash").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasIndex(x => x.Email).IsUnique();
        });

        // ── Template ──────────────────────────────────────────────────────────
        mb.Entity<Template>(e =>
        {
            e.ToTable("templates");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.Name).HasColumnName("name").IsRequired();
            e.Property(x => x.Description).HasColumnName("description");
            e.Property(x => x.FileName).HasColumnName("file_name").IsRequired();
            e.Property(x => x.FileContent).HasColumnName("file_content").IsRequired();
            e.Property(x => x.MimeType).HasColumnName("mime_type").IsRequired();
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasOne<AppUser>().WithMany()
             .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Placeholders)
             .WithOne(p => p.Template)
             .HasForeignKey(p => p.TemplateId)
             .OnDelete(DeleteBehavior.Cascade);
        });

        // ── TemplatePlaceholder ───────────────────────────────────────────────
        mb.Entity<TemplatePlaceholder>(e =>
        {
            e.ToTable("template_placeholders");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TemplateId).HasColumnName("template_id");
            e.Property(x => x.PlaceholderKey).HasColumnName("placeholder_key").IsRequired();
            e.Property(x => x.DisplayLabel).HasColumnName("display_label");
            e.Property(x => x.FieldType).HasColumnName("field_type").IsRequired();
            e.Property(x => x.IsRequired).HasColumnName("is_required").HasDefaultValue(true);
            e.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
        });

        // ── GeneratedDocument ─────────────────────────────────────────────────
        mb.Entity<GeneratedDocument>(e =>
        {
            e.ToTable("generated_documents");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.TemplateId).HasColumnName("template_id");
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.OutputFormat).HasColumnName("output_format").IsRequired();
            e.Property(x => x.Success).HasColumnName("success").HasDefaultValue(true);
            e.Property(x => x.ErrorMessage).HasColumnName("error_message");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasOne(x => x.Template).WithMany()
             .HasForeignKey(x => x.TemplateId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<AppUser>()
             .WithMany()
             .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
