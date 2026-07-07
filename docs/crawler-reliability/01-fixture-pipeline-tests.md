# Phase 1: Fixture-Based Pipeline Integration Tests

## Why This Is Priority #1
Parser regressions are the #1 source of silent data corruption. A shop changes their HTML, your parser still runs without errors, but extracts 0 products or wrong prices. Fixture tests catch this instantly because they run against known-good HTML snapshots with expected outputs.

## Prerequisite Understanding

### What Already Exists
- **Fixture files**: `Test/VWare.Crawler.Lab/Fixtures/` — 20+ shop directories with `.html` files
- **FixtureCatalog**: Loads fixture files by shop, supports `.fixture.json` / `.meta.json` metadata
- **FixtureInputSource**: Builds `CrawlPlan` from fixtures
- **FixtureMethodExecutor**: Executes crawl attempts against local fixture files
- **Test project**: `Client/VWare.Crawler.Service.Tests/` with xUnit + FluentAssertions + Moq

### Data Flow to Test
```
FixtureInputSource.BuildPlanAsync()
  → CrawlPlan with CrawlAttempts (fixture paths)
    → ShopCrawler.CrawlAsync()
      → FixtureMethodExecutor.ExecuteAsync()
        → ShopCreator.ParsePage() (shop-specific parsing)
          → CrawlParseResult { Products, Warnings, IsSuccess }
            → IResultSink.OnAttemptCompletedAsync()
```

---

## Step 1: Create Fixture Metadata with Expected Outputs

For each fixture HTML file, create a `.expected.json` sidecar file that defines what the parser should extract.

### File Location
Next to each fixture HTML file in `Test/VWare.Crawler.Lab/Fixtures/{ShopDir}/`

### Schema: `{fixture-name}.expected.json`
```json
{
  "minProductCount": 1,
  "maxProductCount": 10,
  "expectedProducts": [
    {
      "titleContains": "Galaxy S24",
      "priceMin": 20000000,
      "priceMax": 80000000,
      "currency": "IRR",
      "brandContains": "Samsung",
      "hasVariants": true,
      "minVariantCount": 2
    }
  ],
  "expectSuccess": true,
  "expectNoWarnings": false
}
```

### Implementation
Create a model class to deserialize these expectations:

```
File: Client/VWare.Crawler.Service.Tests/Pipeline/FixtureExpectation.cs
Namespace: VWare.Crawler.Service.Tests.Pipeline
```

```csharp
public sealed class FixtureExpectation
{
    public int MinProductCount { get; set; } = 1;
    public int? MaxProductCount { get; set; }
    public bool ExpectSuccess { get; set; } = true;
    public bool ExpectNoWarnings { get; set; } = false;
    public List<ProductExpectation>? ExpectedProducts { get; set; }
}

public sealed class ProductExpectation
{
    public string? TitleContains { get; set; }
    public decimal? PriceMin { get; set; }
    public decimal? PriceMax { get; set; }
    public string? Currency { get; set; }
    public string? BrandContains { get; set; }
    public bool? HasVariants { get; set; }
    public int? MinVariantCount { get; set; }
}
```

### Priority Shops for Fixture Expectations
Start with shops that have existing parsers and fixture files:
1. **SnappShop** — `Snappshop/` directory, `SnappShopFixtureParser`
2. **Mobile140** — `mobile140/` directory, `Mobile140FixtureParser`
3. **Kalamik** — `Kalamik Pages/` directory, `KalamikFixtureParser`
4. **GooshiOnline** — `Gooshi-Online/` directory, `GooshiOnlineFixtureParser`
5. Then expand to all 20+ shops

---

## Step 2: Create TestResultSink

A lightweight `IResultSink` implementation that captures results in memory for assertion.

```
File: Client/VWare.Crawler.Service.Tests/Pipeline/TestResultSink.cs
Namespace: VWare.Crawler.Service.Tests.Pipeline
```

