# Phase 3: Canary Crawl with Telegram Alerts

## Why This Matters
Fixture tests catch parser regressions against saved HTML. Run guards catch anomalies in production data. But neither tells you **in real-time** when a shop changes its layout, starts blocking your IP, or your infrastructure breaks. A canary crawl is a lightweight scheduled probe that tests a few known URLs per shop and alerts you via Telegram when something breaks.

## Concept
Every N hours, pick 1-2 known "canary" URLs per active shop, crawl them live, and verify:
1. HTTP response is 200
2. At least 1 product parsed
3. Price > 0 and title non-empty
4. Response time within bounds

If any check fails → send Telegram message with details.

---

## Step 1: Canary Configuration

```
File: Client/VWare.Crawler.Service/Canary/CanaryCrawlOptions.cs
Namespace: VWare.Crawler.Service.Canary
```

```csharp
public sealed class CanaryCrawlOptions
{
    public const string SectionName = "CanaryCrawl";

    public bool Enabled { get; set; } = false;
    public int IntervalHours { get; set; } = 6;
    public int TimeoutSeconds { get; set; } = 120;
    public int MaxSeedsPerShop { get; set; } = 2;

    /// <summary>
    /// Telegram chat ID to send alerts to. Leave empty to disable Telegram alerts.
    /// </summary>
    public string TelegramChatId { get; set; } = "";

    /// <summary>
    /// Override bot token. If empty, uses the shared bot token from TelegramBot settings.
    /// </summary>
    public string TelegramBotToken { get; set; } = "";

    /// <summary>
    /// Known canary URLs per shop. Fallback: use first seed from RobotSheet.
    /// Format: "Shop:URL"
    /// </summary>
    public List<string> CanarySeeds { get; set; } = new();

    /// <summary>
    /// Shops to include in canary. Empty = all active shops.
    /// </summary>
    public List<string> IncludeShops { get; set; } = new();

    /// <summary>
    /// Shops to exclude from canary.
    /// </summary>
    public List<string> ExcludeShops { get; set; } = new();
}
```

### appsettings.json
```json
{
  "CanaryCrawl": {
    "Enabled": true,
    "IntervalHours": 6,
    "TimeoutSeconds": 120,
    "MaxSeedsPerShop": 2,
    "TelegramChatId": "-1001234567890",
    "TelegramBotToken": "",
    "CanarySeeds": [
      "SnappShop:https://snappshop.ir/product/12345",
      "Digikala:https://www.digikala.com/product/dkp-12345",
      "Mobile140:https://mobile140.com/fa/phone/samsung-galaxy-s24"
    ],
    "ExcludeShops": ["GSMArena"]
  }
}
```

---

## Step 2: Canary Alert Sink Interface

```
File: Client/VWare.Crawler.Service/Canary/ICanaryAlertSink.cs
Namespace: VWare.Crawler.Service.Canary
```

```csharp
public interface ICanaryAlertSink
{
    Task SendAlertAsync(CanaryAlertMessage alert, CancellationToken cancellationToken);
    Task SendSummaryAsync(CanarySummary summary, CancellationToken cancellationToken);
}

public sealed class CanaryAlertMessage
{
    public required Shop Shop { get; init; }
    public required string Url { get; init; }
    public required string FailureReason { get; init; }
    public int? HttpStatus { get; init; }
    public int ProductCount { get; init; }
    public long DurationMs { get; init; }
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
    public string? ErrorMessage { get; init; }
}

public sealed class CanarySummary
{
    public int TotalShops { get; init; }
    public int PassedShops { get; init; }
    public int FailedShops { get; init; }
    public IReadOnlyList<CanaryAlertMessage> Failures { get; init; } = [];
    public long TotalDurationMs { get; init; }
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.UtcNow;
}
```

---

## Step 3: Telegram Alert Sink

```
File: Client/VWare.Crawler.Service/Infrastructure/TelegramAlertSink.cs
Namespace: VWare.Crawler.Service.Infrastructure
```

