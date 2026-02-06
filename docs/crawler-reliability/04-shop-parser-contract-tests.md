# Phase 4: Shop Parser Contract Tests

## Why This Matters
Phase 1 tests the full pipeline with fixtures. This phase tests **each shop parser in isolation** — faster to run, easier to debug when something breaks, and ensures every parser meets a minimum contract regardless of the pipeline wiring.

## Concept
Every `IShopPageParser` must satisfy a contract:
1. Given valid HTML/JSON → returns `IsSuccess = true` with products
2. Each product has a non-empty Title
3. Each product has a Price > 0 (or explicit out-of-stock status)
4. No unhandled exceptions (graceful error handling)
5. Given empty/garbage HTML → returns `IsSuccess = false` (not an exception)

---

## Step 1: Understand the Parser Interface

From the codebase:

```csharp
// VWare.Crawler.Service.Shops
public interface IPageParser
{
    Task<CrawlParseResult> ParseAsync(CrawlFetchResult fetchResult, CancellationToken cancellationToken);
}

public interface IShopPageParser : IPageParser
{
    Shop Shop { get; }
}
```

The parser receives a `CrawlFetchResult` containing `RawContent` (the HTML/JSON body) and returns a `CrawlParseResult` with `Products` and `IsSuccess`.

### Existing Parsers
Located in `Client/VWare.Crawler.Service/Shops/Parsers/`:
- `SnappShopFixtureParser` (Shop.SnappShop)
- `Mobile140FixtureParser` (Shop.Mobile140)
- `KalamikFixtureParser` (Shop.Kalamik)
- `GooshiOnlineFixtureParser` (Shop.GooshiOnline)

Additional parsers live in `Services/Crawler/` as `ShopCreator` implementations — these are the live parsers used with Selenium/HtmlAgilityPack.

---

## Step 2: Create the Contract Test Base

```
File: Client/VWare.Crawler.Service.Tests/Parsers/ShopParserContractTests.cs
Namespace: VWare.Crawler.Service.Tests.Parsers
```

