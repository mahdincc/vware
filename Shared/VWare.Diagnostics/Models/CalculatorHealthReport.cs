namespace VWare.Diagnostics.Models;

/// <summary>
/// Health diagnostic report for VWare Calculator.
/// </summary>
public class CalculatorHealthReport : HealthReportBase
{
    public string Mode { get; set; } = "unknown";  // "dry_run" or "live"
    public bool TokenConfigured { get; set; }
    public int ProductsTotal { get; set; }
    public int ProductsEnabled { get; set; }
    public CalculatorLastRunInfo? LastRun { get; set; }
    public CalculationsInfo? Calculations { get; set; }
    public List<DecisionGroup> DecisionBreakdown { get; set; } = new();
    public PriceStatsInfo? PriceStats { get; set; }
    public SnappShopUpdatesInfo? SnappShopUpdates { get; set; }
    public List<ErrorCodeGroup> FailuresByErrorCode { get; set; } = new();
    public List<HttpStatusGroup> FailuresByHttpStatus { get; set; } = new();
}

public class CalculatorLastRunInfo
{
    public string? RunId { get; set; }
    public DateTime? Timestamp { get; set; }
}

public class CalculationsInfo
{
    public int ProcessedCount { get; set; }
    public int MatchedWithCrawl { get; set; }
    public int SkippedNoCrawlData { get; set; }
    public int UpdateCount { get; set; }
    public int SkippedUnchangedCount { get; set; }
    public int SkippedDisabledCount { get; set; }
}

public class DecisionGroup
{
    public string Decision { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class PriceStatsInfo
{
    public long MinPrice { get; set; }
    public long MaxPrice { get; set; }
    public long AvgPrice { get; set; }
    public int CountAtMinProfit { get; set; }
}

public class SnappShopUpdatesInfo
{
    public int Attempted { get; set; }
    public int Success { get; set; }
    public int Failed { get; set; }
    public int DryRunCount { get; set; }
}
