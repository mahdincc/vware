namespace VWare.Crawler.Service.Core.AI.PipelineMonitor;

/// <summary>
/// Configuration options for AI-powered Pipeline Monitor.
/// سیستم مانیتورینگ هوشمند پایپلاین VWare با استفاده از GapGPT
/// </summary>
public sealed class PipelineMonitorOptions
{
    public const string SectionName = "PipelineMonitor";

    /// <summary>
    /// Whether the pipeline monitor is enabled.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// How often to run the monitor (in minutes).
    /// </summary>
    public int IntervalMinutes { get; set; } = 15;

    /// <summary>
    /// Number of recent runs to sample for analysis.
    /// </summary>
    public int SampleSize { get; set; } = 5;

    /// <summary>
    /// Maximum log lines to include in AI analysis.
    /// </summary>
    public int MaxLogLinesToAnalyze { get; set; } = 200;

    /// <summary>
    /// Timeout for AI analysis in seconds (NFR-1.1: max 30s).
    /// </summary>
    public int AnalysisTimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Paths to log files for different services.
    /// </summary>
    public LogPathsConfig LogPaths { get; set; } = new();

    /// <summary>
    /// Thresholds for alerting.
    /// </summary>
    public AlertThresholdsConfig AlertThresholds { get; set; } = new();

    /// <summary>
    /// AI model to use for analysis (defaults to Haiku for cost efficiency).
    /// </summary>
    public string AiModel { get; set; } = "claude-3-5-haiku-20241022";

    /// <summary>
    /// Whether to send Telegram notifications on issues.
    /// </summary>
    public bool SendTelegramAlerts { get; set; } = true;

    /// <summary>
    /// Whether to persist analysis results to disk.
    /// </summary>
    public bool PersistAnalysisResults { get; set; } = true;

    /// <summary>
    /// Directory path for persisted analysis history (JSON files).
    /// </summary>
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
    /// <summary>
    /// Maximum acceptable failure rate (0.0 - 1.0).
    /// </summary>
    public double MaxFailureRate { get; set; } = 0.1;

    /// <summary>
    /// Maximum acceptable duration for crawler run (minutes).
    /// </summary>
    public int MaxCrawlerDurationMinutes { get; set; } = 30;

    /// <summary>
    /// Maximum acceptable duration for calculator run (minutes).
    /// </summary>
    public int MaxCalculatorDurationMinutes { get; set; } = 15;

    /// <summary>
    /// Minimum number of items that should be processed per run.
    /// </summary>
    public int MinItemsPerRun { get; set; } = 10;

    /// <summary>
    /// Maximum consecutive failures before critical alert.
    /// </summary>
    public int MaxConsecutiveFailures { get; set; } = 3;
}
