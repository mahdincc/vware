namespace Viravin.TapsiShop.Service.Options;

/// <summary>
/// Configuration options for TapsiShopQA Google Sheet sink.
/// </summary>
public sealed class TapsiQaSheetOptions
{
    /// <summary>
    /// Google Sheet spreadsheet ID.
    /// Default: "1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0"
    /// </summary>
    public string SpreadsheetId { get; set; } = "1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0";

    /// <summary>
    /// Sheet tab name.
    /// Default: "TapsiShopQA"
    /// </summary>
    public string SheetName { get; set; } = "TapsiShopQA";

    /// <summary>
    /// Path to Google credentials JSON file.
    /// </summary>
    public string? CredentialsPath { get; set; }

    /// <summary>
    /// Whether QA sheet export is enabled.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Batch size for appending rows (max rows per API call).
    /// </summary>
    public int BatchSize { get; set; } = 100;
}
