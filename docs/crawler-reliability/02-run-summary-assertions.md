# Phase 2: Production Run-Summary Assertions (Run Guards)

## Why This Matters
The crawler can complete a run with zero exceptions but produce garbage data. A shop starts returning CAPTCHAs, a parser extracts 0 products from changed HTML, prices come back as 0 due to a JSON path change. These are all "successful" runs from the framework's perspective. Run guards catch them.

## Concept
After every crawl run completes, before marking it as "successful", run a series of assertions (guards) against the `CrawlRunSummary` and collected results. If any guard fails, escalate the severity from info to error-level logging — and optionally block the results from being persisted.

## Integration Point
The guards hook into `CrawlResultSink.EndRunAsync()` — this method already receives:
- `CrawlPlan plan`
- `IReadOnlyDictionary<(Shop, string), CrawlParseResult> crawlResults`
- `IReadOnlyDictionary<Shop, CrawlRunSummary> summaries`

This is the natural place to validate before final persistence.

---

## Step 1: Define the Guard Interface

```
File: Client/VWare.Crawler.Service/Core/Guards/IRunGuard.cs
Namespace: VWare.Crawler.Service.Core.Guards
```

```csharp
public interface IRunGuard
{
    string Name { get; }

    RunGuardResult Evaluate(
        CrawlPlan plan,
        IReadOnlyDictionary<(Shop Shop, string Link), CrawlParseResult> crawlResults,
        IReadOnlyDictionary<Shop, CrawlRunSummary> summaries);
}

public sealed class RunGuardResult
{
    public required string GuardName { get; init; }
    public required RunGuardSeverity Severity { get; init; }
    public required string Message { get; init; }
    public IReadOnlyList<string>? Details { get; init; }

    public bool IsOk => Severity == RunGuardSeverity.Ok;

    public static RunGuardResult Ok(string guardName) =>
        new() { GuardName = guardName, Severity = RunGuardSeverity.Ok, Message = "Passed" };

    public static RunGuardResult Warn(string guardName, string message, IReadOnlyList<string>? details = null) =>
        new() { GuardName = guardName, Severity = RunGuardSeverity.Warning, Message = message, Details = details };

    public static RunGuardResult Fail(string guardName, string message, IReadOnlyList<string>? details = null) =>
        new() { GuardName = guardName, Severity = RunGuardSeverity.Error, Message = message, Details = details };
}

public enum RunGuardSeverity { Ok, Warning, Error }
```

---

## Step 2: Implement Guards

### Guard 1: SuccessRateGuard

```
File: Client/VWare.Crawler.Service/Core/Guards/SuccessRateGuard.cs
```

**Logic:**
- Compute `totalSuccess / totalAttempts` across all shops
- If < `MinSuccessRate` (default 0.8) → Error
- If < `WarnSuccessRate` (default 0.9) → Warning
- Exclude skipped attempts from the denominator

```csharp
public sealed class SuccessRateGuard : IRunGuard
{
    public string Name => "SuccessRate";
    private readonly RunGuardOptions _options;

    public SuccessRateGuard(IOptions<RunGuardOptions> options) => _options = options.Value;

    public RunGuardResult Evaluate(
        CrawlPlan plan,
        IReadOnlyDictionary<(Shop, string), CrawlParseResult> crawlResults,
        IReadOnlyDictionary<Shop, CrawlRunSummary> summaries)
    {
        var totalAttempts = summaries.Values.Sum(s => s.TotalAttempts);
        var totalOk = summaries.Values.Sum(s => s.OkCount);

        if (totalAttempts == 0)
            return RunGuardResult.Warn(Name, "No attempts executed");

        var rate = (double)totalOk / totalAttempts;

        if (rate < _options.MinSuccessRate)
            return RunGuardResult.Fail(Name,
                $"Success rate {rate:P1} is below minimum {_options.MinSuccessRate:P1}",
                PerShopBreakdown(summaries));

        return RunGuardResult.Ok(Name);
    }

    private static List<string> PerShopBreakdown(IReadOnlyDictionary<Shop, CrawlRunSummary> summaries)
        => summaries.Select(kvp =>
            $"{kvp.Key}: {kvp.Value.OkCount}/{kvp.Value.TotalAttempts}").ToList();
}
```

