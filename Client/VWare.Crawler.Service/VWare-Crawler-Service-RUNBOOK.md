# VWare.Crawler.Service Runbook

## Quick Start

### Crawler Mode
- Live crawl (Robot sheet):
  `dotnet run --project Client/VWare.Crawler.Service -- --source Live --max 50`
- Fixture crawl:
  `dotnet run --project Client/VWare.Crawler.Service -- --source Fixtures --shop GooshiOnline --fixturesPath ..\\..\\Test\\VWare.Crawler.Lab\\Fixtures`
- Seed crawl:
  `dotnet run --project Client/VWare.Crawler.Service -- --source Seeds --shop Digikala --seeds https://example.com/p/123`
- Smoke run (no DB writes, defaults to 5 attempts if `--max` omitted):
  `dotnet run --project Client/VWare.Crawler.Service -- --source Live --smoke`

### Link Filler Mode (AI-Powered)
Automatically finds and fills missing supplier links using Claude AI:
- Fill Mobile140 links:
  `dotnet run --project Client/VWare.Crawler.Service -- --linkfiller --shop Mobile140`
- Fill Farnaa links (max 10 products, high confidence):
  `dotnet run --project Client/VWare.Crawler.Service -- --linkfiller --shop Farnaa --max 10 --minconfidence 8.0`
- Supported shops: Mobile140, GooshiOnline, Farnaa, Lipak, TechnoLife

**Note:** Bot-filled links are marked with "byBot" in the color column for manual review.

### Mobile140 Reference Index Mode
Build searchable product index from Mobile140 API for automated link matching:

**Index products by category:**
```bash
# Index mobile phones (20 pages)
dotnet run --project Client/VWare.Crawler.Service -- \
  --index-mobile140-live --mobile140-category mobile --max-pages 20

# Index headphones
dotnet run --project Client/VWare.Crawler.Service -- \
  --index-mobile140-live --mobile140-category headphone-handsfree --max-pages 20

# Index all categories
dotnet run --project Client/VWare.Crawler.Service -- \
  --index-mobile140-live --mobile140-category all --max-pages 10 \
  --output "./Data/mobile140-references"
```

**Fill Mobile140 links from CSV:**
```bash
dotnet run --project Client/VWare.Crawler.Service -- \
  --fill-mobile140-links \
  --input-csv "./Data/link_matcher_input.csv" \
  --supplier-index "./Data/mobile140-references"
```

**Supported category slugs:** `mobile`, `headphone-handsfree`, `laptop`, `smart-watch`, `power-bank`, `speaker`, `console`, `all`

**Output:** JSON index files in `Data/mobile140-references/` (e.g., `mobile140_mobile_reference.json`)

## Startup Failures
- "CrawlerService.Shops is no longer supported": remove the `CrawlerService:Shops` block from appsettings.
- "Unsupported crawler method": update Settings:Calculator:<Shop>:Method or Shops/ShopMethodSupport.cs.

## Common Runtime Issues
- No attempts resolved:
  - Ensure Robot sheet is reachable and column indices are correct.
  - Confirm shop is active in Settings:Calculator.<Shop>.
- Timeouts:
  - Increase `CrawlerService:AttemptTimeoutSeconds` or reduce per-shop concurrency.
- QA export failures:
  - Verify `CrawlersQA:CredentialJsonPath` and spreadsheet permissions.

## CrawlersQA Columns
- Legacy columns remain at the left; new QA columns are appended to the right in a fixed order.
- Key diagnostics: RecordedAt, CorrelationId, RunId, Source, Shop, Method, Url, UrlHash, AttemptNo, DurationMs, Outcome, PriceRaw, PriceType, Stock, ErrorType.
- ErrorType meanings: Timeout, Http429, Http403, Http5xx, Http4xxOther, RedirectLoop, DnsOrNetwork, AuthRequired, TokenExpired, ParseMiss, NoPriceOnPage, BlockedByCaptcha, Unknown.

## Logs & Correlation
- Logs are written to `logs\\crawler-service-*.log`.
- Each run includes a CorrelationId in structured logs.
- Key events: CrawlStart, AttemptStart, AttemptEnd, CrawlEnd.

## Configuration
- Per-shop behavior: `Settings:Calculator:<Shop>`.
- Run-level controls: `CrawlerService` (source, retry, throttling, max, output paths).

### Link Filler / Claude AI Configuration
Located in `appsettings.json` under `Claude`:
```json
"Claude": {
  "Enabled": true,
  "ApiKey": "your-anthropic-api-key",
  "Model": "claude-sonnet-4-5-20250929",
  "MaxTokens": 1024,
  "Temperature": 0.3,
  "TimeoutSeconds": 60,
  "MaxRetries": 2,
  "MinMatchConfidence": 7.0,
  "MaxCandidatesPerProduct": 5
}
```

| Setting | Description |
|---------|-------------|
| `Enabled` | Enable/disable Claude AI integration |
| `ApiKey` | Your Anthropic API key |
| `MinMatchConfidence` | Minimum score (0-10) for link matches |
| `MaxCandidatesPerProduct` | Max candidates to evaluate per product |

## Link Filler Workflow
1. Reads eligible products from Robot Data Sheet (SnappShop/TapsiShop status = "ok")
2. Filters products with empty link column for target shop
3. For each product:
   - Extracts features from SnappShop name (brand, model, storage, RAM, color, etc.)
   - Searches target shop website for matching products
   - Uses Claude AI to compare and score matches
   - Updates sheet if confidence >= threshold
