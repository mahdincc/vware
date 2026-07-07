# Code Templates - Pipeline Monitor

این فایل شامل تمام کدهای آماده برای پیاده‌سازی است.

---

## 📁 File Structure

```
Client/VWare.Crawler.Service/
├── Configuration/
│   └── PipelineMonitorServiceExtensions.cs
├── Controllers/
│   └── PipelineMonitorController.cs
└── Core/AI/PipelineMonitor/
    ├── IPipelineMonitor.cs
    ├── PipelineMonitorService.cs
    ├── PipelineMonitorBackgroundService.cs
    ├── PipelineMonitorModels.cs
    └── PipelineMonitorOptions.cs
```

---

## 📁 File 1: PipelineMonitorOptions.cs

```csharp
namespace VWare.Crawler.Service.Core.AI.PipelineMonitor;

public sealed class PipelineMonitorOptions
{
    public const string SectionName = "PipelineMonitor";

    public bool Enabled { get; set; } = true;
    public int IntervalMinutes { get; set; } = 15;
    public int SampleSize { get; set; } = 5;
    public int MaxLogLinesToAnalyze { get; set; } = 200;
    public int AnalysisTimeoutSeconds { get; set; } = 30;  // NFR-1.1
    public LogPathsConfig LogPaths { get; set; } = new();
    public AlertThresholdsConfig AlertThresholds { get; set; } = new();
    public string AiModel { get; set; } = "claude-3-5-haiku-20241022";
    public bool SendTelegramAlerts { get; set; } = true;
    public bool PersistAnalysisResults { get; set; } = true;
    public string AnalysisHistoryPath { get; set; } = "logs/pipeline-analysis";
}

public sealed class LogPathsConfig
{
    public string CrawlerServiceLogs { get; set; } = "logs";
    public string CalculatorServiceLogs { get; set; } = "../VWare.Calculator.Service/logs";
    public string SnappShopServiceLogs { get; set; } = "../VWare.SnappShop.Service/logs";
    public string TapsiShopServiceLogs { get; set; } = "../Viravin.TapsiShop.Service/logs";
}

public sealed class AlertThresholdsConfig
{
    public double MaxFailureRate { get; set; } = 0.1;
    public int MaxCrawlerDurationMinutes { get; set; } = 30;
    public int MaxCalculatorDurationMinutes { get; set; } = 15;
    public int MinItemsPerRun { get; set; } = 10;
    public int MaxConsecutiveFailures { get; set; } = 3;
}
```

---

## 📁 File 2: PipelineMonitorModels.cs

