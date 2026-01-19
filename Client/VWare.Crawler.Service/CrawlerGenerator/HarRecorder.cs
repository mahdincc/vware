using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;

namespace VWare.Crawler.Service.CrawlerGenerator;

/// <summary>
/// Records HTTP traffic from a website using Playwright and saves it as a HAR file.
/// </summary>
public sealed class HarRecorder : IAsyncDisposable
{
    private readonly CrawlerGeneratorOptions _options;
    private readonly ILogger<HarRecorder> _logger;
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public HarRecorder(
        IOptions<CrawlerGeneratorOptions> options,
        ILogger<HarRecorder> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>
    /// Records HTTP traffic from a product page and saves it as a HAR file.
    /// </summary>
    /// <param name="productUrl">The product page URL to record.</param>
    /// <param name="shopName">Name of the shop (used for output file naming).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Result containing paths to recorded files.</returns>
    public async Task<HarRecordingResult> RecordAsync(
        string productUrl,
        string shopName,
        CancellationToken cancellationToken = default)
    {
        var result = new HarRecordingResult
        {
            ShopName = shopName,
            ProductUrl = productUrl,
            StartedAt = DateTime.UtcNow
        };

        try
        {
            _logger.LogInformation("Starting HAR recording for {Shop} from {Url}", shopName, productUrl);

            // Ensure output directory exists
            var outputDir = Path.Combine(_options.HarOutputDirectory, shopName);
            Directory.CreateDirectory(outputDir);

            // Generate unique file names
            var timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
            var harPath = Path.Combine(outputDir, $"{shopName}_{timestamp}.har");
            var screenshotPath = Path.Combine(outputDir, $"{shopName}_{timestamp}.png");
            var htmlPath = Path.Combine(outputDir, $"{shopName}_{timestamp}.html");

            // Initialize Playwright
            await InitializeAsync();

            if (_browser == null)
            {
                throw new InvalidOperationException("Failed to initialize browser");
            }

            // Create browser context with HAR recording enabled
            var contextOptions = new BrowserNewContextOptions
            {
                RecordHarPath = harPath,
                RecordHarUrlFilter = _options.HarUrlFilter,
                Locale = _options.Locale,
                TimezoneId = _options.TimezoneId,
                ViewportSize = new ViewportSize
                {
                    Width = _options.ViewportWidth,
                    Height = _options.ViewportHeight
                },
                IgnoreHTTPSErrors = true
            };

            if (!string.IsNullOrEmpty(_options.UserAgent))
            {
                contextOptions.UserAgent = _options.UserAgent;
            }

            await using var context = await _browser.NewContextAsync(contextOptions);
            var page = await context.NewPageAsync();

            // Set up request/response logging
            var requestCount = 0;
            var responseCount = 0;

            page.Request += (_, request) =>
            {
                requestCount++;
                if (ShouldLogRequest(request.Url))
                {
                    _logger.LogDebug("Request: {Method} {Url}", request.Method, request.Url);
                }
            };

            page.Response += (_, response) =>
            {
                responseCount++;
                if (ShouldLogRequest(response.Url))
                {
                    _logger.LogDebug("Response: {Status} {Url}", response.Status, response.Url);
                }
            };

            // Navigate to the product page
            _logger.LogInformation("Navigating to {Url}", productUrl);

            var gotoOptions = new PageGotoOptions
            {
                Timeout = _options.PageLoadTimeoutSeconds * 1000,
                WaitUntil = _options.WaitForNetworkIdle
                    ? WaitUntilState.NetworkIdle
                    : WaitUntilState.Load
            };

            var response = await page.GotoAsync(productUrl, gotoOptions);

            if (response == null)
            {
                throw new InvalidOperationException($"Failed to navigate to {productUrl}");
            }

            result.HttpStatus = response.Status;
            _logger.LogInformation("Page loaded with status {Status}", response.Status);

            // Additional wait for dynamic content
            if (_options.AdditionalWaitMs > 0)
            {
                _logger.LogDebug("Waiting {Ms}ms for dynamic content", _options.AdditionalWaitMs);
                await page.WaitForTimeoutAsync(_options.AdditionalWaitMs);
            }

            // Try to scroll to load lazy content
            await ScrollPageAsync(page);

            // Capture screenshot
            if (_options.CaptureScreenshot)
            {
                _logger.LogDebug("Capturing screenshot");
                await page.ScreenshotAsync(new PageScreenshotOptions
                {
                    Path = screenshotPath,
                    FullPage = true
                });
                result.ScreenshotPath = screenshotPath;
            }

            // Save rendered HTML
            if (_options.SaveRenderedHtml)
            {
                _logger.LogDebug("Saving rendered HTML");
                var html = await page.ContentAsync();
                await File.WriteAllTextAsync(htmlPath, html, cancellationToken);
                result.HtmlPath = htmlPath;
                result.HtmlLength = html.Length;
            }

            // Extract page title for reference
            result.PageTitle = await page.TitleAsync();

            // Close context to ensure HAR is saved
            await context.CloseAsync();

            result.HarPath = harPath;
            result.RequestCount = requestCount;
            result.ResponseCount = responseCount;
            result.Success = true;
            result.CompletedAt = DateTime.UtcNow;

            _logger.LogInformation(
                "HAR recording completed: {Requests} requests, {Responses} responses, saved to {Path}",
                requestCount, responseCount, harPath);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to record HAR for {Shop} from {Url}", shopName, productUrl);
            result.Success = false;
            result.Error = ex.Message;
            result.CompletedAt = DateTime.UtcNow;
            return result;
        }
    }

    /// <summary>
    /// Records multiple product pages from the same shop.
    /// </summary>
    public async Task<List<HarRecordingResult>> RecordMultipleAsync(
        IEnumerable<string> productUrls,
        string shopName,
        CancellationToken cancellationToken = default)
    {
        var results = new List<HarRecordingResult>();

        foreach (var url in productUrls)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            var result = await RecordAsync(url, shopName, cancellationToken);
            results.Add(result);

            // Small delay between recordings
            await Task.Delay(1000, cancellationToken);
        }

        return results;
    }