```csharp
public sealed class TelegramAlertSink : ICanaryAlertSink
{
    private readonly HttpClient _httpClient;
    private readonly CanaryCrawlOptions _options;
    private readonly ILogger<TelegramAlertSink> _logger;

    public TelegramAlertSink(
        HttpClient httpClient,
        IOptions<CanaryCrawlOptions> options,
        ILogger<TelegramAlertSink> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendAlertAsync(CanaryAlertMessage alert, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(_options.TelegramChatId)) return;

        var text = FormatAlert(alert);
        await SendTelegramMessageAsync(text, cancellationToken);
    }

    public async Task SendSummaryAsync(CanarySummary summary, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(_options.TelegramChatId)) return;

        // Only send summary if there were failures (don't spam on success)
        if (summary.FailedShops == 0) return;

        var text = FormatSummary(summary);
        await SendTelegramMessageAsync(text, cancellationToken);
    }

    private static string FormatAlert(CanaryAlertMessage alert) =>
        $"""
        🔴 Canary Alert: {alert.Shop}

        URL: {alert.Url}
        Reason: {alert.FailureReason}
        HTTP: {alert.HttpStatus?.ToString() ?? "N/A"}
        Products: {alert.ProductCount}
        Duration: {alert.DurationMs}ms
        Time: {alert.Timestamp:yyyy-MM-dd HH:mm:ss UTC}
        {(alert.ErrorMessage != null ? $"\nError: {alert.ErrorMessage}" : "")}
        """;

    private static string FormatSummary(CanarySummary summary) =>
        $"""
        📊 Canary Summary

        Passed: {summary.PassedShops}/{summary.TotalShops}
        Failed: {summary.FailedShops}/{summary.TotalShops}
        Duration: {summary.TotalDurationMs}ms
        Time: {summary.Timestamp:yyyy-MM-dd HH:mm:ss UTC}

        Failed shops:
        {string.Join("\n", summary.Failures.Select(f => $"  - {f.Shop}: {f.FailureReason}"))}
        """;

    private async Task SendTelegramMessageAsync(string text, CancellationToken cancellationToken)
    {
        try
        {
            var token = _options.TelegramBotToken;
            var chatId = _options.TelegramChatId;
            var url = $"https://api.telegram.org/bot{token}/sendMessage";

            var payload = new { chat_id = chatId, text, parse_mode = "HTML" };
            await _httpClient.PostAsJsonAsync(url, payload, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send Telegram alert");
        }
    }
}
```

### Why direct HTTP instead of IBotService?
The crawler service should not depend on the TelegramBot service project. A simple HTTP POST to the Telegram Bot API is sufficient and avoids coupling. The `IBotService` in `VWare.TelegramBot.Sevice` is designed for a full bot with command handling — overkill for sending alerts.

---

## Step 4: Canary Crawl Service

```
File: Client/VWare.Crawler.Service/Canary/CanaryCrawlService.cs
Namespace: VWare.Crawler.Service.Canary
```