```csharp
using System.Text.Json.Serialization;

namespace VWare.Crawler.Service.Core.AI.PipelineMonitor;

#region Enums

public enum PipelineStage
{
    FindLink,           // یافتن لینک محصول از ایندکس‌ها (ADDED!)
    Crawl,              // کراول از سایت تأمین‌کننده
    StoreToDatabase,    // ذخیره در دیتابیس
    Calculate,          // محاسبه قیمت نهایی
    UpdateMarketplace   // آپدیت در مارکت‌پلیس
}

public enum PipelineRunStatus { Pending, Running, Completed, CompletedWithWarnings, Failed, TimedOut }
public enum PipelineHealthStatus { Healthy, Warning, Critical, Unknown }
public enum IssueSeverity { Info, Low, Medium, High, Critical }
public enum ItemStepStatus { NotReached, Processing, Completed, Failed, Skipped }

#endregion

#region Analysis Results

public sealed record PipelineAnalysisResult
{
    public required string AnalysisId { get; init; }
    public required DateTime AnalyzedAtUtc { get; init; }
    public required PipelineHealthStatus OverallHealth { get; init; }
    public required string Summary { get; init; }
    public string? ServiceName { get; init; }  // ADDED: for service-specific analysis
    public List<PipelineIssue> Issues { get; init; } = [];
    public List<string> Recommendations { get; init; } = [];
    public PipelineMetrics Metrics { get; init; } = new();
    public string? RawAiResponse { get; init; }
    public int TokensUsed { get; init; }
    public long AnalysisDurationMs { get; init; }
}

public sealed record PipelineIssue
{
    public required string IssueId { get; init; }
    public required IssueSeverity Severity { get; init; }
    public required PipelineStage AffectedStage { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public string? RootCause { get; init; }
    public List<string> AffectedItems { get; init; } = [];
    public string? SuggestedFix { get; init; }
}

public sealed record PipelineMetrics
{
    public double OverallSuccessRate { get; init; }
    public double CrawlSuccessRate { get; init; }
    public double CalculatorSuccessRate { get; init; }
    public double UpdateSuccessRate { get; init; }
    public int TotalItemsProcessed { get; init; }
    public int TotalErrors { get; init; }
    public int TotalWarnings { get; init; }
    public int SkippedCount { get; init; }  // ADDED from CalculatorRun
    public int UpdatesAppliedCount { get; init; }  // ADDED from CalculatorRun
    public TimeSpan AverageCrawlDuration { get; init; }
    public TimeSpan AverageCalculatorDuration { get; init; }
    public Dictionary<string, int> ErrorsByType { get; init; } = [];
    public Dictionary<string, int> WarningsByType { get; init; } = [];
}

#endregion

#region Item Trace

public sealed record ItemTraceResult
{
    public required string ItemIdentifier { get; init; }
    public required DateTime TracedAtUtc { get; init; }
    public List<ItemTraceStep> Steps { get; init; } = [];
    public bool CompletedSuccessfully { get; init; }
    public string? FailurePoint { get; init; }
    public string? FailureReason { get; init; }
    public string AiAnalysis { get; init; } = "";
}

public sealed record ItemTraceStep
{
    public required PipelineStage Stage { get; init; }
    public required string ServiceName { get; init; }
    public required DateTime TimestampUtc { get; init; }
    public required ItemStepStatus Status { get; init; }
    public string? InputData { get; init; }
    public string? OutputData { get; init; }
    public string? ErrorMessage { get; init; }
    public TimeSpan? Duration { get; init; }
    public long? RelatedEntityId { get; init; }  // ADDED: CrawlerRunId, CalculatorRunId, etc.
}

#endregion

#region Status

public sealed record PipelineStatusSummary
{
    public required PipelineHealthStatus OverallHealth { get; init; }
    public required DateTime CheckedAtUtc { get; init; }
    public Dictionary<string, ServiceStatus> Services { get; init; } = [];
    public int ActiveRuns { get; init; }
    public int PendingItems { get; init; }
    public DateTime? LastSuccessfulRun { get; init; }
    public List<string> ActiveAlerts { get; init; } = [];
}

public sealed record ServiceStatus
{
    public required string ServiceName { get; init; }
    public required bool IsRunning { get; init; }
    public required PipelineHealthStatus Health { get; init; }
    public DateTime? LastRunAt { get; init; }
    public DateTime? NextScheduledRunAt { get; init; }
    public int RecentSuccessCount { get; init; }
    public int RecentFailureCount { get; init; }
    public string? LastError { get; init; }
    public string? CurrentShop { get; init; }  // ADDED: for per-shop crawler status
}

#endregion

#region AI Request/Response (for sending to GapGPT)

public sealed record PipelineAnalysisRequest
{
    [JsonPropertyName("runs")]
    public List<RunSummary> Runs { get; init; } = [];
    
    [JsonPropertyName("logs")]
    public List<LogEntry> Logs { get; init; } = [];
    
    [JsonPropertyName("database_stats")]
    public DatabaseStats? DatabaseStats { get; init; }
}

public sealed record RunSummary
{
    [JsonPropertyName("service")] public string Service { get; init; } = "";
    [JsonPropertyName("stage")] public string Stage { get; init; } = "";
    [JsonPropertyName("status")] public string Status { get; init; } = "";
    [JsonPropertyName("started_at")] public string StartedAt { get; init; } = "";
    [JsonPropertyName("duration_seconds")] public double? DurationSeconds { get; init; }
    [JsonPropertyName("total_items")] public int TotalItems { get; init; }
    [JsonPropertyName("success_count")] public int SuccessCount { get; init; }
    [JsonPropertyName("failed_count")] public int FailedCount { get; init; }
    [JsonPropertyName("skipped_count")] public int SkippedCount { get; init; }  // ADDED
    [JsonPropertyName("updates_applied")] public int UpdatesApplied { get; init; }  // ADDED
    [JsonPropertyName("error_message")] public string? ErrorMessage { get; init; }
    [JsonPropertyName("shop")] public string? Shop { get; init; }  // ADDED
}

public sealed record LogEntry
{
    [JsonPropertyName("timestamp")] public string Timestamp { get; init; } = "";
    [JsonPropertyName("level")] public string Level { get; init; } = "";
    [JsonPropertyName("message")] public string Message { get; init; } = "";
    [JsonPropertyName("service")] public string Service { get; init; } = "";
}

public sealed record DatabaseStats
{
    [JsonPropertyName("crawler_runs_24h")] public int CrawlerRuns24h { get; init; }
    [JsonPropertyName("calculator_runs_24h")] public int CalculatorRuns24h { get; init; }
    [JsonPropertyName("pending_updates")] public int PendingUpdates { get; init; }
    [JsonPropertyName("failed_updates")] public int FailedUpdates { get; init; }
    [JsonPropertyName("last_successful_crawl")] public string? LastSuccessfulCrawl { get; init; }
    [JsonPropertyName("last_successful_calculation")] public string? LastSuccessfulCalculation { get; init; }
    [JsonPropertyName("total_products")] public int TotalProducts { get; init; }
    [JsonPropertyName("active_suppliers")] public int ActiveSuppliers { get; init; }
}

#endregion

#region AI Response (from GapGPT)

public sealed record AiAnalysisResponse
{
    [JsonPropertyName("health_status")] public string HealthStatus { get; init; } = "unknown";
    [JsonPropertyName("summary")] public string Summary { get; init; } = "";
    [JsonPropertyName("issues")] public List<AiIssue> Issues { get; init; } = [];
    [JsonPropertyName("recommendations")] public List<string> Recommendations { get; init; } = [];
    [JsonPropertyName("metrics")] public AiMetrics? Metrics { get; init; }
}

public sealed record AiIssue
{
    [JsonPropertyName("severity")] public string Severity { get; init; } = "info";
    [JsonPropertyName("stage")] public string Stage { get; init; } = "";
    [JsonPropertyName("title")] public string Title { get; init; } = "";
    [JsonPropertyName("description")] public string Description { get; init; } = "";
    [JsonPropertyName("root_cause")] public string? RootCause { get; init; }
    [JsonPropertyName("suggested_fix")] public string? SuggestedFix { get; init; }
    [JsonPropertyName("affected_items")] public List<string>? AffectedItems { get; init; }
}

public sealed record AiMetrics
{
    [JsonPropertyName("overall_success_rate")] public double OverallSuccessRate { get; init; }
    [JsonPropertyName("crawl_success_rate")] public double CrawlSuccessRate { get; init; }
    [JsonPropertyName("calculator_success_rate")] public double CalculatorSuccessRate { get; init; }
    [JsonPropertyName("update_success_rate")] public double UpdateSuccessRate { get; init; }
    [JsonPropertyName("total_errors")] public int TotalErrors { get; init; }
    [JsonPropertyName("total_warnings")] public int TotalWarnings { get; init; }
}

#endregion
```

