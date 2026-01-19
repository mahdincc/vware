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
