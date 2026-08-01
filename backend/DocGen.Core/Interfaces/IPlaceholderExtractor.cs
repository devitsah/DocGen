namespace DocGen.Core.Interfaces;

public interface IPlaceholderExtractor
{
    /// <summary>
    /// Scans a .docx byte array and returns all {{PLACEHOLDER}} keys found.
    /// </summary>
    List<string> Extract(byte[] fileContent, string mimeType);
}