```csharp
public sealed class ShopParserContractTests
{
    private static readonly string FixturesRoot =
        Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "Test", "VWare.Crawler.Lab", "Fixtures"));

    /// <summary>
    /// Dynamically discovers all shops with fixture files and tests each one.
    /// </summary>
    public static IEnumerable<object[]> ShopFixtureData()
    {
        // Map directory names to Shop enum
        var shopDirMap = new Dictionary<string, Shop>(StringComparer.OrdinalIgnoreCase)
        {
            ["Snappshop"] = Shop.SnappShop,
            ["Digikala"] = Shop.Digikala,
            ["mobile140"] = Shop.Mobile140,
            ["Kalamik Pages"] = Shop.Kalamik,
            ["Gooshi-Online"] = Shop.GooshiOnline,
            ["Lipak"] = Shop.Lipak,
            ["technolife"] = Shop.Technolife,
            ["Farnaa"] = Shop.Farnaa,
            ["19kala"] = Shop.NineteenKala,
            // Add more mappings as shops are onboarded
        };

        foreach (var dir in Directory.GetDirectories(FixturesRoot))
        {
            var dirName = Path.GetFileName(dir);
            if (!shopDirMap.TryGetValue(dirName, out var shop)) continue;

            var htmlFiles = Directory.GetFiles(dir, "*.html")
                .Concat(Directory.GetFiles(dir, "*.txt"))
                .Take(3); // Limit to 3 fixtures per shop for speed

            foreach (var file in htmlFiles)
            {
                yield return new object[] { shop, file };
            }
        }
    }

    // ---- CONTRACT 1: Valid fixture produces products ----

    [Theory]
    [MemberData(nameof(ShopFixtureData))]
    public async Task Parser_ValidFixture_ReturnsProducts(Shop shop, string fixturePath)
    {
        var parser = ResolveParser(shop);
        if (parser == null)
        {
            // No parser registered for this shop yet — skip, don't fail
            return;
        }

        var html = await File.ReadAllTextAsync(fixturePath);
        var fetchResult = CreateFetchResult(shop, fixturePath, html);

        var parseResult = await parser.ParseAsync(fetchResult, CancellationToken.None);

        // Contract: valid fixture must parse successfully
        parseResult.IsSuccess.Should().BeTrue(
            "Parser for {0} should successfully parse {1}", shop, Path.GetFileName(fixturePath));

        // Contract: must produce at least 1 product
        parseResult.Products.Should().NotBeEmpty(
            "Parser for {0} should find products in {1}", shop, Path.GetFileName(fixturePath));
    }

    // ---- CONTRACT 2: Products have valid titles ----

    [Theory]
    [MemberData(nameof(ShopFixtureData))]
    public async Task Parser_Products_HaveNonEmptyTitles(Shop shop, string fixturePath)
    {
        var parser = ResolveParser(shop);
        if (parser == null) return;

        var html = await File.ReadAllTextAsync(fixturePath);
        var fetchResult = CreateFetchResult(shop, fixturePath, html);
        var parseResult = await parser.ParseAsync(fetchResult, CancellationToken.None);

        if (!parseResult.IsSuccess) return; // covered by Contract 1

        foreach (var product in parseResult.Products)
        {
            product.Title.Should().NotBeNullOrWhiteSpace(
                "Product from {0} parser should have a title (fixture: {1})",
                shop, Path.GetFileName(fixturePath));
        }
    }

    // ---- CONTRACT 3: Products have valid prices ----

    [Theory]
    [MemberData(nameof(ShopFixtureData))]
    public async Task Parser_Products_HaveValidPrices(Shop shop, string fixturePath)
    {
        var parser = ResolveParser(shop);
        if (parser == null) return;

        var html = await File.ReadAllTextAsync(fixturePath);
        var fetchResult = CreateFetchResult(shop, fixturePath, html);
        var parseResult = await parser.ParseAsync(fetchResult, CancellationToken.None);

        if (!parseResult.IsSuccess) return;

        foreach (var product in parseResult.Products)
        {
            // Price can be null if out of stock, but if present must be > 0
            if (product.Price.HasValue)
            {
                product.Price.Value.Should().BeGreaterThan(0,
                    "Product '{0}' from {1} has invalid price",
                    product.Title, shop);
            }
        }
    }

    // ---- CONTRACT 4: Empty HTML doesn't throw ----

    [Theory]
    [InlineData(Shop.SnappShop)]
    [InlineData(Shop.Mobile140)]
    [InlineData(Shop.Kalamik)]
    [InlineData(Shop.GooshiOnline)]
    public async Task Parser_EmptyHtml_DoesNotThrow(Shop shop)
    {
        var parser = ResolveParser(shop);
        if (parser == null) return;

        var fetchResult = CreateFetchResult(shop, "empty.html", "");

        var act = () => parser.ParseAsync(fetchResult, CancellationToken.None);

        await act.Should().NotThrowAsync(
            "Parser for {0} should handle empty HTML gracefully", shop);
    }

    // ---- CONTRACT 5: Malformed HTML doesn't throw ----

    [Theory]
    [InlineData(Shop.SnappShop)]
    [InlineData(Shop.Mobile140)]
    [InlineData(Shop.Kalamik)]
    [InlineData(Shop.GooshiOnline)]
    public async Task Parser_MalformedHtml_DoesNotThrow(Shop shop)
    {
        var parser = ResolveParser(shop);
        if (parser == null) return;

        var garbage = "<html><body><div class='product'><span>incomplete";
        var fetchResult = CreateFetchResult(shop, "malformed.html", garbage);

        var act = () => parser.ParseAsync(fetchResult, CancellationToken.None);

        await act.Should().NotThrowAsync(
            "Parser for {0} should handle malformed HTML gracefully", shop);
    }

    // ---- HELPERS ----

    private static IShopPageParser? ResolveParser(Shop shop)
    {
        // Create parser instances directly (no DI needed for isolated tests)
        return shop switch
        {
            Shop.SnappShop => new SnappShopFixtureParser(),
            Shop.Mobile140 => new Mobile140FixtureParser(),
            Shop.Kalamik => new KalamikFixtureParser(),
            Shop.GooshiOnline => new GooshiOnlineFixtureParser(),
            // Add new parsers here as they're created
            _ => null
        };
    }

    private static CrawlFetchResult CreateFetchResult(Shop shop, string path, string content) =>
        new()
        {
            Target = new CrawlTarget { Shop = shop, Url = $"https://test/{Path.GetFileName(path)}" },
            CapturedAtUtc = DateTime.UtcNow,
            HttpStatusCode = 200,
            ContentType = "text/html",
            RawContent = content,
            RawHash = CrawlAttempt.ComputeUrlHash(content),
            ErrorType = CrawlErrorType.None
        };
}
```

