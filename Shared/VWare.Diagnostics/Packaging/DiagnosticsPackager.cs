using System.IO.Compression;
using System.Text.Json;

namespace VWare.Diagnostics.Packaging;

/// <summary>
/// Creates ZIP packages of diagnostic outputs for support.
/// </summary>
public class DiagnosticsPackager
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    /// <summary>
    /// Creates a diagnostics ZIP package from collected files.
    /// </summary>
    public static void CreatePackage(
        string outputZipPath,
        IEnumerable<DiagnosticFile> files,
        string? summaryText = null)
    {
        var outputDir = Path.GetDirectoryName(outputZipPath);
        if (!string.IsNullOrEmpty(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }

        // Delete existing file if present
        if (File.Exists(outputZipPath))
        {
            File.Delete(outputZipPath);
        }

        using var archive = ZipFile.Open(outputZipPath, ZipArchiveMode.Create);

        foreach (var file in files)
        {
            var entry = archive.CreateEntry(file.ArchivePath, CompressionLevel.Optimal);
            using var entryStream = entry.Open();
            using var writer = new StreamWriter(entryStream);
            writer.Write(file.Content);
        }

        // Add summary if provided
        if (!string.IsNullOrEmpty(summaryText))
        {
            var summaryEntry = archive.CreateEntry("SUMMARY.txt", CompressionLevel.Optimal);
            using var summaryStream = summaryEntry.Open();
            using var summaryWriter = new StreamWriter(summaryStream);
            summaryWriter.Write(summaryText);
        }
    }

    /// <summary>
    /// Creates a diagnostics ZIP package from a temp directory.
    /// </summary>
    public static void CreatePackageFromDirectory(string sourceDir, string outputZipPath)
    {
        var outputDir = Path.GetDirectoryName(outputZipPath);
        if (!string.IsNullOrEmpty(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }

        if (File.Exists(outputZipPath))
        {
            File.Delete(outputZipPath);
        }

        ZipFile.CreateFromDirectory(sourceDir, outputZipPath, CompressionLevel.Optimal, false);
    }

    /// <summary>
    /// Generates a package summary.
    /// </summary>
    public static string GenerateSummary(
        DateTime timestamp,
        string? crawlerStatus,
        string? calculatorStatus,
        IEnumerable<string> includedFiles)
    {
        var lines = new List<string>
        {
            "VWare Diagnostics Package",
            "=========================",
            $"Generated: {timestamp:yyyy-MM-dd HH:mm:ss} UTC",
            "",
            "Health Check Results:",
            $"  Crawler:    {crawlerStatus ?? "Not included"}",
            $"  Calculator: {calculatorStatus ?? "Not included"}",
            "",
            "Files Included:"
        };

        foreach (var file in includedFiles)
        {
            lines.Add($"  - {file}");
        }

        return string.Join(Environment.NewLine, lines);
    }
}

/// <summary>
/// Represents a file to be included in a diagnostics package.
/// </summary>
public class DiagnosticFile
{
    /// <summary>
    /// Path within the archive (e.g., "crawler/health-report.json").
    /// </summary>
    public string ArchivePath { get; set; } = string.Empty;

    /// <summary>
    /// File content (already redacted).
    /// </summary>
    public string Content { get; set; } = string.Empty;

    public DiagnosticFile() { }

    public DiagnosticFile(string archivePath, string content)
    {
        ArchivePath = archivePath;
        Content = content;
    }
}