---

## 📁 File 3: IPipelineMonitor.cs

```csharp
namespace VWare.Crawler.Service.Core.AI.PipelineMonitor;

public interface IPipelineMonitor
{
    bool IsConfigured { get; }
    
    Task<PipelineAnalysisResult> AnalyzePipelineHealthAsync(
        CancellationToken cancellationToken = default);
    
    Task<PipelineAnalysisResult> AnalyzeServiceRunsAsync(
        string serviceName,
        int sampleSize = 5,
        CancellationToken cancellationToken = default);
    
    Task<ItemTraceResult> TraceItemThroughPipelineAsync(
        string itemIdentifier,
        int maxResults = 10,  // ADDED: pagination
        CancellationToken cancellationToken = default);
    
    Task<IReadOnlyList<PipelineAnalysisResult>> GetRecentAnalysesAsync(
        int count = 10,
        CancellationToken cancellationToken = default);
    
    Task<PipelineStatusSummary> GetCurrentStatusAsync(
        CancellationToken cancellationToken = default);
}
```

---

## 📁 File 4: PipelineMonitorServiceExtensions.cs

```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using VWare.Crawler.Service.Core.AI.PipelineMonitor;

namespace VWare.Crawler.Service.Configuration;

public static class PipelineMonitorServiceExtensions
{
    public static IServiceCollection AddPipelineMonitor(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<PipelineMonitorOptions>(
            configuration.GetSection(PipelineMonitorOptions.SectionName));

        // Use Singleton with IServiceScopeFactory for DbContext access
        services.AddSingleton<IPipelineMonitor, PipelineMonitorService>();
        services.AddHostedService<PipelineMonitorBackgroundService>();

        return services;
    }
}
```

