namespace VWare.Diagnostics.Models;

/// <summary>
/// Health diagnostic report for VWare Crawler.
/// </summary>
public class CrawlerHealthReport : HealthReportBase
{
    public CrawlerLastRunInfo? LastRun { get; set; }
    public List<ErrorCodeGroup> FailuresByErrorCode { get; set; } = new();
    public List<DomainGroup> FailuresByDomain { get; set; } = new();
    public CrawlerDataQualityInfo? DataQuality { get; set; }
    public CrawlerPerformanceInfo? Performance { get; set; }
}

public class CrawlerLastRunInfo
{
    public string? RunId { get; set; }
    public DateTimeOffset? Timestamp { get; set; }
    public int UrlsTotal { get; set; }
    public int SuccessCount { get; set; }
    public int FailCount { get; set; }
    public double? DurationSeconds { get; set; }
}

public class DomainGroup
{
    public string Domain { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class CrawlerDataQualityInfo
{
    public int TotalRecords { get; set; }
    public int RecordsWithPrice { get; set; }
    public int RecordsWithTitle { get; set; }
    public int RecordsWithStockStatus { get; set; }
}

public class CrawlerPerformanceInfo
{
    public long AvgDurationMs { get; set; }
    public long MinDurationMs { get; set; }
    public long MaxDurationMs { get; set; }
    public long P50DurationMs { get; set; }
    public long P95DurationMs { get; set; }
}