```csharp
public sealed class CanaryCrawlService : BackgroundService
{
    private readonly IServiceProvider _services;
    private readonly CanaryCrawlOptions _options;
    private readonly ICanaryAlertSink _alertSink;
    private readonly ILogger<CanaryCrawlService> _logger;

    public CanaryCrawlService(
        IServiceProvider services,
        IOptions<CanaryCrawlOptions> options,
        ICanaryAlertSink alertSink,
        ILogger<CanaryCrawlService> logger)
    {
        _services = services;
        _options = options.Value;
        _alertSink = alertSink;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("Canary crawl disabled");
            return;
        }

        // Initial delay to let the main service start
        await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunCanaryAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Canary crawl failed unexpectedly");
            }

            await Task.Delay(TimeSpan.FromHours(_options.IntervalHours), stoppingToken);
        }
    }

    private async Task RunCanaryAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting canary crawl");
        var sw = System.Diagnostics.Stopwatch.StartNew();

        var seeds = ResolveCanarySeeds();
        var failures = new List<CanaryAlertMessage>();
        var passedShops = 0;

        foreach (var (shop, urls) in seeds)
        {
            var shopPassed = true;

            foreach (var url in urls)
            {
                var result = await CrawlSingleUrlAsync(shop, url, cancellationToken);

                if (result != null)
                {
                    failures.Add(result);
                    shopPassed = false;
                    await _alertSink.SendAlertAsync(result, cancellationToken);
                }
            }

            if (shopPassed) passedShops++;
        }

        sw.Stop();

        var summary = new CanarySummary
        {
            TotalShops = seeds.Count,
            PassedShops = passedShops,
            FailedShops = seeds.Count - passedShops,
            Failures = failures,
            TotalDurationMs = sw.ElapsedMilliseconds
        };

        await _alertSink.SendSummaryAsync(summary, cancellationToken);

        _logger.LogInformation(
            "Canary crawl completed: {Passed}/{Total} shops passed in {Duration}ms",
            summary.PassedShops, summary.TotalShops, summary.TotalDurationMs);
    }

    private async Task<CanaryAlertMessage?> CrawlSingleUrlAsync(
        Shop shop, string url, CancellationToken cancellationToken)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            using var scope = _services.CreateAsyncScope();
            var pipeline = scope.ServiceProvider.GetRequiredService<CrawlPipeline>();

            var request = new CrawlRunRequest
            {
                Source = CrawlSource.Seeds,
                ShopFilter = shop,
                Seeds = new[] { url },
                Max = 1,
                UseDb = false,      // Don't pollute production DB
                IsSmokeRun = true   // Mark as canary/smoke run
            };

            // Use a test sink to capture results
            // This requires pipeline to accept a custom sink or use the registered one
            // Alternative: use ShopCrawler directly
            await pipeline.RunAsync(request, cancellationToken);
            sw.Stop();

            // TODO: Capture results via a lightweight sink
            // For now, rely on the pipeline logging + guard infrastructure
            return null; // No failure
        }
        catch (TaskCanceledException)
        {
            sw.Stop();
            return new CanaryAlertMessage
            {
                Shop = shop,
                Url = url,
                FailureReason = "Timeout",
                DurationMs = sw.ElapsedMilliseconds,
                ErrorMessage = $"Exceeded {_options.TimeoutSeconds}s timeout"
            };
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new CanaryAlertMessage
            {
                Shop = shop,
                Url = url,
                FailureReason = ex switch
                {
                    HttpRequestException => "Network",
                    _ => "Unknown"
                },
                DurationMs = sw.ElapsedMilliseconds,
                ErrorMessage = ex.Message
            };
        }
    }

    /// <summary>
    /// Resolves canary URLs from config, grouped by shop.
    /// </summary>
    private Dictionary<Shop, List<string>> ResolveCanarySeeds()
    {
        var seeds = new Dictionary<Shop, List<string>>();

        foreach (var entry in _options.CanarySeeds)
        {
            var parts = entry.Split(':', 2);
            if (parts.Length != 2) continue;
            if (!Enum.TryParse<Shop>(parts[0], ignoreCase: true, out var shop)) continue;

            if (!seeds.ContainsKey(shop))
                seeds[shop] = new List<string>();

            if (seeds[shop].Count < _options.MaxSeedsPerShop)
                seeds[shop].Add(parts[1]);
        }

        // Apply include/exclude filters
        if (_options.IncludeShops.Count > 0)
        {
            var include = _options.IncludeShops.Select(s => Enum.Parse<Shop>(s, true)).ToHashSet();
            foreach (var key in seeds.Keys.Except(include).ToList())
                seeds.Remove(key);
        }

        foreach (var exclude in _options.ExcludeShops)
        {
            if (Enum.TryParse<Shop>(exclude, true, out var shop))
                seeds.Remove(shop);
        }

        return seeds;
    }
}
```

---

## Step 5: Enhanced Canary with Result Capture

The canary crawl needs to capture actual parse results to validate product counts and prices. Two approaches:

### Option A: Inject a CanaryResultSink
Create a `CanaryResultSink` similar to `TestResultSink` from Phase 1, register it for canary runs, and check results after the pipeline completes.

### Option B: Use ShopCrawler directly (simpler)
Bypass `CrawlPipeline` and call `ShopCrawler.CrawlAsync` directly with a test sink. This gives you direct access to `CrawlParseResult` for each attempt.

**Recommended: Option B** — it's simpler and avoids modifying the existing pipeline for canary purposes.

