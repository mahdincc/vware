using System.Text.Json.Serialization;

namespace VWare.Diagnostics.Models;

/// <summary>
/// Base class for all health diagnostic reports.
/// </summary>
public abstract class HealthReportBase
{
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public string ToolName { get; set; } = string.Empty;
    public string ToolVersion { get; set; } = string.Empty;
    public EnvironmentInfo? Environment { get; set; }
    public List<InputFileInfo> InputFiles { get; set; } = new();
    public List<MissingFile> MissingFiles { get; set; } = new();
}

public class EnvironmentInfo
{
    public string Os { get; set; } = string.Empty;
    public string Arch { get; set; } = string.Empty;
    public string WorkingDirectory { get; set; } = string.Empty;
    public string DotNetVersion { get; set; } = string.Empty;
}

public class InputFileInfo
{
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public bool Exists { get; set; }
    public long SizeBytes { get; set; }
    public DateTime? LastModified { get; set; }
}

public class MissingFile
{
    public string Path { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

public class ErrorCodeGroup
{
    public string ErrorCode { get; set; } = string.Empty;
    public int Count { get; set; }
    public List<string> SampleUrls { get; set; } = new();
}

public class HttpStatusGroup
{
    public int HttpStatus { get; set; }
    public int Count { get; set; }
}
