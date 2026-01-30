using System.Text.Json.Serialization;

namespace VWare.Crawler.Service.Core.AI.PipelineMonitor;

#region Enums

/// <summary>
/// Stages in the VWare pipeline:
/// FindLink → Crawl → Store → Calculate → Update
/// </summary>
public enum PipelineStage
{
    FindLink,           // یافتن لینک محصول از ایندکس‌ها
    Crawl,              // کراول از سایت تأمین‌کننده
    StoreToDatabase,    // ذخیره در دیتابیس
    Calculate,          // محاسبه قیمت نهایی
    UpdateMarketplace   // آپدیت در مارکت‌پلیس
}

public enum PipelineRunStatus
{
    Pending,
    Running,
    Completed,
    CompletedWithWarnings,
    Failed,
    TimedOut
}

public enum PipelineHealthStatus
{
    Healthy,    // همه چیز عادی
    Warning,    // مشکلات جزئی
    Critical,   // نیاز به توجه فوری
    Unknown     // اطلاعات کافی نیست
}

public enum IssueSeverity
{
    Info,       // اطلاع‌رسانی
    Low,        // کم‌اهمیت
    Medium,     // متوسط
    High,       // مهم
    Critical    // بحرانی
}

public enum ItemStepStatus
{
    NotReached,  // هنوز به این مرحله نرسیده
    Processing,  // در حال پردازش
    Completed,   // موفق
    Failed,      // ناموفق
    Skipped      // رد شده (مثلاً به دلیل min profit)
}

#endregion

#region Analysis Results

/// <summary>
/// Full result of a pipeline health analysis.
/// </summary>
public sealed record PipelineAnalysisResult
{
    public required string AnalysisId { get; init; }
    public required DateTime AnalyzedAtUtc { get; init; }
    public required PipelineHealthStatus OverallHealth { get; init; }
    public required string Summary { get; init; }
    public string? ServiceName { get; init; }  // For service-specific analysis
    public List<PipelineIssue> Issues { get; init; } = [];
    public List<string> Recommendations { get; init; } = [];
    public PipelineMetrics Metrics { get; init; } = new();
    public string? RawAiResponse { get; init; }
    public int TokensUsed { get; init; }
    public long AnalysisDurationMs { get; init; }
}

/// <summary>
/// An identified issue in the pipeline.
/// </summary>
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

/// <summary>
/// Aggregated metrics from pipeline analysis.
/// </summary>
public sealed record PipelineMetrics
{
    public double OverallSuccessRate { get; init; }
    public double CrawlSuccessRate { get; init; }
    public double CalculatorSuccessRate { get; init; }
    public double UpdateSuccessRate { get; init; }
    public int TotalItemsProcessed { get; init; }
    public int TotalErrors { get; init; }
    public int TotalWarnings { get; init; }
    public int SkippedCount { get; init; }
    public int UpdatesAppliedCount { get; init; }
    public TimeSpan AverageCrawlDuration { get; init; }
    public TimeSpan AverageCalculatorDuration { get; init; }
    public Dictionary<string, int> ErrorsByType { get; init; } = [];
    public Dictionary<string, int> WarningsByType { get; init; } = [];
}

#endregion

#region Item Trace

/// <summary>
/// Result of tracing an item through the full pipeline.
/// </summary>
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

/// <summary>
/// A single step in the item trace through the pipeline.
/// </summary>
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
    public Guid? RelatedEntityId { get; init; }  // CrawlerRunId, CalculatorRunId, etc.
}

#endregion

#region Status

/// <summary>
/// Current status summary of the entire pipeline.
/// </summary>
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

/// <summary>
/// Status of an individual VWare service.
/// </summary>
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
    public string? CurrentShop { get; init; }  // For per-shop crawler status
}

#endregion

#region Pipeline Run Snapshot

/// <summary>
/// Snapshot of a pipeline run for internal data collection.
/// </summary>
public sealed record PipelineRunSnapshot
{
    public required string ServiceName { get; init; }
    public required string RunId { get; init; }
    public required PipelineStage Stage { get; init; }
    public required DateTime StartedAtUtc { get; init; }
    public DateTime? CompletedAtUtc { get; init; }
    public required PipelineRunStatus Status { get; init; }
    public int TotalItems { get; init; }
    public int SuccessCount { get; init; }
    public int FailedCount { get; init; }
    public int SkippedCount { get; init; }
    public string? ErrorMessage { get; init; }
    public List<string> Warnings { get; init; } = [];
    public List<string> RelevantLogLines { get; init; } = [];
    public Dictionary<string, object> Metadata { get; init; } = [];
}

#endregion

#region AI Request (sent to GapGPT)

/// <summary>
/// Data payload sent to AI for analysis.
/// </summary>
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
    [JsonPropertyName("skipped_count")] public int SkippedCount { get; init; }
    [JsonPropertyName("updates_applied")] public int UpdatesApplied { get; init; }
    [JsonPropertyName("error_message")] public string? ErrorMessage { get; init; }
    [JsonPropertyName("shop")] public string? Shop { get; init; }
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

/// <summary>
/// Parsed response from AI analysis.
/// </summary>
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
