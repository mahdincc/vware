namespace VWare.Calculator.Service.Infrastructure.Qa;

/// <summary>
/// Calculator run mode - determines where output is sent.
/// </summary>
public enum RunMode
{
    /// <summary>
    /// Live mode: Updates SnappShop panel via API (production behavior).
    /// </summary>
    Live = 0,

    /// <summary>
    /// QA mode: Writes results to Google Sheets SnappShopQA tab.
    /// SnappShop API calls are BLOCKED in this mode.
    /// </summary>
    QA = 1
}
