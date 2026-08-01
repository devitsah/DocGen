using DocGen.Core.Interfaces;
using DocGen.Infrastructure.Data;
using DocGen.Infrastructure.Repositories;
using DocGen.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace DocGen.API.Extensions;

public static class ServiceExtensions
{
    public static IServiceCollection AddApplicationServices(
        this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContext<AppDbContext>(opt =>
            opt.UseNpgsql(config.GetConnectionString("Default")));

        services.AddMemoryCache();

        services.AddScoped<ITemplateRepository,        TemplateRepository>();
        services.AddScoped<IDocumentRepository,        DocumentRepository>();
        services.AddScoped<IPlaceholderExtractor,      PlaceholderExtractor>();
        services.AddScoped<ITemplateService,           TemplateService>();
        services.AddScoped<ILibreOfficeConverter,      LibreOfficeConverter>();
        services.AddScoped<IDocumentService,           DocumentService>();
        services.AddScoped<IJwtService,                JwtService>();
        services.AddScoped<IAuthService,               AuthService>();
        services.AddScoped<IDbSchemaService,           DbSchemaService>();
        services.AddScoped<IPlaceholderResolver,       PlaceholderResolver>();

        return services;
    }
}