---

## 📁 File 5: PipelineMonitorController.cs

```csharp
using Microsoft.AspNetCore.Mvc;
using VWare.Crawler.Service.Core.AI.PipelineMonitor;

namespace VWare.Crawler.Service.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PipelineMonitorController : ControllerBase
{
    private readonly IPipelineMonitor _monitor;
    private readonly ILogger<PipelineMonitorController> _logger;

    public PipelineMonitorController(IPipelineMonitor monitor, ILogger<PipelineMonitorController> logger)
    {
        _monitor = monitor;
        _logger = logger;
    }

    [HttpGet("status")]
    public async Task<ActionResult<PipelineStatusSummary>> GetStatus(CancellationToken ct)
        => Ok(await _monitor.GetCurrentStatusAsync(ct));

    [HttpPost("analyze")]
    public async Task<ActionResult<PipelineAnalysisResult>> AnalyzePipeline(CancellationToken ct)
    {
        if (!_monitor.IsConfigured)
            return StatusCode(503, new { error = "Pipeline Monitor is not configured. Check GapGPT settings." });
        
        _logger.LogInformation("Manual pipeline analysis requested");
        return Ok(await _monitor.AnalyzePipelineHealthAsync(ct));
    }

    [HttpPost("analyze/{serviceName}")]
    public async Task<ActionResult<PipelineAnalysisResult>> AnalyzeService(
        string serviceName, 
        [FromQuery] int sampleSize = 5, 
        CancellationToken ct = default)
    {
        if (!_monitor.IsConfigured)
            return StatusCode(503, new { error = "Pipeline Monitor is not configured." });
        
        var validServices = new[] { "crawler", "calculator", "snappshop", "tapsishop" };
        if (!validServices.Contains(serviceName.ToLowerInvariant()))
            return BadRequest(new { error = $"Invalid service. Must be one of: {string.Join(", ", validServices)}" });
        
        return Ok(await _monitor.AnalyzeServiceRunsAsync(serviceName, sampleSize, ct));
    }

    [HttpGet("trace/{itemIdentifier}")]
    public async Task<ActionResult<ItemTraceResult>> TraceItem(
        string itemIdentifier,
        [FromQuery] int maxResults = 10,  // ADDED: pagination
        CancellationToken ct = default)
    {
        if (!_monitor.IsConfigured)
            return StatusCode(503, new { error = "Pipeline Monitor is not configured." });
        
        return Ok(await _monitor.TraceItemThroughPipelineAsync(itemIdentifier, maxResults, ct));
    }

    [HttpGet("history")]
    public async Task<ActionResult<IReadOnlyList<PipelineAnalysisResult>>> GetHistory(
        [FromQuery] int count = 10, 
        CancellationToken ct = default)
        => Ok(await _monitor.GetRecentAnalysesAsync(count, ct));

    [HttpGet("ready")]
    public ActionResult<object> CheckReadiness()
        => Ok(new
        {
            IsConfigured = _monitor.IsConfigured,
            Message = _monitor.IsConfigured 
                ? "Pipeline Monitor is ready" 
                : "Pipeline Monitor is not configured. Ensure GapGPT is enabled and API key is set."
        });
}
```

