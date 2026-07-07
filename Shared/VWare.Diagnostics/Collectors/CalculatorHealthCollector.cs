using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using VWare.Diagnostics.Models;
using VWare.Diagnostics.Redaction;

namespace VWare.Diagnostics.Collectors;

/// <summary>
/// Collects health diagnostics from calculator output files.
/// Analyzes calculations.jsonl and updates-log.jsonl without making API calls.
/// </summary>
public class CalculatorHealthCollector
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
    private readonly string _inputDir;

    public CalculatorHealthCollector(
        string baseDir,
        string outputDir = "output",
        string logsDir = "logs",
        string inputDir = "input")
    {
        _baseDir = baseDir;
        _outputDir = outputDir;
        _logsDir = logsDir;
        _inputDir = inputDir;
    }

    /// <summary>
    /// Collects health report from calculator outputs.
    /// </summary>
    public async Task<CalculatorHealthReport> CollectAsync(
        string toolVersion,
        string? productsMapPath = null,
        string? configPath = null,
        string? crawlerInputPath = null)
    {
        var report = new CalculatorHealthReport
        {
            GeneratedAt = DateTime.UtcNow,
            ToolName = "VWare-Calculator",
            ToolVersion = toolVersion,
            Environment = new EnvironmentInfo
            {
                Os = RuntimeInformation.OSDescription,
                Arch = RuntimeInformation.ProcessArchitecture.ToString(),
                WorkingDirectory = RedactionEngine.RedactPath(_baseDir),
                DotNetVersion = RuntimeInformation.FrameworkDescription
            }
        };

        // Check input files
        await CheckInputFilesAsync(report, productsMapPath, configPath, crawlerInputPath);

        // Analyze calculations.jsonl
        var calculationsPath = Path.Combine(_baseDir, _outputDir, "calculations.jsonl");
        await AnalyzeCalculationsAsync(report, calculationsPath);

        // Analyze updates-log.jsonl
        var updatesPath = Path.Combine(_baseDir, _outputDir, "updates-log.jsonl");
        await AnalyzeUpdatesAsync(report, updatesPath);

        // Check token
        report.TokenConfigured = !string.IsNullOrWhiteSpace(
            Environment.GetEnvironmentVariable("SNAPPSHOP_TOKEN"));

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

        var logFiles = Directory.GetFiles(logsPath, "calculator-*.log")
            .OrderByDescending(f => File.GetLastWriteTimeUtc(f))
            .Take(maxFiles)
            .ToList();

        if (logFiles.Count == 0)
        {
            return "No calculator log files found.";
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
        var updatesPath = Path.Combine(_baseDir, _outputDir, "updates-log.jsonl");

        if (!File.Exists(updatesPath)) return failures;

        await foreach (var line in File.ReadLinesAsync(updatesPath))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (failures.Count >= maxCount) break;

            try
            {
                using var doc = JsonDocument.Parse(line);
                var type = doc.RootElement.TryGetProperty("type", out var t) ? t.GetString() : null;
                if (type == "summary") continue;

                var status = doc.RootElement.TryGetProperty("status", out var s) ? s.GetString() : null;
                if (status != "failed") continue;

                var redacted = new
                {
                    runId = doc.RootElement.TryGetProperty("runId", out var r) ? r.GetString() : null,
                    productId = doc.RootElement.TryGetProperty("productId", out var p) ? p.GetString() : null,
                    status = "failed",
                    httpStatus = doc.RootElement.TryGetProperty("httpStatus", out var h) ? h.GetInt32() : (int?)null,
                    errorCode = doc.RootElement.TryGetProperty("errorCode", out var e) ? e.GetString() : null,
                    errorMessage = RedactionEngine.RedactSecrets(doc.RootElement.TryGetProperty("errorMessage", out var m) ? m.GetString() ?? "" : ""),
                    durationMs = doc.RootElement.TryGetProperty("durationMs", out var d) ? d.GetInt64() : (long?)null
                };
                failures.Add(redacted);
            }
            catch { /* skip */ }
        }

        return failures;
    }

    /// <summary>
    /// Generates human-readable text report.
    /// </summary>
    public string GenerateTextReport(CalculatorHealthReport report)
    {
        var sb = new StringBuilder();

        sb.AppendLine("=".PadRight(60, '='));
        sb.AppendLine("  VWare Calculator - Health Diagnostics Report");
        sb.AppendLine("=".PadRight(60, '='));
        sb.AppendLine();

        sb.AppendLine($"Generated:     {report.GeneratedAt:yyyy-MM-dd HH:mm:ss} UTC");
        sb.AppendLine($"Tool Version:  {report.ToolVersion}");
        sb.AppendLine($"OS:            {report.Environment?.Os}");
        sb.AppendLine($"Architecture:  {report.Environment?.Arch}");
        sb.AppendLine($"Working Dir:   {report.Environment?.WorkingDirectory}");
        sb.AppendLine($"Mode:          {report.Mode}");
        sb.AppendLine($"Token Set:     {(report.TokenConfigured ? "Yes" : "No")}");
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

        sb.AppendLine("PRODUCTS:");
        sb.AppendLine($"  Total:    {report.ProductsTotal}");
        sb.AppendLine($"  Enabled:  {report.ProductsEnabled}");
        sb.AppendLine();

        if (report.LastRun != null)
        {
            sb.AppendLine("LAST RUN:");
            sb.AppendLine($"  Run ID:     {report.LastRun.RunId}");
            sb.AppendLine($"  Timestamp:  {report.LastRun.Timestamp:yyyy-MM-dd HH:mm:ss} UTC");
            sb.AppendLine();
        }

        if (report.Calculations != null)
        {
            sb.AppendLine("CALCULATIONS:");
            sb.AppendLine($"  Processed:          {report.Calculations.ProcessedCount}");
            sb.AppendLine($"  Matched w/ Crawl:   {report.Calculations.MatchedWithCrawl}");
            sb.AppendLine($"  Skipped (no data):  {report.Calculations.SkippedNoCrawlData}");
            sb.AppendLine($"  Will Update:        {report.Calculations.UpdateCount}");
            sb.AppendLine($"  Skipped (unchanged):{report.Calculations.SkippedUnchangedCount}");
            sb.AppendLine();
        }

        if (report.DecisionBreakdown.Count > 0)
        {
            sb.AppendLine("DECISION BREAKDOWN:");
            foreach (var d in report.DecisionBreakdown)
            {
                sb.AppendLine($"  {d.Decision,-20} {d.Count,5}");
            }
            sb.AppendLine();
        }

        if (report.PriceStats != null)
        {
            sb.AppendLine("PRICE STATISTICS:");
            sb.AppendLine($"  Min Price:        {report.PriceStats.MinPrice:N0}");
            sb.AppendLine($"  Max Price:        {report.PriceStats.MaxPrice:N0}");
            sb.AppendLine($"  Avg Price:        {report.PriceStats.AvgPrice:N0}");
            sb.AppendLine($"  At Min Profit:    {report.PriceStats.CountAtMinProfit}");
            sb.AppendLine();
        }

        if (report.SnappShopUpdates != null)
        {
            sb.AppendLine("SNAPPSHOP UPDATES:");
            sb.AppendLine($"  Attempted:  {report.SnappShopUpdates.Attempted}");
            sb.AppendLine($"  Success:    {report.SnappShopUpdates.Success}");
            sb.AppendLine($"  Failed:     {report.SnappShopUpdates.Failed}");
            sb.AppendLine($"  Dry Run:    {report.SnappShopUpdates.DryRunCount}");
            sb.AppendLine();
        }

        if (report.FailuresByErrorCode.Count > 0)
        {
            sb.AppendLine("FAILURES BY ERROR CODE:");
            foreach (var g in report.FailuresByErrorCode)
            {
                sb.AppendLine($"  {g.ErrorCode,-20} {g.Count,5}");
            }
            sb.AppendLine();
        }

        if (report.FailuresByHttpStatus.Count > 0)
        {
            sb.AppendLine("FAILURES BY HTTP STATUS:");
            foreach (var g in report.FailuresByHttpStatus)
            {
                sb.AppendLine($"  HTTP {g.HttpStatus,-15} {g.Count,5}");
            }
            sb.AppendLine();
        }

        sb.AppendLine("=".PadRight(60, '='));
        sb.AppendLine("  End of Report");
        sb.AppendLine("=".PadRight(60, '='));

        return sb.ToString();
    }

    private async Task CheckInputFilesAsync(
        CalculatorHealthReport report,
        string? productsMapPath,
        string? configPath,
        string? crawlerInputPath)
    {
        var files = new[]
        {
            (Name: "products-map.json", Path: productsMapPath ?? Path.Combine(_baseDir, _inputDir, "products-map.json")),
            (Name: "config.json", Path: configPath ?? Path.Combine(_baseDir, _inputDir, "config.json")),
            (Name: "crawler-input", Path: crawlerInputPath ?? Path.Combine(_baseDir, _outputDir, "results.jsonl"))
        };

        foreach (var file in files)
        {
            var fullPath = Path.GetFullPath(file.Path);
            if (File.Exists(fullPath))
            {
                var info = new FileInfo(fullPath);
                report.InputFiles.Add(new InputFileInfo
                {
                    Name = file.Name,
                    Path = RedactionEngine.RedactPath(fullPath),
                    Exists = true,
                    SizeBytes = info.Length,
                    LastModified = info.LastWriteTimeUtc
                });

                // Parse products-map for count
                if (file.Name == "products-map.json")
                {
                    try
                    {
                        var json = await File.ReadAllTextAsync(fullPath);
                        using var doc = JsonDocument.Parse(json);
                        if (doc.RootElement.TryGetProperty("products", out var products) &&
                            products.ValueKind == JsonValueKind.Array)
                        {
                            var total = products.GetArrayLength();
                            var enabled = 0;
                            foreach (var p in products.EnumerateArray())
                            {
                                if (p.TryGetProperty("enabled", out var e) && e.GetBoolean())
                                    enabled++;
                            }
                            report.ProductsTotal = total;
                            report.ProductsEnabled = enabled;
                        }
                    }
                    catch { /* ignore parse errors */ }
                }
            }
            else
            {
                report.MissingFiles.Add(new MissingFile
                {
                    Path = RedactionEngine.RedactPath(fullPath),
                    Reason = $"{file.Name} not found"
                });
            }
        }
    }

    private async Task AnalyzeCalculationsAsync(CalculatorHealthReport report, string path)
    {
        if (!File.Exists(path))
        {
            report.MissingFiles.Add(new MissingFile
            {
                Path = RedactionEngine.RedactPath(path),
                Reason = "No calculations output. Run calculator first."
            });
            return;
        }

        report.InputFiles.Add(new InputFileInfo
        {
            Name = "calculations.jsonl",
            Path = RedactionEngine.RedactPath(path),
            Exists = true,
            SizeBytes = new FileInfo(path).Length,
            LastModified = File.GetLastWriteTimeUtc(path)
        });

        var records = new List<CalculationRecord>();

        await foreach (var line in File.ReadLinesAsync(path))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                var record = JsonSerializer.Deserialize<CalculationRecord>(line, JsonOptions);
                if (record != null) records.Add(record);
            }
            catch { /* skip malformed */ }
        }

        if (records.Count == 0) return;

        report.LastRun = new CalculatorLastRunInfo
        {
            RunId = records.FirstOrDefault()?.RunId,
            Timestamp = records.Max(r => r.Timestamp)
        };

        report.Calculations = new CalculationsInfo
        {
            ProcessedCount = records.Count,
            MatchedWithCrawl = records.Count(r => r.PurchaseCost.HasValue && r.PurchaseCost > 0),
            SkippedNoCrawlData = records.Count(r => r.Decision == "no_data"),
            UpdateCount = records.Count(r => r.WillUpdate == true),
            SkippedUnchangedCount = records.Count(r => r.Decision == "unchanged"),
            SkippedDisabledCount = 0
        };

        // Decision breakdown
        report.DecisionBreakdown = records
            .GroupBy(r => r.Decision ?? "unknown")
            .OrderByDescending(g => g.Count())
            .Select(g => new DecisionGroup { Decision = g.Key, Count = g.Count() })
            .ToList();

        // Price stats
        var withPrice = records.Where(r => r.ComputedPrice.HasValue && r.ComputedPrice > 0).ToList();
        if (withPrice.Count > 0)
        {
            var prices = withPrice.Select(r => r.ComputedPrice!.Value).ToList();
            report.PriceStats = new PriceStatsInfo
            {
                MinPrice = prices.Min(),
                MaxPrice = prices.Max(),
                AvgPrice = (long)prices.Average(),
                CountAtMinProfit = withPrice.Count(r => r.ComputedPrice == r.MinProfitPrice)
            };
        }
    }

    private async Task AnalyzeUpdatesAsync(CalculatorHealthReport report, string path)
    {
        if (!File.Exists(path))
        {
            report.MissingFiles.Add(new MissingFile
            {
                Path = RedactionEngine.RedactPath(path),
                Reason = "No updates log. Run calculator first."
            });
            return;
        }

        report.InputFiles.Add(new InputFileInfo
        {
            Name = "updates-log.jsonl",
            Path = RedactionEngine.RedactPath(path),
            Exists = true,
            SizeBytes = new FileInfo(path).Length,
            LastModified = File.GetLastWriteTimeUtc(path)
        });

        var updates = new List<UpdateRecord>();
        UpdateSummaryRecord? summary = null;

        await foreach (var line in File.ReadLinesAsync(path))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                using var doc = JsonDocument.Parse(line);
                var type = doc.RootElement.TryGetProperty("type", out var t) ? t.GetString() : null;

                if (type == "summary")
                {
                    summary = JsonSerializer.Deserialize<UpdateSummaryRecord>(line, JsonOptions);
                }
                else
                {
                    var update = JsonSerializer.Deserialize<UpdateRecord>(line, JsonOptions);
                    if (update != null) updates.Add(update);
                }
            }
            catch { /* skip malformed */ }
        }

        // Determine mode
        report.Mode = updates.Any(u => u.DryRun == false) ? "live" : "dry_run";

        report.SnappShopUpdates = new SnappShopUpdatesInfo
        {
            Attempted = updates.Count,
            Success = updates.Count(u => u.Status == "success" || u.Status == "dry_run"),
            Failed = updates.Count(u => u.Status == "failed"),
            DryRunCount = updates.Count(u => u.DryRun == true)
        };

        // Failures by HTTP status
        report.FailuresByHttpStatus = updates
            .Where(u => u.Status == "failed" && u.HttpStatus.HasValue)
            .GroupBy(u => u.HttpStatus!.Value)
            .OrderByDescending(g => g.Count())
            .Select(g => new HttpStatusGroup { HttpStatus = g.Key, Count = g.Count() })
            .ToList();

        // Failures by error code
        report.FailuresByErrorCode = updates
            .Where(u => u.Status == "failed" && !string.IsNullOrEmpty(u.ErrorCode))
            .GroupBy(u => u.ErrorCode!)
            .OrderByDescending(g => g.Count())
            .Select(g => new ErrorCodeGroup { ErrorCode = g.Key, Count = g.Count() })
            .ToList();

        // Use summary if available
        if (summary != null)
        {
            report.LastRun ??= new CalculatorLastRunInfo();
            report.LastRun.RunId ??= summary.RunId;
            report.Mode = summary.DryRun == true ? "dry_run" : "live";
        }
    }

    // Internal parsing models
    private class CalculationRecord
    {
        [JsonPropertyName("runId")] public string? RunId { get; set; }
        [JsonPropertyName("timestamp")] public DateTime? Timestamp { get; set; }
        [JsonPropertyName("purchaseCost")] public long? PurchaseCost { get; set; }
        [JsonPropertyName("computedPrice")] public long? ComputedPrice { get; set; }
        [JsonPropertyName("minProfitPrice")] public long? MinProfitPrice { get; set; }
        [JsonPropertyName("decision")] public string? Decision { get; set; }
        [JsonPropertyName("willUpdate")] public bool? WillUpdate { get; set; }
    }

    private class UpdateRecord
    {
        [JsonPropertyName("runId")] public string? RunId { get; set; }
        [JsonPropertyName("status")] public string? Status { get; set; }
        [JsonPropertyName("httpStatus")] public int? HttpStatus { get; set; }
        [JsonPropertyName("errorCode")] public string? ErrorCode { get; set; }
        [JsonPropertyName("errorMessage")] public string? ErrorMessage { get; set; }
        [JsonPropertyName("dryRun")] public bool? DryRun { get; set; }
        [JsonPropertyName("durationMs")] public long? DurationMs { get; set; }
    }

    private class UpdateSummaryRecord
    {
        [JsonPropertyName("type")] public string? Type { get; set; }
        [JsonPropertyName("runId")] public string? RunId { get; set; }
        [JsonPropertyName("dryRun")] public bool? DryRun { get; set; }
    }
}
