using System.Diagnostics;
using DocGen.Core.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace DocGen.Infrastructure.Services;

// Yeh class DOCX ko PDF mein convert karti hai — LibreOffice headless use karke.
// LibreOffice install hone par 100% formatting preserve hoti hai — fonts, tables, images, headers sab.
// Agar LibreOffice install nahi hai to null return karta hai aur DocumentService fallback use karta hai.
//

public class LibreOfficeConverter(
    IConfiguration config,
    ILogger<LibreOfficeConverter> logger) : ILibreOfficeConverter
{
    // Windows par LibreOffice ke default install paths
    private static readonly string[] WindowsPaths =
    [
        @"C:\Program Files\LibreOffice\program\soffice.exe",
        @"C:\Program Files (x86)\LibreOffice\program\soffice.exe"
    ];

    // Linux par LibreOffice ke common paths
    private static readonly string[] LinuxPaths =
    [
        "/usr/bin/soffice",
        "/usr/bin/libreoffice",
        "/usr/lib/libreoffice/program/soffice"
    ];

    // Resolved path cache — baar baar disk check na karna pade
    private string? _resolvedPath;

    // Check karta hai ki LibreOffice is machine par available hai ya nahi
    public bool IsAvailable() => ResolvePath() != null;

    // Main conversion function — DOCX bytes lo, PDF bytes return karo.
    // Internally LibreOffice ko ek subprocess ke taur par run karta hai
    public byte[]? ConvertToPdf(byte[] docxBytes)
    {
        var sofficePath = ResolvePath();
        if (sofficePath is null)
        {
            // LibreOffice nahi mila — warning log karo, null return karo
            // DocumentService yeh null dekh kar QuestPDF fallback use karega
            logger.LogWarning("LibreOffice not found. PDF will use fallback renderer.");
            return null;
        }

        // Unique temp folder banao — concurrent requests ek doosre ko interfere na karein
        // Har request ka alag profile dir bhi hota hai — LibreOffice profile lock se bachne ke liye
        var tmpDir     = Path.Combine(Path.GetTempPath(), "docgen_" + Guid.NewGuid().ToString("N"));
        var profileDir = Path.Combine(tmpDir, "lo_profile");
        var inFile     = Path.Combine(tmpDir, "input.docx");
        var outFile    = Path.Combine(tmpDir, "input.pdf");

        try
        {
            Directory.CreateDirectory(tmpDir);
            Directory.CreateDirectory(profileDir);
            // DOCX bytes temp file mein likho — LibreOffice file path se hi kaam karta hai
            File.WriteAllBytes(inFile, docxBytes);

            // LibreOffice command optimized for speed:
            // --headless          = bina GUI ke run karo
            // --norestore         = crash recovery skip karo — startup fast hoti hai
            // --nofirststartwizard= first-time setup dialog skip karo
            // -env:UserInstallation= isolated profile use karo — lock conflicts nahi honge
            var profileUri = new Uri(profileDir).AbsoluteUri;
            var psi = new ProcessStartInfo
            {
                FileName               = sofficePath,
                Arguments              = $"--headless --norestore --nofirststartwizard"
                                       + $" \"-env:UserInstallation={profileUri}\""
                                       + $" --convert-to pdf --outdir \"{tmpDir}\" \"{inFile}\"",
                RedirectStandardOutput = true,
                RedirectStandardError  = true,
                UseShellExecute        = false,
                CreateNoWindow         = true
            };

            using var proc = Process.Start(psi)
                ?? throw new InvalidOperationException("Failed to start LibreOffice process.");

            // Max 30 seconds wait karo — optimized flags se conversion bahut faster hoti hai
            bool exited = proc.WaitForExit(30_000);

            if (!exited)
            {
                // Timeout hua — process kill karo aur null return karo
                proc.Kill(entireProcessTree: true);
                logger.LogError("LibreOffice conversion timed out.");
                return null;
            }

            if (proc.ExitCode != 0)
            {
                // LibreOffice ne error diya — log karo aur null return karo
                var err = proc.StandardError.ReadToEnd();
                logger.LogError("LibreOffice exited with code {Code}: {Error}", proc.ExitCode, err);
                return null;
            }

            if (!File.Exists(outFile))
            {
                // Process chala lekin output file nahi bani — unexpected case
                logger.LogError("LibreOffice did not produce output file at {Path}", outFile);
                return null;
            }

            // PDF file padho aur bytes return karo
            return File.ReadAllBytes(outFile);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "LibreOffice conversion failed.");
            return null;
        }
        finally
        {
            // Temp folder hamesha delete karo — chahe success ho ya failure
            // Memory aur disk space leak na ho
            try { Directory.Delete(tmpDir, recursive: true); } catch { }
        }
    }

    // LibreOffice ka actual path dhundha hai — teen tarike se:
    // 1. appsettings.json mein "LibreOffice:Path" configured ho to wohi use karo
    // 2. OS ke hisaab se default paths check karo (Windows ya Linux)
    // 3. Linux par "which soffice" command se PATH mein dhundho
    private string? ResolvePath()
    {
        // Already resolved path cache mein hai to seedha return karo
        if (_resolvedPath != null) return _resolvedPath;

        // Step 1: Config mein custom path diya hua hai to pehle wohi check karo
        // Useful jab LibreOffice non-standard location par install ho
        var configured = config["LibreOffice:Path"];
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
            return _resolvedPath = configured;

        // Step 2: OS ke default paths check karo
        var candidates = OperatingSystem.IsWindows() ? WindowsPaths : LinuxPaths;
        foreach (var path in candidates)
        {
            if (File.Exists(path))
                return _resolvedPath = path;
        }

        // Step 3: Linux/Mac par PATH mein dhundho — Docker containers mein useful
        if (!OperatingSystem.IsWindows())
        {
            try
            {
                var which = Process.Start(new ProcessStartInfo
                {
                    FileName               = "which",
                    Arguments              = "soffice",
                    RedirectStandardOutput = true,
                    UseShellExecute        = false
                });
                var result = which?.StandardOutput.ReadLine()?.Trim();
                which?.WaitForExit(3000);
                if (!string.IsNullOrEmpty(result) && File.Exists(result))
                    return _resolvedPath = result;
            }
            catch { }
        }

        // Kahi nahi mila — null return karo
        return null;
    }
}