```csharp
public sealed class TestResultSink : IResultSink
{
    private readonly List<(CrawlAttempt Attempt, CrawlParseResult Result)> _results = new();

    public IReadOnlyList<(CrawlAttempt Attempt, CrawlParseResult Result)> Results => _results;

    public int SuccessCount => _results.Count(r => r.Result.IsSuccess);
    public int FailureCount => _results.Count(r => !r.Result.IsSuccess);
    public IReadOnlyList<ProductShopViewModel> AllProducts =>
        _results.SelectMany(r => r.Result.Products).ToList();

    public Task BeginRunAsync(CrawlPlan plan, CancellationToken cancellationToken)
        => Task.CompletedTask;

    public Task OnAttemptCompletedAsync(
        CrawlPlan plan,
        CrawlAttempt attempt,
        CrawlParseResult parseResult,
        CancellationToken cancellationToken)
    {
        _results.Add((attempt, parseResult));
        return Task.CompletedTask;
    }

    public Task EndRunAsync(
        CrawlPlan plan,
        IReadOnlyDictionary<(Shop Shop, string Link), CrawlParseResult> crawlResults,
        IReadOnlyDictionary<Shop, CrawlRunSummary> summaries,
        CancellationToken cancellationToken)
        => Task.CompletedTask;
}
```

---

## Step 3: Create FixturePipelineTests

Integration tests that run the real pipeline with fixture data and assert on outputs.

```
File: Client/VWare.Crawler.Service.Tests/Pipeline/FixturePipelineTests.cs
Namespace: VWare.Crawler.Service.Tests.Pipeline
```

### Test Structure

```csharp
public sealed class FixturePipelineTests : IAsyncLifetime
{
    // Resolve services from a test-specific DI container
    // Uses real ShopCrawler, FixtureMethodExecutor, ShopParserRegistry
    // Uses TestResultSink instead of CrawlResultSink
    // No database, no Google Sheets, no AI

    [Theory]
    [InlineData(Shop.SnappShop)]
    [InlineData(Shop.Mobile140)]
    [InlineData(Shop.Kalamik)]
    [InlineData(Shop.GooshiOnline)]
    public async Task Pipeline_WithFixtures_ProducesExpectedProducts(Shop shop)
    {
        // Arrange
        var request = new CrawlRunRequest
        {
            Source = CrawlSource.Fixtures,
            ShopFilter = shop,
            Max = 50,
            UseDb = false,
            FixturesPath = ResolveFixturesPath()
        };

        // Act
        await _pipeline.RunAsync(request, CancellationToken.None);

        // Assert
        var results = _testSink.Results;
        results.Should().NotBeEmpty("fixture files exist for {0}", shop);

        foreach (var (attempt, parseResult) in results)
        {
            var expectation = LoadExpectation(attempt.Target.FixturePath);
            if (expectation == null) continue; // no .expected.json yet

            if (expectation.ExpectSuccess)
                parseResult.IsSuccess.Should().BeTrue(
                    "fixture {0} should parse successfully", attempt.Target.FixturePath);

            parseResult.Products.Count.Should().BeGreaterOrEqualTo(
                expectation.MinProductCount,
                "fixture {0} should produce at least {1} products",
                attempt.Target.FixturePath, expectation.MinProductCount);

            if (expectation.MaxProductCount.HasValue)
                parseResult.Products.Count.Should().BeLessOrEqualTo(
                    expectation.MaxProductCount.Value);

            // Validate individual product expectations
            if (expectation.ExpectedProducts != null)
            {
                foreach (var expected in expectation.ExpectedProducts)
                {
                    AssertProductExpectation(parseResult.Products, expected);
                }
            }
        }
    }

    [Fact]
    public async Task Pipeline_AllFixtureShops_ProduceAtLeastOneProduct()
    {
        // Runs ALL shops with fixtures. Ensures no shop is completely broken.
        // Uses FixtureCatalog to discover which shops have fixtures.
    }

    [Theory]
    [InlineData(Shop.SnappShop)]
    public async Task Pipeline_WithFixtures_NoUnexpectedWarnings(Shop shop)
    {
        // Verify no new parse warnings appear (regression detection)
    }
}
```

### DI Container Setup for Tests