4. Marks filled links with "byBot" in color column for manual review

## Link Filler CLI Options
| Option | Description |
|--------|-------------|
| `--linkfiller` | Enable link filler mode |
| `--shop <name>` | Target shop (required): Mobile140, GooshiOnline, Farnaa, Lipak, TechnoLife |
| `--max <N>` | Max products to process (0 = unlimited) |
| `--minconfidence <score>` | Minimum confidence 0-10 (default: 7.0) |

## Mobile140 Reference Index CLI Options
| Option | Description |
|--------|-------------|
| `--index-mobile140-live` | Enable Mobile140 API indexing mode |
| `--mobile140-category <slug>` | Category to index: `mobile`, `headphone-handsfree`, `laptop`, `smart-watch`, `power-bank`, `speaker`, `console`, `all` |
| `--max-pages <N>` | Maximum pages to fetch per category (default: 10) |
| `--output <path>` | Output directory for index files (default: `./Data/mobile140-references`) |
| `--fill-mobile140-links` | Enable CSV link filling mode |
| `--input-csv <path>` | Input CSV file with SnappShop products |
| `--supplier-index <path>` | Path to Mobile140 index directory |

## Mobile140 Index Format
Each category produces a JSON file with structure:
```json
{
  "category": "Mobile",
  "products": [
    {
      "productId": 136715,
      "slug": "samsung-galaxy-a07-128gb-ram-4gb",
      "url": "https://mobile140.com/product-single/...",
      "titleFa": "گوشی موبایل سامسونگ...",
      "brandCode": "Samsung",
      "model": "A07",
      "storageGb": 128,
      "ramGb": 4,
      "variants": [...],
      "hasInStock": true,
      "extractionConfidence": 95
    }
  ]
}
```

## Crawler Generator Mode (AI-Powered)

Automatically analyzes websites and generates crawler code using HAR recording and Claude AI analysis.

### Quick Start

**Record a URL and analyze:**
```bash
dotnet run --project Client/VWare.Crawler.Service -- --generate-crawler --record-url https://shop.example.com/product/123
```

**Analyze an existing HAR file:**
```bash
dotnet run --project Client/VWare.Crawler.Service -- --generate-crawler --har-file path/to/recording.har
```

**Analyze a fixture file (when AI unavailable):**
```bash
dotnet run --project Client/VWare.Crawler.Service -- --generate-crawler --fixture-file "Test\VWare.Crawler.Lab\Fixtures\ShopName\product.html"
```

**Optimize existing crawler from fixtures:**
```bash
dotnet run --project Client/VWare.Crawler.Service -- --generate-crawler --optimize --shop GooshiOnline
```

**Generate code from analysis:**
```bash
dotnet run --project Client/VWare.Crawler.Service -- --generate-crawler --har-file recording.har --generate-code --output-dir ./output
```

### Three-Phase Workflow

1. **HAR Recording (Phase 1):** Records browser traffic using Playwright to capture all network requests
2. **AI Analysis (Phase 2):** Claude AI analyzes the HAR/HTML to recommend crawl method and selectors
3. **Code Generation (Phase 3):** Generates production-ready parser code following VWare patterns

### Recommended Crawl Methods

| Method | Use Case |
|--------|----------|
| `Api` | Site has JSON API endpoints (fastest, most reliable) |
| `JsonInHtml` | NextJS/SPA sites with `__NEXT_DATA__` or `__INITIAL_STATE__` embedded JSON |
| `HtmlAgilityPack` | Traditional server-rendered HTML pages |
| `Selenium` | JavaScript-heavy sites requiring browser rendering |

### Heuristic Fallback

When Claude AI is unavailable, the system uses heuristic analysis:
- Detects NextJS `__NEXT_DATA__` and SPA `__INITIAL_STATE__` patterns
- Identifies common price/stock CSS selectors
- Recognizes Persian/Arabic digit formats for Iranian e-commerce sites
- Falls back to `HtmlAgilityPack` if no specific pattern detected

### CLI Options

| Option | Description |
|--------|-------------|
| `--generate-crawler` | Enable crawler generator mode |
| `--record-url <url>` | URL to record with Playwright |
| `--har-file <path>` | Path to existing HAR file to analyze |
| `--fixture-file <path>` | Path to existing fixture file (HTML/TXT) |
| `--optimize` | Analyze all fixtures for a shop to suggest improvements |
| `--shop <name>` | Shop name (required for `--optimize`) |
| `--output-dir <path>` | Output directory for generated code |
| `--generate-code` | Generate parser code after analysis |
| `--headless` | Run browser in headless mode (default: true) |
| `--no-headless` | Show browser window during recording |

### Generated Files

When `--generate-code` is specified, generates:
- `{ShopName}FixtureParser.cs` - Parser implementing `IShopPageParser`
- `{ShopName}CrawlProvider.cs` - Provider implementing `ICrawlProvider`
- `analysis-result.json` - AI analysis results

### Optimization Mode

The `--optimize` flag analyzes multiple fixtures to identify patterns and suggest improvements:
- Scans `Test/VWare.Crawler.Lab/Fixtures/{Shop}/` folder
- Analyzes up to 10 fixture files
- Generates prioritized suggestions: High, Medium, Low
- Suggests alternative selectors, stock detection improvements, price parsing fixes