### Guard 2: ZeroProductGuard

```
File: Client/VWare.Crawler.Service/Core/Guards/ZeroProductGuard.cs
```

**Logic:**
- For each shop, check if any successful attempt produced 0 products
- This is suspicious — a successful HTTP response with no parsed products means the parser likely broke
- Flag each such shop

```csharp
public sealed class ZeroProductGuard : IRunGuard
{
    public string Name => "ZeroProduct";

    public RunGuardResult Evaluate(...)
    {
        var zeroProductShops = crawlResults
            .Where(kvp => kvp.Value.IsSuccess && kvp.Value.Products.Count == 0)
            .Select(kvp => kvp.Key.Shop.ToString())
            .Distinct()
            .ToList();

        if (zeroProductShops.Count > 0)
            return RunGuardResult.Fail(Name,
                $"{zeroProductShops.Count} shop(s) returned 0 products despite successful fetch",
                zeroProductShops);

        return RunGuardResult.Ok(Name);
    }
}
```

### Guard 3: PriceSanityGuard

```
File: Client/VWare.Crawler.Service/Core/Guards/PriceSanityGuard.cs
```

**Logic:**
- Scan all parsed `ProductShopViewModel` across results
- Flag products where `Price <= 0`, `Price < PriceFloor`, or `Price > PriceCeiling`
- These thresholds are currency-aware (IRR ranges differ from USD)

```csharp
public sealed class PriceSanityGuard : IRunGuard
{
    public string Name => "PriceSanity";
    private readonly RunGuardOptions _options;

    public PriceSanityGuard(IOptions<RunGuardOptions> options) => _options = options.Value;

    public RunGuardResult Evaluate(...)
    {
        var anomalies = new List<string>();

        foreach (var (key, parseResult) in crawlResults)
        {
            if (!parseResult.IsSuccess) continue;

            foreach (var product in parseResult.Products)
            {
                var price = product.Price; // or relevant price property
                if (price is null or <= 0)
                {
                    anomalies.Add($"{key.Shop}:{Truncate(key.Link)}: price is {price}");
                    continue;
                }
                if (price < _options.PriceFloorIRR)
                    anomalies.Add($"{key.Shop}:{Truncate(key.Link)}: price {price} below floor {_options.PriceFloorIRR}");
                if (price > _options.PriceCeilingIRR)
                    anomalies.Add($"{key.Shop}:{Truncate(key.Link)}: price {price} above ceiling {_options.PriceCeilingIRR}");
            }
        }

        if (anomalies.Count > 0)
            return RunGuardResult.Warn(Name,
                $"{anomalies.Count} price anomaly(ies) detected",
                anomalies.Take(20).ToList()); // cap detail output

        return RunGuardResult.Ok(Name);
    }
}
```

### Guard 4: DurationAnomalyGuard

```
File: Client/VWare.Crawler.Service/Core/Guards/DurationAnomalyGuard.cs
```

**Logic:**
- Compare this run's total duration against the configured multiplier
- If run took 3x the expected base duration → Warning
- Requires tracking historical average (or use a config baseline)

```csharp
public sealed class DurationAnomalyGuard : IRunGuard
{
    public string Name => "DurationAnomaly";
    private readonly RunGuardOptions _options;

    public DurationAnomalyGuard(IOptions<RunGuardOptions> options) => _options = options.Value;

    public RunGuardResult Evaluate(...)
    {
        // Use attempt-level DurationMs from CrawlAttempt
        var totalDurationMs = plan.Attempts
            .Where(a => a.DurationMs.HasValue)
            .Sum(a => a.DurationMs!.Value);

        var expectedMs = plan.Attempts.Count * _options.ExpectedAvgAttemptMs;
        var multiplier = expectedMs > 0 ? (double)totalDurationMs / expectedMs : 1.0;

        if (multiplier > _options.MaxDurationMultiplier)
            return RunGuardResult.Warn(Name,
                $"Run duration {totalDurationMs}ms is {multiplier:F1}x expected ({expectedMs}ms)");

        return RunGuardResult.Ok(Name);
    }
}
```

