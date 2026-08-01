using DocGen.Core.Entities;

namespace DocGen.Core.Interfaces;

public interface IPlaceholderResolver
{
    Task<Dictionary<string, string>> ResolveAsync(
        Template                   template,
        Dictionary<string, string> selectedRows,
        Guid                       userId);
}
