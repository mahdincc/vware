using System.ComponentModel.DataAnnotations;
using Domains.Enums;
using Domains.SeedWork;

namespace Domains;

/// <summary>
/// Represents a single execution of the Calculator service.
/// Used as the canonical run identifier for Calculator QA (not CrawlerRun).
/// </summary>
public class CalculatorRun : Entity
{
    public CalculatorRun() : base()
    {
        Status = CalculatorRunStatus.Pending;
        SnappShopOfferSnapshots = new List<SnappShopOfferSnapshot>();
    }

    /// <summary>
    /// Current status of the Calculator run.
    /// </summary>
    [Required]
    public CalculatorRunStatus Status { get; set; }

    /// <summary>
    /// When the Calculator run started (UTC).
    /// </summary>
    public DateTime StartedAtUtc { get; set; }

    /// <summary>
    /// When the Calculator run completed (UTC). Null if still running.
    /// </summary>
    public DateTime? CompletedAtUtc { get; set; }

    /// <summary>
    /// Total number of variants to process in this run.
    /// </summary>
    public int TotalVariants { get; set; }

    /// <summary>
    /// Number of variants successfully processed.
    /// </summary>
    public int SuccessCount { get; set; }

    /// <summary>
    /// Number of variants skipped (e.g., min profit violation).
    /// </summary>
    public int SkippedCount { get; set; }

    /// <summary>
    /// Number of variants that failed processing.
    /// </summary>
    public int FailedCount { get; set; }

    /// <summary>
    /// Number of price updates actually applied to SnappShop.
    /// </summary>
    public int UpdatesAppliedCount { get; set; }

    /// <summary>
    /// Source/trigger of this run (e.g., "Scheduled", "Manual", "CLI").
    /// </summary>
    public string? Source { get; set; }

    /// <summary>
    /// Optional run key for correlation/deduplication.
    /// </summary>
    public string? RunKey { get; set; }

    /// <summary>
    /// JSON serialized run options/settings used for this execution.
    /// </summary>
    public string? OptionsJson { get; set; }

    /// <summary>
    /// Error message if the run failed.
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Duration of the run in milliseconds.
    /// </summary>
    public long? DurationMs { get; set; }

    /// <summary>
    /// Whether QA export was triggered for this run.
    /// </summary>
    public bool QaExported { get; set; }

    /// <summary>
    /// When QA export completed (UTC). Null if not exported.
    /// </summary>
    public DateTime? QaExportedAtUtc { get; set; }

    /// <summary>
    /// Navigation property to snapshots created during this run.
    /// </summary>
    public virtual IList<SnappShopOfferSnapshot> SnappShopOfferSnapshots { get; private set; }
}