---

## Step 3: Create the Guard Pipeline

```
File: Client/VWare.Crawler.Service/Core/Guards/RunGuardPipeline.cs
Namespace: VWare.Crawler.Service.Core.Guards
```

```csharp
public sealed class RunGuardPipeline
{
    private readonly IReadOnlyList<IRunGuard> _guards;
    private readonly ILogger<RunGuardPipeline> _logger;
    private readonly RunGuardOptions _options;

    public RunGuardPipeline(
        IEnumerable<IRunGuard> guards,
        IOptions<RunGuardOptions> options,
        ILogger<RunGuardPipeline> logger)
    {
        _guards = guards.ToList();
        _options = options.Value;
        _logger = logger;
    }

    public IReadOnlyList<RunGuardResult> Evaluate(
        CrawlPlan plan,
        IReadOnlyDictionary<(Shop, string), CrawlParseResult> crawlResults,
        IReadOnlyDictionary<Shop, CrawlRunSummary> summaries)
    {
        if (!_options.Enabled) return Array.Empty<RunGuardResult>();

        var results = new List<RunGuardResult>();

        foreach (var guard in _guards)
        {
            try
            {
                var result = guard.Evaluate(plan, crawlResults, summaries);
                results.Add(result);

                switch (result.Severity)
                {
                    case RunGuardSeverity.Warning:
                        _logger.LogWarning("RunGuard [{Guard}] WARNING: {Message}",
                            result.GuardName, result.Message);
                        break;
                    case RunGuardSeverity.Error:
                        _logger.LogError("RunGuard [{Guard}] FAILED: {Message}",
                            result.GuardName, result.Message);
                        break;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "RunGuard [{Guard}] threw exception", guard.Name);
                results.Add(RunGuardResult.Warn(guard.Name, $"Guard threw: {ex.Message}"));
            }
        }

        return results;
    }

    public bool HasErrors(IReadOnlyList<RunGuardResult> results) =>
        results.Any(r => r.Severity == RunGuardSeverity.Error);
}
```

---

## Step 4: Configuration

```
File: Client/VWare.Crawler.Service/Configuration/RunGuardOptions.cs
Namespace: VWare.Crawler.Service.Configuration
```

```csharp
public sealed class RunGuardOptions
{
    public const string SectionName = "RunGuards";

    public bool Enabled { get; set; } = true;

    // SuccessRateGuard
    public double MinSuccessRate { get; set; } = 0.8;

    // PriceSanityGuard (IRR = Iranian Rial)
    public decimal PriceFloorIRR { get; set; } = 1_000;
    public decimal PriceCeilingIRR { get; set; } = 500_000_000;

    // DurationAnomalyGuard
    public double MaxDurationMultiplier { get; set; } = 3.0;
    public long ExpectedAvgAttemptMs { get; set; } = 5_000;
}
```

---

## Step 5: Wire Into CrawlResultSink.EndRunAsync

### Modification Target
`Client/VWare.Crawler.Service/Sinks/CrawlResultSink.cs` — `EndRunAsync` method

### Change
Inject `RunGuardPipeline` into `CrawlResultSink` constructor. At the beginning of `EndRunAsync`, before persisting:

```csharp
public async Task EndRunAsync(
    CrawlPlan plan,
    IReadOnlyDictionary<(Shop Shop, string Link), CrawlParseResult> crawlResults,
    IReadOnlyDictionary<Shop, CrawlRunSummary> summaries,
    CancellationToken cancellationToken)
{
    // NEW: Run guards before persistence
    var guardResults = _guardPipeline.Evaluate(plan, crawlResults, summaries);

    if (_guardPipeline.HasErrors(guardResults) && plan.Request.IsSmokeRun)
    {
        _logger.LogError("Smoke run guards failed — skipping persistence");
        return;
    }

    // ... existing persistence logic ...
}
```