```csharp
public async Task InitializeAsync()
{
    var services = new ServiceCollection();

    // Register real components
    services.AddSingleton<CrawlerServiceSettings>(new CrawlerServiceSettings
    {
        Source = "Fixtures",
        FixturesPath = ResolveFixturesPath(),
        MaxConcurrentShops = 1,
        AttemptTimeoutSeconds = 30
    });

    // Register shop parsers (real implementations)
    services.AddSingleton<ShopParserRegistry>();
    services.AddSingleton<IShopPageParser, SnappShopFixtureParser>();
    services.AddSingleton<IShopPageParser, Mobile140FixtureParser>();
    services.AddSingleton<IShopPageParser, KalamikFixtureParser>();
    services.AddSingleton<IShopPageParser, GooshiOnlineFixtureParser>();

    // Register execution components
    services.AddSingleton<FixtureMethodExecutor>();
    services.AddSingleton<MethodExecutorResolver>();
    services.AddSingleton<IShopCrawler, ShopCrawler>();
    services.AddSingleton<ShopThrottle>();

    // Register test doubles
    services.AddSingleton<IResultSink>(_testSink);
    services.AddSingleton<ICrawlRepository>(NullCrawlRepository.Instance);
    services.AddSingleton<ICrawlerQaExporter>(NullCrawlerQaExporter.Instance);

    // Register pipeline
    services.AddSingleton<CrawlPipeline>();
    services.AddSingleton<InputSourceResolver>();
    services.AddSingleton<IInputSource, FixtureInputSource>();

    services.AddLogging(b => b.AddConsole());

    _provider = services.BuildServiceProvider();
    _pipeline = _provider.GetRequiredService<CrawlPipeline>();
}
```

---

## Step 4: Create Fixture Expectations for Priority Shops

### For each shop with existing fixtures:

1. **Run the pipeline once manually** against the fixture to see current output
2. **Capture the output** as the baseline expectation
3. **Create `.expected.json`** files

Example process:
```bash
# Run crawler in fixture mode for SnappShop, output to JSONL
dotnet run --project Client/VWare.Crawler.Service -- \
  --source Fixtures \
  --shop SnappShop \
  --fixtures-path Test/VWare.Crawler.Lab/Fixtures \
  --output logs/snappshop-baseline.jsonl \
  --no-db
```

Then create `Test/VWare.Crawler.Lab/Fixtures/Snappshop/{file}.expected.json` based on the JSONL output.

---

## Step 5: CI Integration

Add to your build pipeline:
```yaml
- name: Run Fixture Pipeline Tests
  run: dotnet test Client/VWare.Crawler.Service.Tests --filter "FullyQualifiedName~Pipeline"
```

These tests should:
- Run on every PR/commit
- Take < 30 seconds (no network, no DB, no AI)
- Fail the build if any fixture produces unexpected results

---

## Verification Checklist

- [ ] `FixtureExpectation` model created and can deserialize `.expected.json`
- [ ] `TestResultSink` implements `IResultSink` and captures all results
- [ ] `FixturePipelineTests` runs for SnappShop, Mobile140, Kalamik, GooshiOnline
- [ ] At least 1 `.expected.json` per shop with fixture files
- [ ] Tests pass locally with `dotnet test`
- [ ] Tests run in < 30 seconds total
- [ ] No database, network, or AI dependencies in tests

## Files to Create
| File | Type |
|------|------|
| `Client/VWare.Crawler.Service.Tests/Pipeline/FixtureExpectation.cs` | New |
| `Client/VWare.Crawler.Service.Tests/Pipeline/TestResultSink.cs` | New |
| `Client/VWare.Crawler.Service.Tests/Pipeline/FixturePipelineTests.cs` | New |
| `Test/VWare.Crawler.Lab/Fixtures/Snappshop/*.expected.json` | New (per fixture) |
| `Test/VWare.Crawler.Lab/Fixtures/mobile140/*.expected.json` | New (per fixture) |
| `Test/VWare.Crawler.Lab/Fixtures/Kalamik Pages/*.expected.json` | New (per fixture) |
| `Test/VWare.Crawler.Lab/Fixtures/Gooshi-Online/*.expected.json` | New (per fixture) |

## Files to Modify
| File | Change |
|------|--------|
| `Client/VWare.Crawler.Service.Tests/VWare.Crawler.Service.Tests.csproj` | Ensure fixture path is accessible (Content/Copy items) |
