namespace Viravin.TapsiShop.Service.Options;

/// <summary>
/// Configuration options for TapsiShopQA mode.
/// Configures Google Sheet connection and processing behavior.
/// </summary>
public sealed class TapsiShopQaOptions
{
    /// <summary>
    /// Google Spreadsheet ID.
    /// Default: "1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0"
    /// </summary>
    public string SpreadsheetId { get; set; } = "1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0";

    /// <summary>
    /// Sheet tab name for QA mode.
    /// Default: "TapsiShopQA"
    /// </summary>
    public string SheetName { get; set; } = "TapsiShopQA";

    /// <summary>
    /// Path to Google credentials JSON file.
    /// </summary>
    public string? CredentialsPath { get; set; }

    /// <summary>
    /// Whether to enable schema migration/header enforcement on startup.
    /// Default: true
    /// </summary>
    public bool EnforceSchema { get; set; } = true;

    /// <summary>
    /// Whether TapsiShopQA mode is enabled.
    /// Default: true
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Batch size for reading rows from Google Sheets.
    /// Default: 500
    /// </summary>
    public int ReadBatchSize { get; set; } = 500;

    /// <summary>
    /// Batch size for writing output updates to Google Sheets.
    /// Default: 50
    /// </summary>
    public int WriteBatchSize { get; set; } = 50;

    /// <summary>
    /// Maximum staleness (in hours) for supplier price data before warning.
    /// Default: 24
    /// </summary>
    public double MaxCrawlAgeHours { get; set; } = 24;

    /// <summary>
    /// Default stock to assign when enabled and DB lookup succeeds.
    /// Default: 2
    /// </summary>
    public int DefaultStock { get; set; } = 2;

    /// <summary>
    /// Stock value to assign when guard blocks the row.
    /// Default: 0
    /// </summary>
    public int BlockedStock { get; set; } = 0;

    /// <summary>
    /// Default rounding step for prices (must be multiple of 10).
    /// Default: 10000
    /// </summary>
    public long RoundingStepRial { get; set; } = 10000;

    /// <summary>
    /// Whether to fail the run if any row encounters an error.
    /// Default: false (continue processing other rows)
    /// </summary>
    public bool FailOnFirstError { get; set; } = false;

    /// <summary>
    /// Path to the run lock file for this mode.
    /// Default: Cache/Locks/TapsiShopQA.lock
    /// </summary>
    public string LockFilePath { get; set; } = Path.Combine("Cache", "Locks", "TapsiShopQA.lock");

    /// <summary>
    /// Whether to validate that no Tapsi API calls are made.
    /// If a Tapsi API call is attempted, the run fails immediately.
    /// Default: true
    /// </summary>
    public bool EnforceNoApiCalls { get; set; } = true;
}