---

## Step 3: Snapshot-Based Regression Tests (Optional Enhancement)

For maximum safety, create "snapshot" tests that compare current parser output against a saved baseline:

```
File: Client/VWare.Crawler.Service.Tests/Parsers/ParserSnapshotTests.cs
```

```csharp
public sealed class ParserSnapshotTests
{
    /// <summary>
    /// Compares parser output against a saved JSON snapshot.
    /// First run: creates the snapshot. Subsequent runs: compares against it.
    /// </summary>
    [Theory]
    [MemberData(nameof(ShopParserContractTests.ShopFixtureData),
        MemberType = typeof(ShopParserContractTests))]
    public async Task Parser_Output_MatchesSnapshot(Shop shop, string fixturePath)
    {
        var parser = ResolveParser(shop);
        if (parser == null) return;

        var html = await File.ReadAllTextAsync(fixturePath);
        var fetchResult = CreateFetchResult(shop, fixturePath, html);
        var parseResult = await parser.ParseAsync(fetchResult, CancellationToken.None);

        var snapshotPath = fixturePath + ".snapshot.json";
        var currentOutput = SerializeForSnapshot(parseResult);

        if (!File.Exists(snapshotPath))
        {
            // First run — create baseline
            await File.WriteAllTextAsync(snapshotPath, currentOutput);
            Assert.Fail($"Snapshot created at {snapshotPath}. Review and re-run.");
            return;
        }

        var expectedOutput = await File.ReadAllTextAsync(snapshotPath);

        currentOutput.Should().Be(expectedOutput,
            "Parser output for {0}/{1} has changed. " +
            "If intentional, delete the snapshot file and re-run.",
            shop, Path.GetFileName(fixturePath));
    }

    private static string SerializeForSnapshot(CrawlParseResult result)
    {
        // Serialize only the stable, meaningful fields
        var snapshot = new
        {
            result.IsSuccess,
            ProductCount = result.Products.Count,
            Products = result.Products.Select(p => new
            {
                p.Title,
                p.Price,
                p.Brand,
                // Exclude timestamps, dynamic IDs, etc.
            }).OrderBy(p => p.Title)
        };

        return JsonSerializer.Serialize(snapshot, new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });
    }
}
```

---

## Step 4: Tracking Coverage

Create a simple inventory of which shops have parser tests:

```
File: Client/VWare.Crawler.Service.Tests/Parsers/PARSER_COVERAGE.md
```

| Shop | Has Fixture Parser | Has Fixture Files | Contract Tests | Snapshot Tests |
|------|-------------------|-------------------|----------------|----------------|
| SnappShop | Yes | Yes | Pending | Pending |
| Mobile140 | Yes | Yes | Pending | Pending |
| Kalamik | Yes | Yes | Pending | Pending |
| GooshiOnline | Yes | Yes | Pending | Pending |
| Digikala | No (API-based) | Yes | N/A | N/A |
| Lipak | No | Yes | Pending | Pending |
| Technolife | No | Yes | Pending | Pending |
| Farnaa | No | Yes | Pending | Pending |
| 19kala | No | Yes | Pending | Pending |

Update this as you add parsers and tests.

---

## Verification Checklist

- [ ] `ShopParserContractTests` created with 5 contract tests
- [ ] Tests auto-discover fixture files via `ShopFixtureData()`
- [ ] Contract 1: Valid fixture → products returned
- [ ] Contract 2: Products have non-empty titles
- [ ] Contract 3: Products have valid prices (> 0 when present)
- [ ] Contract 4: Empty HTML → no exception
- [ ] Contract 5: Malformed HTML → no exception
- [ ] Optional: `ParserSnapshotTests` with baseline comparison
- [ ] Tests pass for all 4 existing fixture parsers
- [ ] Test execution takes < 10 seconds

## Files to Create
| File | Type |
|------|------|
| `Tests/Parsers/ShopParserContractTests.cs` | New |
| `Tests/Parsers/ParserSnapshotTests.cs` | New (optional) |

## Files to Modify
None — these are purely additive tests.