---

## 📁 File 6: PipelineMonitorBackgroundService.cs

```csharp
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace VWare.Crawler.Service.Core.AI.PipelineMonitor;

public sealed class PipelineMonitorBackgroundService : BackgroundService
{
    private readonly IPipelineMonitor _monitor;
    private readonly PipelineMonitorOptions _options;
    private readonly ILogger<PipelineMonitorBackgroundService> _logger;

    public PipelineMonitorBackgroundService(
        IPipelineMonitor monitor,
        IOptions<PipelineMonitorOptions> options,
        ILogger<PipelineMonitorBackgroundService> logger)
    {
        _monitor = monitor;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Pipeline Monitor is disabled");
            return;
        }

        _logger.LogInformation("Pipeline Monitor started. Interval: {Interval} min", _options.IntervalMinutes);

        // Wait before first run to let other services initialize
        await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunAnalysisAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // IMPORTANT: Don't let the background service crash
                _logger.LogError(ex, "Pipeline Monitor analysis failed, will retry next interval");
            }

            try
            {
                await Task.Delay(TimeSpan.FromMinutes(_options.IntervalMinutes), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("Pipeline Monitor stopped");
    }

    private async Task RunAnalysisAsync(CancellationToken cancellationToken)
    {
        if (!_monitor.IsConfigured)
        {
            _logger.LogWarning("Pipeline Monitor not configured. Skipping analysis.");
            return;
        }

        _logger.LogInformation("Starting scheduled pipeline health analysis");
        
        var result = await _monitor.AnalyzePipelineHealthAsync(cancellationToken);
        
        LogAnalysisResult(result);

        if (result.OverallHealth == PipelineHealthStatus.Critical)
        {
            _logger.LogError("CRITICAL: Pipeline health is critical! Summary: {Summary}", result.Summary);
            // TODO: Send Telegram alert
        }
    }

    private void LogAnalysisResult(PipelineAnalysisResult result)
    {
        var logLevel = result.OverallHealth switch
        {
            PipelineHealthStatus.Critical => LogLevel.Error,
            PipelineHealthStatus.Warning => LogLevel.Warning,
            _ => LogLevel.Information
        };

        _logger.Log(logLevel,
            "Pipeline analysis: Health={Health}, Issues={Issues}, Duration={Duration}ms",
            result.OverallHealth, result.Issues.Count, result.AnalysisDurationMs);
    }
}
```

---

## 📁 File 7: PipelineMonitorService.cs (Key Methods Only)

