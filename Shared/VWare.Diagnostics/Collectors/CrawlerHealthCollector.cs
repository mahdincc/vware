using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using VWare.Diagnostics.Models;
using VWare.Diagnostics.Redaction;

namespace VWare.Diagnostics.Collectors;

/// <summary>
/// Collects health diagnostics from crawler output files.
/// Analyzes results.jsonl without re-crawling.
/// </summary>
public class CrawlerHealthCollector
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly string _baseDir;
    private readonly string _outputDir;
    private readonly string _logsDir;

    public CrawlerHealthCollector(string baseDir, string outputDir = "output", string logsDir = "logs")
    {
        _baseDir = baseDir;
        _outputDir = outputDir;
        _logsDir = logsDir;
    }

    /// <summary>
    /// Collects health report from crawler outputs.
    /// </summary>
    public async Task<CrawlerHealthReport> CollectAsync(string toolVersion)
    {
        var report = new CrawlerHealthReport
        {
            GeneratedAt = DateTime.UtcNow,
            ToolName = "VWare-Crawler",
            ToolVersion = toolVersion,
            Environment = new EnvironmentInfo
            {
                Os = RuntimeInformation.OSDescription,
                Arch = RuntimeInformation.ProcessArchitecture.ToString(),
                WorkingDirectory = RedactionEngine.RedactPath(_baseDir),
                DotNetVersion = RuntimeInformation.FrameworkDescription
            }
        };

        var resultsPath = Path.Combine(_baseDir, _outputDir, "results.jsonl");
        await AnalyzeResultsAsync(report, resultsPath);

        return report;
    }

    /// <summary>
    /// Collects recent log entries with redaction.
    /// </summary>
    public async Task<string> CollectLogTailAsync(int maxLinesPerFile = 100, int maxFiles = 3)
    {
        var logsPath = Path.Combine(_baseDir, _logsDir);
        if (!Directory.Exists(logsPath))
        {
            return "No logs directory found.";
        }

        var logFiles = Directory.GetFiles(logsPath, "*.log")
            .OrderByDescending(f => File.GetLastWriteTimeUtc(f))
            .Take(maxFiles)
            .ToList();

        if (logFiles.Count == 0)
        {
            return "No log files found.";
        }

        var sb = new StringBuilder();
        foreach (var logFile in logFiles)
        {
            sb.AppendLine($"=== {Path.GetFileName(logFile)} (last {maxLinesPerFile} lines) ===");
            var lines = await File.ReadAllLinesAsync(logFile);
            var tail = lines.TakeLast(maxLinesPerFile);
            foreach (var line in tail)
            {
                sb.AppendLine(RedactionEngine.RedactSecrets(line));
            }
            sb.AppendLine();
        }

        return sb.ToString();
    }

    /// <summary>
    /// Collects sample failure records with redaction.
    /// </summary>
    public async Task<List<object>> CollectSampleFailuresAsync(int maxCount = 50)
    {
        var failures = new List<object>();
        var resultsPath = Path.Combine(_baseDir, _outputDir, "results.jsonl");

        if (!File.Exists(resultsPath)) return failures;

        await foreach (var line in File.ReadLinesAsync(resultsPath))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (failures.Count >= maxCount) break;

            try
            {
                using var doc = JsonDocument.Parse(line);
                var type = doc.RootElement.TryGetProperty("type", out var typeProp)
                    ? typeProp.GetString() : "item";

                if (type != "item") continue;

                var status = doc.RootElement.TryGetProperty("status", out var statusProp)
                    ? statusProp.GetString() : null;

                if (status == "error")
                {
                    var redacted = new
                    {
                        type = "item",
                        runId = doc.RootElement.TryGetProperty("runId", out var r) ? r.GetString() : null,
                        url = RedactionEngine.RedactUrl(doc.RootElement.TryGetProperty("url", out var u) ? u.GetString() : ""),
                        status = "error",
                        stage = doc.RootElement.TryGetProperty("stage", out var s) ? s.GetString() : null,
                        httpStatus = doc.RootElement.TryGetProperty("httpStatus", out var h) ? h.GetInt32() : (int?)null,
                        errorCode = doc.RootElement.TryGetProperty("errorCode", out var e) ? e.GetString() : null,
                        errorMessage = RedactionEngine.RedactSecrets(doc.RootElement.TryGetProperty("errorMessage", out var m) ? m.GetString() ?? "" : ""),
                        durationMs = doc.RootElement.TryGetProperty("durationMs", out var d) ? d.GetInt64() : (long?)null
                    };
                    failures.Add(redacted);
                }
            }
            catch
            {
                // Skip malformed lines
            }
        }

        return failures;
    }

    /// <summary>
    /// Generates human-readable text report.
    /// </summary>
    public string GenerateTextReport(CrawlerHealthReport report)
    {
        var sb = new StringBuilder();

        sb.AppendLine("=".PadRight(60, '='));
        sb.AppendLine("  VWare Crawler - Health Diagnostics Report");
        sb.AppendLine("=".PadRight(60, '='));
        sb.AppendLine();

        sb.AppendLine($"Generated:     {report.GeneratedAt:yyyy-MM-dd HH:mm:ss} UTC");
        sb.AppendLine($"Tool Version:  {report.ToolVersion}");
        sb.AppendLine($"OS:            {report.Environment?.Os}");
        sb.AppendLine($"Architecture:  {report.Environment?.Arch}");
        sb.AppendLine($"Working Dir:   {report.Environment?.WorkingDirectory}");
        sb.AppendLine();

        if (report.MissingFiles.Count > 0)
        {
            sb.AppendLine("MISSING FILES:");
            foreach (var mf in report.MissingFiles)
            {
                sb.AppendLine($"  - {mf.Path}: {mf.Reason}");
            }
            sb.AppendLine();
        }

        if (report.LastRun != null)
        {
            sb.AppendLine("LAST RUN:");
            sb.AppendLine($"  Run ID:      {report.LastRun.RunId}");
            sb.AppendLine($"  Timestamp:   {report.LastRun.Timestamp:yyyy-MM-dd HH:mm:ss} UTC");
            sb.AppendLine($"  URLs Total:  {report.LastRun.UrlsTotal}");
            sb.AppendLine($"  Success:     {report.LastRun.SuccessCount}");
            sb.AppendLine($"  Failed:      {report.LastRun.FailCount}");
            if (report.LastRun.DurationSeconds.HasValue)
                sb.AppendLine($"  Duration:    {report.LastRun.DurationSeconds:F1}s");
            sb.AppendLine();
        }

        if (report.FailuresByErrorCode.Count > 0)
        {
            sb.AppendLine("FAILURES BY ERROR CODE:");
            foreach (var g in report.FailuresByErrorCode)
            {
                sb.AppendLine($"  {g.ErrorCode,-20} {g.Count,5} occurrences");
            }
            sb.AppendLine();
        }

        if (report.FailuresByDomain.Count > 0)
        {
            sb.AppendLine("FAILURES BY DOMAIN:");
            foreach (var g in report.FailuresByDomain)
            {
                sb.AppendLine($"  {g.Domain,-30} {g.Count,5} failures");
            }
            sb.AppendLine();
        }

        if (report.DataQuality != null)
        {
            sb.AppendLine("DATA QUALITY:");
            sb.AppendLine($"  Total Records:      {report.DataQuality.TotalRecords}");
            sb.AppendLine($"  With Price:         {report.DataQuality.RecordsWithPrice}");
            sb.AppendLine($"  With Title:         {report.DataQuality.RecordsWithTitle}");
            sb.AppendLine($"  With Stock Status:  {report.DataQuality.RecordsWithStockStatus}");
            sb.AppendLine();
        }

        if (report.Performance != null)
        {
            sb.AppendLine("PERFORMANCE:");
            sb.AppendLine($"  Avg Duration:   {report.Performance.AvgDurationMs}ms");
            sb.AppendLine($"  P50 Duration:   {report.Performance.P50DurationMs}ms");
            sb.AppendLine($"  P95 Duration:   {report.Performance.P95DurationMs}ms");
            sb.AppendLine($"  Min Duration:   {report.Performance.MinDurationMs}ms");
            sb.AppendLine($"  Max Duration:   {report.Performance.MaxDurationMs}ms");
            sb.AppendLine();
        }

        sb.AppendLine("=".PadRight(60, '='));
        sb.AppendLine("  End of Report");
        sb.AppendLine("=".PadRight(60, '='));

        return sb.ToString();
    }

    private async Task AnalyzeResultsAsync(CrawlerHealthReport report, string resultsPath)
    {
        if (!File.Exists(resultsPath))
        {
            report.MissingFiles.Add(new MissingFile
            {
                Path = RedactionEngine.RedactPath(resultsPath),
                Reason = "Crawler output file not found. Run a crawl first."
            });
            return;
        }

        report.InputFiles.Add(new InputFileInfo
        {
            Name = "results.jsonl",
            Path = RedactionEngine.RedactPath(resultsPath),
            Exists = true,
            SizeBytes = new FileInfo(resultsPath).Length,
            LastModified = File.GetLastWriteTimeUtc(resultsPath)
        });

        var items = new List<CrawlItemRecord>();
        CrawlSummaryRecord? summary = null;

        await foreach (var line in File.ReadLinesAsync(resultsPath))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;

            try
            {
                using var doc = JsonDocument.Parse(line);
                var type = doc.RootElement.TryGetProperty("type", out var typeProp)
                    ? typeProp.GetString() : "item";

                if (type == "summary")
                {
                    summary = JsonSerializer.Deserialize<CrawlSummaryRecord>(line, JsonOptions);
                }
                else
                {
                    var item = JsonSerializer.Deserialize<CrawlItemRecord>(line, JsonOptions);
                    if (item != null) items.Add(item);
                }
            }
            catch
            {
                // Skip malformed lines
            }
        }

        // Populate totals
        report.LastRun = new CrawlerLastRunInfo
        {
            RunId = summary?.RunId ?? items.FirstOrDefault()?.RunId,
            Timestamp = summary?.Timestamp ?? items.MaxBy(i => i.StartedAt)?.StartedAt,
            UrlsTotal = summary?.TotalUrls ?? items.Count,
            SuccessCount = summary?.SuccessCount ?? items.Count(i => i.Status == "success"),
            FailCount = summary?.FailureCount ?? items.Count(i => i.Status == "error"),
            DurationSeconds = summary?.DurationSeconds
        };

        // Failures by error code
        report.FailuresByErrorCode = items
            .Where(i => i.Status == "error" && !string.IsNullOrEmpty(i.ErrorCode))
            .GroupBy(i => i.ErrorCode!)
            .OrderByDescending(g => g.Count())
            .Take(10)
            .Select(g => new ErrorCodeGroup
            {
                ErrorCode = g.Key,
                Count = g.Count(),
                SampleUrls = g.Take(3).Select(i => RedactionEngine.RedactUrl(i.Url)).ToList()
            })
            .ToList();

        // Failures by domain
        report.FailuresByDomain = items
            .Where(i => i.Status == "error")
            .Select(i => ExtractDomain(i.Url))
            .Where(d => !string.IsNullOrEmpty(d))
            .GroupBy(d => d!)
            .OrderByDescending(g => g.Count())
            .Take(10)
            .Select(g => new DomainGroup
            {
                Domain = g.Key,
                Count = g.Count()
            })
            .ToList();

        // Data quality
        report.DataQuality = new CrawlerDataQualityInfo
        {
            TotalRecords = items.Count,
            RecordsWithPrice = items.Count(i => i.Price.HasValue && i.Price > 0),
            RecordsWithTitle = items.Count(i => !string.IsNullOrWhiteSpace(i.Title)),
            RecordsWithStockStatus = items.Count(i => !string.IsNullOrWhiteSpace(i.StockStatus))
        };

        // Performance stats
        var durations = items
            .Where(i => i.DurationMs.HasValue && i.DurationMs > 0)
            .Select(i => i.DurationMs!.Value)
            .OrderBy(d => d)
            .ToList();

        if (durations.Count > 0)
        {
            report.Performance = new CrawlerPerformanceInfo
            {
                AvgDurationMs = (long)durations.Average(),
                MinDurationMs = durations.Min(),
                MaxDurationMs = durations.Max(),
                P50DurationMs = durations[durations.Count / 2],
                P95DurationMs = durations[(int)(durations.Count * 0.95)]
            };
        }
    }

    private static string? ExtractDomain(string? url)
    {
        if (string.IsNullOrEmpty(url)) return null;
        try
        {
            return new Uri(url).Host;
        }
        catch
        {
            return null;
        }
    }

    // Internal models for parsing
    private class CrawlItemRecord
    {
        [JsonPropertyName("type")] public string? Type { get; set; }
        [JsonPropertyName("runId")] public string? RunId { get; set; }
        [JsonPropertyName("url")] public string? Url { get; set; }
        [JsonPropertyName("status")] public string? Status { get; set; }
        [JsonPropertyName("startedAt")] public DateTimeOffset? StartedAt { get; set; }
        [JsonPropertyName("durationMs")] public long? DurationMs { get; set; }
        [JsonPropertyName("stage")] public string? Stage { get; set; }
        [JsonPropertyName("httpStatus")] public int? HttpStatus { get; set; }
        [JsonPropertyName("errorCode")] public string? ErrorCode { get; set; }
        [JsonPropertyName("errorMessage")] public string? ErrorMessage { get; set; }
        [JsonPropertyName("shop")] public string? Shop { get; set; }
        [JsonPropertyName("title")] public string? Title { get; set; }
        [JsonPropertyName("price")] public decimal? Price { get; set; }
        [JsonPropertyName("stockStatus")] public string? StockStatus { get; set; }
    }

    private class CrawlSummaryRecord
    {
        [JsonPropertyName("type")] public string? Type { get; set; }
        [JsonPropertyName("runId")] public string? RunId { get; set; }
        [JsonPropertyName("timestamp")] public DateTimeOffset? Timestamp { get; set; }
        [JsonPropertyName("totalUrls")] public int TotalUrls { get; set; }
        [JsonPropertyName("successCount")] public int SuccessCount { get; set; }
        [JsonPropertyName("failureCount")] public int FailureCount { get; set; }
        [JsonPropertyName("durationSeconds")] public double? DurationSeconds { get; set; }
    }
}
