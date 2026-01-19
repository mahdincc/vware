namespace VWare.Crawler.Service.CrawlerGenerator;

/// <summary>
/// Configuration options for the crawler generator module.
/// </summary>
public sealed class CrawlerGeneratorOptions
{
    public const string SectionName = "CrawlerGenerator";

    /// <summary>
    /// Enable/disable the crawler generator feature.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Directory to store recorded HAR files.
    /// </summary>
    public string HarOutputDirectory { get; set; } = "./hars";

    /// <summary>
    /// Directory to store generated crawler code.
    /// </summary>
    public string CodeOutputDirectory { get; set; } = "./Generated";

    /// <summary>
    /// Timeout in seconds for page load during HAR recording.
    /// </summary>
    public int PageLoadTimeoutSeconds { get; set; } = 60;

    /// <summary>
    /// Wait for network idle before completing recording.
    /// </summary>
    public bool WaitForNetworkIdle { get; set; } = true;

    /// <summary>
    /// Additional wait time in milliseconds after page load.
    /// Useful for JavaScript-heavy sites that load data dynamically.
    /// </summary>
    public int AdditionalWaitMs { get; set; } = 2000;

    /// <summary>
    /// URL filter pattern for HAR recording.
    /// Use "**/*" to capture all traffic or "**api**" for API calls only.
    /// </summary>
    public string HarUrlFilter { get; set; } = "**/*";

    /// <summary>
    /// Browser to use for recording (chromium, firefox, webkit).
    /// </summary>
    public string Browser { get; set; } = "chromium";

    /// <summary>
    /// Run browser in headless mode.
    /// </summary>
    public bool Headless { get; set; } = true;

    /// <summary>
    /// User agent string to use during recording.
    /// </summary>
    public string? UserAgent { get; set; }

    /// <summary>
    /// Locale for the browser (affects Accept-Language header).
    /// </summary>
    public string Locale { get; set; } = "fa-IR";

    /// <summary>
    /// Timezone for the browser.
    /// </summary>
    public string TimezoneId { get; set; } = "Asia/Tehran";

    /// <summary>
    /// Viewport width for recording.
    /// </summary>
    public int ViewportWidth { get; set; } = 1920;

    /// <summary>
    /// Viewport height for recording.
    /// </summary>
    public int ViewportHeight { get; set; } = 1080;

    /// <summary>
    /// Take a screenshot after recording for visual debugging.
    /// </summary>
    public bool CaptureScreenshot { get; set; } = true;

    /// <summary>
    /// Save the final HTML content after JavaScript execution.
    /// </summary>
    public bool SaveRenderedHtml { get; set; } = true;

    /// <summary>
    /// Patterns to exclude from HAR recording (e.g., analytics, tracking).
    /// </summary>
    public List<string> ExcludePatterns { get; set; } = new()
    {
        "*google-analytics*",
        "*googletagmanager*",
        "*facebook*",
        "*doubleclick*",
        "*hotjar*",
        "*clarity*"
    };
}