```csharp
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace VWare.Crawler.Service.Core.AI.PipelineMonitor;

public sealed partial class PipelineMonitorService : IPipelineMonitor
{
    private readonly IGapGptClient _gapGpt;
    private readonly IServiceScopeFactory _scopeFactory;  // NOT IServiceProvider!
    private readonly PipelineMonitorOptions _options;
    private readonly ILogger<PipelineMonitorService> _logger;
    private readonly SemaphoreSlim _analysisLock = new(1, 1);  // Concurrent protection

    public PipelineMonitorService(
        IGapGptClient gapGpt,
        IServiceScopeFactory scopeFactory,  // CHANGED from IServiceProvider
        IOptions<PipelineMonitorOptions> options,
        ILogger<PipelineMonitorService> logger)
    {
        _gapGpt = gapGpt;
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    public bool IsConfigured => _options.Enabled && _gapGpt.IsConfigured;

    public async Task<PipelineAnalysisResult> AnalyzePipelineHealthAsync(CancellationToken cancellationToken = default)
    {
        // Concurrent protection
        if (!await _analysisLock.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken))
        {
            return new PipelineAnalysisResult
            {
                AnalysisId = "locked",
                AnalyzedAtUtc = DateTime.UtcNow,
                OverallHealth = PipelineHealthStatus.Unknown,
                Summary = "تحلیل دیگری در حال اجراست. لطفاً چند ثانیه صبر کنید."
            };
        }

        try
        {
            var sw = Stopwatch.StartNew();
            var analysisId = Guid.NewGuid().ToString("N")[..8];
            
            // Timeout for NFR-1.1 (30 seconds)
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(_options.AnalysisTimeoutSeconds));

            // Collect data
            var request = await CollectPipelineDataAsync(cts.Token);
            
            // Call AI
            var prompt = BuildAnalysisPrompt(request);
            var aiResponse = await _gapGpt.SendChatWithSystemAsync(
                GetSystemPrompt(),
                prompt,
                model: _options.AiModel,
                temperature: 0.2,
                maxTokens: 2048,
                jsonMode: true,
                cancellationToken: cts.Token);

            // Parse with fallback
            var aiResult = ParseAiResponseSafe(aiResponse);
            
            sw.Stop();
            
            var result = MapToResult(analysisId, aiResult, aiResponse, sw.ElapsedMilliseconds);
            
            // Persist if enabled
            if (_options.PersistAnalysisResults)
                await PersistAnalysisResultAsync(result);
            
            return result;
        }
        finally
        {
            _analysisLock.Release();
        }
    }

    // Safe JSON parsing with fallback
    private AiAnalysisResponse ParseAiResponseSafe(string response)
    {
        try
        {
            return JsonSerializer.Deserialize<AiAnalysisResponse>(response) ?? new();
        }
        catch (JsonException)
        {
            // Try markdown code block
            var match = Regex.Match(response, @"```json\s*([\s\S]*?)\s*```");
            if (match.Success)
            {
                try
                {
                    return JsonSerializer.Deserialize<AiAnalysisResponse>(match.Groups[1].Value) ?? new();
                }
                catch { }
            }
            
            // Fallback
            return new AiAnalysisResponse
            {
                HealthStatus = "unknown",
                Summary = $"پاسخ AI قابل پردازش نبود: {response[..Math.Min(200, response.Length)]}..."
            };
        }
    }

    // Read logs with proper file sharing
    private async Task<List<LogEntry>> ReadLogsAsync(string logPath, string serviceName, CancellationToken ct)
    {
        var entries = new List<LogEntry>();
        
        if (!Directory.Exists(logPath)) return entries;
        
        var logFile = Directory.GetFiles(logPath, "*.log")
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
            
        if (logFile == null) return entries;
        
        // IMPORTANT: FileShare.ReadWrite to avoid locking issues
        using var stream = new FileStream(logFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        
        // Read last N lines
        var lines = new Queue<string>();
        while (!reader.EndOfStream)
        {
            var line = await reader.ReadLineAsync(ct);
            if (line != null)
            {
                if (lines.Count >= _options.MaxLogLinesToAnalyze)
                    lines.Dequeue();
                lines.Enqueue(line);
            }
        }
        
        foreach (var line in lines)
        {
            var parsed = ParseLogLine(line, serviceName);
            if (parsed != null) entries.Add(parsed);
        }
        
        return entries;
    }

    // Data masking before sending to AI
    private string MaskSensitiveData(string input)
    {
        input = Regex.Replace(input, @"sk-[\w]+", "sk-***");
        input = Regex.Replace(input, @"eyJ[\w\.\-]+", "[JWT_TOKEN]");
        input = Regex.Replace(input, @"09\d{9}", m => m.Value[..4] + "***" + m.Value[7..]);
        input = Regex.Replace(input, @"Server=[\w\.\-]+;[^""]*", "[CONNECTION_STRING]");
        return input;
    }
    
    // ... rest of implementation
}
```

---

## ✅ Key Implementation Notes

1. **IServiceScopeFactory** - استفاده شده به جای IServiceProvider
2. **SemaphoreSlim** - برای concurrent protection
3. **CancellationTokenSource** - با timeout جداگانه (30 ثانیه)
4. **FileShare.ReadWrite** - برای جلوگیری از file locking
5. **ParseAiResponseSafe** - با fallback برای JSON نامعتبر
6. **MaskSensitiveData** - برای امنیت داده‌ها
7. **PipelineStage** - شامل 5 مرحله (با FindLink)
8. **RelatedEntityId** - در ItemTraceStep اضافه شده
