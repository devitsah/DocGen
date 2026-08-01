namespace DocGen.Core.Interfaces;

public interface ILibreOfficeConverter
{
    /// <summary>
    /// Converts a .docx byte array to PDF using LibreOffice headless.
    /// Returns null if LibreOffice is not installed.
    /// </summary>
    byte[]? ConvertToPdf(byte[] docxBytes);

    bool IsAvailable();
}