For production (non-smoke) runs, guards log errors but don't block persistence. This gives you visibility without breaking the existing flow. You can tighten this later once you trust the guards.

---

## Step 6: Register in DI

In `Program.cs`, add:

```csharp
// Run Guards
services.Configure<RunGuardOptions>(config.GetSection(RunGuardOptions.SectionName));
services.AddSingleton<IRunGuard, SuccessRateGuard>();
services.AddSingleton<IRunGuard, ZeroProductGuard>();
services.AddSingleton<IRunGuard, PriceSanityGuard>();
services.AddSingleton<IRunGuard, DurationAnomalyGuard>();
services.AddSingleton<RunGuardPipeline>();
```

---

## Step 7: Unit Tests for Guards

```
File: Client/VWare.Crawler.Service.Tests/Guards/SuccessRateGuardTests.cs
(and similar for each guard)
```

```csharp
public sealed class SuccessRateGuardTests
{
    [Fact]
    public void AllSuccessful_ReturnsOk()
    {
        var summaries = MakeSummaries(totalAttempts: 10, okCount: 10);
        var result = CreateGuard(minRate: 0.8).Evaluate(EmptyPlan(), EmptyResults(), summaries);
        result.IsOk.Should().BeTrue();
    }

    [Fact]
    public void BelowThreshold_ReturnsError()
    {
        var summaries = MakeSummaries(totalAttempts: 10, okCount: 5);
        var result = CreateGuard(minRate: 0.8).Evaluate(EmptyPlan(), EmptyResults(), summaries);
        result.Severity.Should().Be(RunGuardSeverity.Error);
    }

    [Fact]
    public void ZeroAttempts_ReturnsWarning()
    {
        var summaries = MakeSummaries(totalAttempts: 0, okCount: 0);
        var result = CreateGuard(minRate: 0.8).Evaluate(EmptyPlan(), EmptyResults(), summaries);
        result.Severity.Should().Be(RunGuardSeverity.Warning);
    }

    // Helpers to create mock summaries, plans, results...
}
```

---

## Verification Checklist

- [ ] `IRunGuard` interface defined
- [ ] `SuccessRateGuard`, `ZeroProductGuard`, `PriceSanityGuard`, `DurationAnomalyGuard` implemented
- [ ] `RunGuardPipeline` orchestrates all guards
- [ ] `RunGuardOptions` config class created
- [ ] `CrawlResultSink.EndRunAsync` calls `RunGuardPipeline.Evaluate()`
- [ ] Guards registered in DI (`Program.cs`)
- [ ] `appsettings.json` has `RunGuards` section with defaults
- [ ] Unit tests for each guard (Ok, Warning, Error cases)
- [ ] Guard failures appear in Serilog logs at Error level

## Files to Create
| File | Type |
|------|------|
| `Core/Guards/IRunGuard.cs` | New |
| `Core/Guards/SuccessRateGuard.cs` | New |
| `Core/Guards/ZeroProductGuard.cs` | New |
| `Core/Guards/PriceSanityGuard.cs` | New |
| `Core/Guards/DurationAnomalyGuard.cs` | New |
| `Core/Guards/RunGuardPipeline.cs` | New |
| `Configuration/RunGuardOptions.cs` | New |
| Tests: `Guards/SuccessRateGuardTests.cs` | New |
| Tests: `Guards/ZeroProductGuardTests.cs` | New |
| Tests: `Guards/PriceSanityGuardTests.cs` | New |
| Tests: `Guards/DurationAnomalyGuardTests.cs` | New |

## Files to Modify
| File | Change |
|------|--------|
| `Sinks/CrawlResultSink.cs` | Inject `RunGuardPipeline`, call in `EndRunAsync` |
| `Program.cs` | Register guards and options in DI |
| `appsettings.json` | Add `RunGuards` section |
