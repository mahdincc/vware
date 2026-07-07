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

## Trained Link Matcher Mode

Train a pattern-based link matcher from verified CSV data for fast, consistent matching without API calls.

### Quick Start

**Train and validate a matcher:**
```bash
dotnet run --project Client/VWare.Crawler.Service -- \
  --train-linkmatcher \
  --training-csv "./Data/verified_links.csv" \
  --shop Mobile140
```

**Train with compliance validation:**
```bash
dotnet run --project Client/VWare.Crawler.Service -- \
  --train-linkmatcher \
  --training-csv "./Data/verified_links.csv" \
  --shop Mobile140 \
  --validate-samples 100 \
  --compare-ai
```

**Generate explanation reports:**
```bash
dotnet run --project Client/VWare.Crawler.Service -- \
  --train-linkmatcher \
  --training-csv "./Data/verified_links.csv" \
  --shop Mobile140 \
  --explain all \
  --report-dir "./reports/linkmatcher"
```

### Trained Matcher CLI Options
| Option | Description |
|--------|-------------|
| `--train-linkmatcher` | Enable link matcher training mode |
| `--training-csv <path>` | Path to CSV with verified product-link mappings |
| `--shop <name>` | Target shop: Mobile140, GooshiOnline, Farnaa, TechnoLife, Kalamik, Digikala |
| `--validate-samples <N>` | Number of samples for compliance validation (default: all) |
| `--compare-ai` | Compare trained matcher accuracy against Claude AI matcher |
| `--explain <level>` | Generate reports: `none`, `errors`, `all` (default: none) |
| `--report-dir <path>` | Output directory for explanation reports (default: ./reports/linkmatcher) |

### Training CSV Format
The training CSV must contain these columns:
```csv
SourceProductName,Brand,Mobile140Link,GooshiOnlineLink,FarnaaLink,...
"Samsung Galaxy S24 Ultra 256GB","Samsung","https://mobile140.com/...","https://gooshi.online/...",""
"Apple iPhone 16 Pro Max 512GB","Apple","https://mobile140.com/...","","https://farnaa.com/..."
```

| Column | Required | Description |
|--------|----------|-------------|
| `SourceProductName` | Yes | Product name from source (SnappShop/TapsiShop) |
| `Brand` | No | Brand name (improves matching accuracy) |
| `{Shop}Link` | Yes* | Verified URL for each target shop (*at least one) |

### Matching Strategies
The trained matcher tries these strategies in order:

1. **Exact Match** (score: 10.0)
   - Normalized product name → direct URL lookup
   - Fastest, requires exact match in training data

2. **Slug Pattern** (score: 9.0)
   - All required tokens present → learned URL pattern
   - Example: `galaxy + s24 + ultra + 256gb` → Samsung Galaxy S24 Ultra slug

3. **Token Scoring** (score: 5.0-8.0)
   - Sum token→slug frequency scores
   - Requires minimum score of 3 tokens matched
   - Final confidence = 5.0 + token_score (max 8.0)

4. **AI Fallback** (if configured)
   - Delegates to `ClaudeLinkMatcher` when no pattern match
   - Uses API calls, slower but handles unknown products

### Compliance Report Output
```
--- Compliance Validation (Trained Matcher) ---
Trained Matcher Results:
  Total samples: 500
  Correct: 423 (84.6%)
  Incorrect: 12
  No match: 65
  Errors: 0
  Precision: 97.2%
  Recall: 86.7%

--- Analysis ---
High-confidence errors: 3

Patterns with most errors:
  redmi-note: 4 errors
  galaxy-a: 3 errors

Recommendations:
  - Add more training examples for "redmi-note" patterns
  - Review token extraction for Galaxy A series
```

### Explanation Reports
When `--explain` is set, generates detailed reports:

**SUMMARY.md:**
```markdown
# Link Matcher Training Report
- Run ID: 20260125_143022_abc123
- Shop: Mobile140
- Accuracy: 84.6%
- Precision: 97.2%
- Recall: 86.7%

## Error Analysis
| Category | Count |
|----------|-------|
| Wrong slug | 8 |
| No pattern | 4 |

## Recommendations
- Add training data for Poco X6 series
- Review RAM extraction patterns
```

**items/row_00123.md:**
```markdown
# Row 123: Samsung Galaxy S24 Ultra 256GB
- **Status:** ✅ Correct
- **Method:** slug_pattern
- **Score:** 9.0
- **Expected:** https://mobile140.com/product-single/samsung-galaxy-s24-ultra-256gb
- **Predicted:** https://mobile140.com/product-single/samsung-galaxy-s24-ultra-256gb

## Tokens Extracted
- samsung, galaxy, s24ultra, 256gb, 5g

## Pattern Matched
- Slug: samsung-galaxy-s24-ultra-256gb
- Required tokens: [galaxy, s24ultra, 256gb]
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

---

## Data Quality and Link Corrections

### Quality Control Reports

Quality control reports are generated to track supplier link coverage and identify data quality issues:

**Generate QC Report:**
```python
python generate_qc_report.py
```

**Output:** `Data/QC_REPORT_supplier_links.txt` containing:
- Overall coverage statistics by supplier
- Coverage distribution (products with 0-14 supplier links)
- Category-level coverage analysis
- Brand-level coverage analysis
- Zero-coverage categories and brands

### Link Corrections

When incorrect supplier link mappings are identified, corrections should be documented and tracked:

**Correction Process:**
1. Create backup of data file with timestamp
2. Identify affected products and incorrect links
3. Apply corrections (typically clearing incorrect links)
4. Generate verification report
5. Document fixes in detailed report
6. Update QC report

**Example Corrections:**
- **2026-01-28**: Fixed 19 incorrect Gooshi Online links
  - AirPods 3 products incorrectly mapped to AirPods Pro URLs (9 rows)
  - iPhone 16 CH products incorrectly mapped to iPhone 16E URLs (10 rows)
  - See: `docs/supplier-link-corrections-2026-01-28.md`

### Data Files Location

All data files are stored in `Data/` directory (excluded from git):
- `supplier_links_matched_snappshop.csv` - Main supplier links dataset
- `QC_REPORT_supplier_links.txt` - Latest QC report
- `LINK_FIX_REPORT.txt` - Latest correction report
- `supplier_links_matched_snappshop_backup_*.csv` - Timestamped backups

**Note:** Data files are excluded from version control per `.gitignore`. Only documentation about data quality work is committed to git.

### Common Data Quality Issues

1. **Variant Confusion**: Products matched to wrong variant URLs
   - Example: Standard product → Pro variant URL
   - Fix: Clear incorrect links, re-run matcher with better variant detection

2. **Model Mismatch**: Products matched to different model URLs
   - Example: Model 16 → Model 16E URL
   - Fix: Clear incorrect links, improve model number validation

3. **Region Code Mismatch**: Products matched to different region URLs
   - Example: CH region → ZA region URL
   - Fix: Add region code validation in matcher

4. **Low Coverage**: Categories with 0% supplier link coverage
   - Review supplier product availability for those categories
   - Consider adding category-specific suppliers
   - Check if products exist in supplier catalogs

### Best Practices

- Always create timestamped backups before bulk corrections
- Document all corrections in `docs/` with detailed reports
- Verify fixes programmatically before considering complete
- Update QC reports after corrections
- Track data quality metrics over time
- Review validation logic in link matcher when patterns emerge