```csharp
// In CanaryCrawlService.CrawlSingleUrlAsync:

private async Task<CanaryAlertMessage?> CrawlSingleUrlAsync(
    Shop shop, string url, CancellationToken cancellationToken)
{
    var sw = System.Diagnostics.Stopwatch.StartNew();

    using var scope = _services.CreateAsyncScope();
    var shopCrawler = scope.ServiceProvider.GetRequiredService<IShopCrawler>();
    var profileResolver = scope.ServiceProvider.GetRequiredService<ShopRuntimeProfileResolver>();

    var profile = profileResolver.Resolve(shop);
    if (profile == null || !profile.IsActive)
        return null; // Shop not active, skip

    var attempt = new CrawlAttempt
    {
        Target = new CrawlTarget { Shop = shop, Url = url },
        ShopProfile = profile,
        UrlHash = CrawlAttempt.ComputeUrlHash(url),
        AttemptIndex = 0
    };

    var plan = new CrawlPlan
    {
        Request = new CrawlRunRequest { Source = CrawlSource.Seeds, IsSmokeRun = true },
        Attempts = new[] { attempt },
        ResultSink = NullResultSink.Instance
    };

    var results = new ConcurrentDictionary<(Shop, string), CrawlParseResult>();
    var summary = await shopCrawler.CrawlAsync(
        shop, new[] { attempt }, plan, results,
        NullResultSink.Instance, cancellationToken);

    sw.Stop();

    // Validate the result
    var parseResult = results.Values.FirstOrDefault();

    if (parseResult == null)
        return MakeAlert(shop, url, "NoResult", sw.ElapsedMilliseconds, "Pipeline returned no result");

    if (!parseResult.IsSuccess)
        return MakeAlert(shop, url, "ParseFailed", sw.ElapsedMilliseconds,
            parseResult.FetchResult.ErrorMessage);

    if (parseResult.Products.Count == 0)
        return MakeAlert(shop, url, "ZeroProducts", sw.ElapsedMilliseconds,
            "Successful fetch but 0 products parsed");

    // All checks passed
    return null;
}
```

---

## Step 6: Register in DI

In `Program.cs`:

```csharp
// Canary Crawl
services.Configure<CanaryCrawlOptions>(config.GetSection(CanaryCrawlOptions.SectionName));
services.AddHttpClient<TelegramAlertSink>();
services.AddSingleton<ICanaryAlertSink, TelegramAlertSink>();

var canaryOptions = config.GetSection(CanaryCrawlOptions.SectionName).Get<CanaryCrawlOptions>();
if (canaryOptions?.Enabled == true)
{
    services.AddHostedService<CanaryCrawlService>();
}
```

---

## Step 7: CLI Mode for Manual Canary Run

Add a `--canary` mode to `CrawlCliOptions` so you can trigger a canary run manually:

```bash
dotnet run --project Client/VWare.Crawler.Service -- --mode canary
```

This runs the canary once (not on a schedule) and exits. Useful for testing the canary setup and for CI.

---

## Verification Checklist

- [ ] `CanaryCrawlOptions` created with seeds, interval, Telegram config
- [ ] `ICanaryAlertSink` interface defined
- [ ] `TelegramAlertSink` sends formatted alerts via Telegram Bot API
- [ ] `CanaryCrawlService` runs as BackgroundService on schedule
- [ ] Canary crawls real URLs with timeout protection
- [ ] Validates: HTTP success, product count > 0, no parse errors
- [ ] Sends per-shop alerts on failure
- [ ] Sends summary only when failures exist (no spam)
- [ ] `--mode canary` CLI option for manual runs
- [ ] Registered in DI, gated by `Enabled` flag
- [ ] Tested with at least 3 shop canary seeds

## Files to Create
| File | Type |
|------|------|
| `Canary/CanaryCrawlOptions.cs` | New |
| `Canary/ICanaryAlertSink.cs` | New |
| `Canary/CanaryCrawlService.cs` | New |
| `Infrastructure/TelegramAlertSink.cs` | New |

## Files to Modify
| File | Change |
|------|--------|
| `Program.cs` | Register canary services in DI |
| `Configuration/CrawlCliOptions.cs` | Add `--mode canary` |
| `appsettings.json` | Add `CanaryCrawl` section |