    private async Task InitializeAsync()
    {
        if (_playwright != null)
            return;

        _logger.LogDebug("Initializing Playwright");
        _playwright = await Playwright.CreateAsync();

        var launchOptions = new BrowserTypeLaunchOptions
        {
            Headless = _options.Headless
        };

        _browser = _options.Browser.ToLowerInvariant() switch
        {
            "firefox" => await _playwright.Firefox.LaunchAsync(launchOptions),
            "webkit" => await _playwright.Webkit.LaunchAsync(launchOptions),
            _ => await _playwright.Chromium.LaunchAsync(launchOptions)
        };

        _logger.LogDebug("Browser initialized: {Browser}", _options.Browser);
    }

    private async Task ScrollPageAsync(IPage page)
    {
        try
        {
            // Scroll down to trigger lazy loading
            await page.EvaluateAsync(@"async () => {
                const delay = ms => new Promise(resolve => setTimeout(resolve, ms));
                const scrollHeight = document.body.scrollHeight;
                const viewportHeight = window.innerHeight;
                let currentPosition = 0;

                while (currentPosition < scrollHeight) {
                    currentPosition += viewportHeight / 2;
                    window.scrollTo(0, currentPosition);
                    await delay(200);
                }

                // Scroll back to top
                window.scrollTo(0, 0);
            }");
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Scroll failed (non-critical): {Message}", ex.Message);
        }
    }

    private bool ShouldLogRequest(string url)
    {
        // Skip logging for excluded patterns
        foreach (var pattern in _options.ExcludePatterns)
        {
            var regex = pattern.Replace("*", ".*");
            if (System.Text.RegularExpressions.Regex.IsMatch(url, regex, System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            {
                return false;
            }
        }
        return true;
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser != null)
        {
            await _browser.CloseAsync();
            _browser = null;
        }

        _playwright?.Dispose();
        _playwright = null;
    }
}

/// <summary>
/// Result of a HAR recording operation.
/// </summary>
public sealed class HarRecordingResult
{
    public string ShopName { get; set; } = string.Empty;
    public string ProductUrl { get; set; } = string.Empty;
    public string? PageTitle { get; set; }
    public bool Success { get; set; }
    public string? Error { get; set; }
    public string? HarPath { get; set; }
    public string? ScreenshotPath { get; set; }
    public string? HtmlPath { get; set; }
    public int HttpStatus { get; set; }
    public int RequestCount { get; set; }
    public int ResponseCount { get; set; }
    public int HtmlLength { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime CompletedAt { get; set; }
    public TimeSpan Duration => CompletedAt - StartedAt;
}
