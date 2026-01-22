---
name: vware-crawler
description: Develop and debug VWare Crawler Service for web scraping competitor prices from Iranian e-commerce sites (GooshiOnline, Mobile140, Lipak, Farnaa, TechnoLife, etc.). Use when working with crawlers, parsers, price extraction, stock detection, or crawler QA exports.
allowed-tools: Read, Grep, Glob, Bash(dotnet:*)
---

# VWare Crawler Service

## Overview
The Crawler Service scrapes competitor e-commerce sites to gather pricing data for price comparison and competitive pricing strategies.

## Key Directories
- `Client/VWare.Crawler.Service/` - Main crawler service
- `Client/VWare.Crawler.Service/Core/` - Domain models and interfaces
- `Client/VWare.Crawler.Service/Infrastructure/` - Shop-specific implementations
- `Client/VWare.Crawler.Service/Parsers/` - HTML parsers for each shop
- `tests/VWare.Crawler.Service.Tests/` - Unit tests
- `Test/VWare.Crawler.Lab/Fixtures/` - HTML fixtures for testing

## Supported Shops
Each shop has its own crawler configuration in `appsettings.json`:

| Shop | Method | Key Files |
|------|--------|-----------|
| GooshiOnline | HtmlAgilityPack | GooshiOnlineParser.cs |
| Mobile140 | Api | Mobile140Crawler.cs |
| Lipak | HtmlAgilityPack | LipakParser.cs |
| Farnaa | HtmlAgilityPack | FarnaaParser.cs |
| TechnoLife | HtmlAgilityPack | TechnoLifeParser.cs |
| Digikala | Api | DigikalaCrawler.cs |
| Kalamik | HtmlAgilityPack | KalamikParser.cs |

## Core Interfaces
```csharp
ICrawlProvider      // Fetches HTML/API data
IPageParser         // Parses HTML to extract data
IShopPageParser     // Shop-specific parsing
INormalizer         // Normalizes extracted data
ICrawlResultWriter  // Writes results to storage
```

## Domain Models
- `CrawlTarget` - Input: what to crawl (URL, color, shop)
- `CrawlFetchResult` - Raw fetched data
- `CrawlParseResult` - Parsed price/stock data
- `NormalizedOffer` - Final normalized offer
- `CrawlerQaRow` - QA export row for GoogleSheets

## Configuration (appsettings.json)
```json
{
  "CrawlerService": {
    "Source": "Live",           // "Live" or "Fixture"
    "Max": 50,                  // Max items to crawl
    "UseDb": true,              // Save to database
    "AttemptTimeoutSeconds": 45,
    "MaxConcurrentShops": 4
  },
  "Settings": {
    "Calculator": {
      "GooshiOnline": {
        "IsActive": true,
        "Method": "HtmlAgilityPack",
        "TaskDelay": 0.8,
        "BatchSizeForRunTasks": 8
      }
    }
  }
}
```

## Common Tasks

### Run Crawler Service
```bash
cd Client/VWare.Crawler.Service
dotnet run
```

### Run Link Filler (AI-Powered)
Automatically fills missing supplier links using Claude AI:
```bash
# Fill Mobile140 links
dotnet run --project Client/VWare.Crawler.Service -- --linkfiller --shop Mobile140

# Fill with limits and high confidence
dotnet run --project Client/VWare.Crawler.Service -- --linkfiller --shop Farnaa --max 10 --minconfidence 8.0
```

Bot-filled links are marked with "byBot" in the color column for manual review.

### Run Crawler Tests
```bash
dotnet test Client/VWare.Crawler.Service.Tests
```

### Add New Shop Crawler
1. Create parser in `Parsers/` implementing `IShopPageParser`
2. Add configuration in `appsettings.json`
3. Register in DI container
4. Add column mappings in `GoogleSheet.ColumnIndex`
5. Create test fixtures in `Test/VWare.Crawler.Lab/Fixtures/`

## Important Patterns

### Stock Detection
- Check for "out of stock" indicators in HTML
- Recent fix: GooshiOnline was incorrectly marking out-of-stock as in-stock
- Always verify stock detection logic with real HTML samples

### Price Extraction
- Prices use Toman/Rial (multiply/divide by 10)
- Remove formatting (commas, currency symbols)
- Handle "contact for price" scenarios

### Timezone Handling
- `LastCrawledAt` must be converted to Tehran timezone
- Use `TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time")`

## QA Export (CrawlersQA Sheet)
Results are exported to GoogleSheets for validation:
- SpreadsheetId: `1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0`
- Sheet: `CrawlersQA`
- Columns: SnappShopID, ShopName, Price, Stock, CrawledAt, Error

## Debugging Tips
- Set `Source: "Fixture"` to use saved HTML files
- Check `logs/crawler-service-.log` for errors
- Use `CrawlerService.OutputPath` for JSONL output
- Enable individual shop with `IsActive: true`

## AI-Powered Link Matching (Core/AI)

### Key Files
- `Core/AI/IClaudeClient.cs` - Interface for Claude AI operations
- `Core/AI/ClaudeClient.cs` - Claude API implementation (Anthropic.SDK)
- `Core/AI/ILinkMatcher.cs` - Interface for link matching
- `Core/AI/ClaudeLinkMatcher.cs` - AI-powered link matcher
- `Core/AI/ProductFeatures.cs` - Product feature model
- `Core/AI/ProductFeatureExtractor.cs` - Rule-based feature extraction
- `Execution/LinkFillerRunner.cs` - Link filler orchestrator

## Mobile140 Reference Indexing & Link Matching

### Overview
The Mobile140 Reference Indexer builds a searchable index of Mobile140 products from the live API, enabling automated link matching between SnappShop/Digikala products and Mobile140.

### Key Files
- `Core/AI/Indexing/Mobile140ReferenceIndexer.cs` - Indexes Mobile140 products from API
- `Core/AI/Indexing/FeaturePacks/FeaturePackFactory.cs` - Converts products to FeaturePacks
- `Core/AI/Indexing/FeaturePacks/HeadphoneFeaturePack.cs` - Headphone-specific matching

### CLI Commands

**Build Mobile140 Index from Live API:**
```bash
# Index mobile phones
dotnet run -- --index-mobile140-live --mobile140-category mobile --max-pages 20

# Index headphones
dotnet run -- --index-mobile140-live --mobile140-category headphone-handsfree --max-pages 20

# Index all categories
dotnet run -- --index-mobile140-live --mobile140-category all --max-pages 10
```

**Fill Mobile140 Links in CSV:**
```bash
dotnet run -- --fill-mobile140-links \
  --input-csv "./Data/link_matcher_input.csv" \
  --supplier-index "./Data/mobile140-references"
```

### Supported Categories
| Category Slug | Standard Code | Products |
|---------------|---------------|----------|
| `mobile` | Mobile | Phones |
| `headphone-handsfree` | Headphone | TWS, Headphones |
| `laptop` | Laptop | Laptops |
| `smart-watch` | Smartwatch | Watches |
| `power-bank` | PowerBank | Power banks |
| `speaker` | Speaker | Speakers |
| `console` | Console | Gaming consoles |

### Index Output Format
JSON files stored in `Data/mobile140-references/`:
```
mobile140_mobile_reference.json
mobile140_headphone_reference.json
mobile140_laptop_reference.json
...
```

### Feature Extraction
Extracts from Persian product titles:
- **Mobile**: Brand, Model, Storage (ظرفیت 128 گیگابایت), RAM (رم 4 گیگابایت), Network
- **Headphone**: Brand, Model (AirPods Pro 2, Galaxy Buds 3), ANC, Device Kind
- **Laptop**: Brand, Model, CPU, GPU, Screen Size, RAM, Storage
- **PowerBank**: Brand, Model, Capacity (mAh)

### Headphone Model Patterns
Special patterns for accurate headphone matching:
- Apple: AirPods, AirPods 2, AirPods 3, AirPods Pro, AirPods Pro 2, AirPods Max
- Samsung: Galaxy Buds, Buds 2, Buds Pro, Buds 2 Pro, Buds 3, Buds 3 Pro, Buds FE, Buds Live
- JBL: Tune series, Wave series, Live series
- Sony: WF-1000XM series, WH-1000XM series
- Anker: Soundcore Liberty, Soundcore P-series

### Configuration (appsettings.json)
```json
{
  "Claude": {
    "Enabled": true,
    "ApiKey": "your-anthropic-api-key",
    "Model": "claude-sonnet-4-5-20250929",
    "MinMatchConfidence": 7.0,
    "MaxCandidatesPerProduct": 5
  }
}
```

### Feature Extraction
Extracts from product titles:
- Brand (Samsung, Xiaomi, Apple, Huawei, etc.)
- Model (Galaxy A54, Redmi Note 13, iPhone 15, etc.)
- Storage (64GB, 128GB, 256GB, 512GB)
- RAM (4GB, 6GB, 8GB, 12GB)
- Network (4G, 5G)
- Color (Black, White, Blue, etc.) - Persian and English
- Variants (Pro, Plus, Ultra, Max, Lite, Mini, SE, FE)

## Crawler Generator (AI-Powered)

### Overview
The Crawler Generator automates the process of creating new shop crawlers by:
1. Recording HAR traffic from target websites
2. Analyzing page structure with Claude AI
3. Generating production-ready parser code

### Key Files
- `CrawlerGenerator/CrawlerGeneratorRunner.cs` - Main orchestrator
- `CrawlerGenerator/IHarRecorder.cs` - HAR recording interface
- `CrawlerGenerator/PlaywrightHarRecorder.cs` - Playwright implementation
- `CrawlerGenerator/HarParser.cs` - HAR file parser
- `CrawlerGenerator/IHarAnalyzer.cs` - AI analysis interface
- `CrawlerGenerator/ClaudeHarAnalyzer.cs` - Claude AI analyzer
- `CrawlerGenerator/CrawlerCodeGenerator.cs` - Code generation

### CLI Options
```bash
# Record and analyze a URL
dotnet run -- --generate-crawler --record-url https://shop.example.com/product/123

# Analyze existing HAR file
dotnet run -- --generate-crawler --har-file recording.har

# Analyze fixture file (AI fallback to heuristics)
dotnet run -- --generate-crawler --fixture-file "Fixtures/Shop/product.html"

# Optimize existing crawler
dotnet run -- --generate-crawler --optimize --shop GooshiOnline

# Generate code
dotnet run -- --generate-crawler --har-file recording.har --generate-code --output-dir ./output
```

### Crawl Methods
| Method | Detection | Use Case |
|--------|-----------|----------|
| `Api` | JSON API endpoints in HAR | Best for sites with REST APIs |
| `JsonInHtml` | `__NEXT_DATA__`, `__INITIAL_STATE__` | NextJS/SPA applications |
| `HtmlAgilityPack` | Traditional HTML structure | Server-rendered pages |
| `Selenium` | Heavy JS, dynamic content | Sites requiring browser rendering |

### Heuristic Fallback
When Claude AI is unavailable:
- Detects NextJS `__NEXT_DATA__` script tags
- Identifies SPA `__INITIAL_STATE__` patterns
- Finds common price selectors (`.price`, `[data-price]`, etc.)
- Detects stock indicators (موجود, ناموجود, out of stock)
- Recognizes Persian/Arabic digit formats

### Code Generation Templates
Generated parsers follow VWare patterns:
- Implements `IShopPageParser` interface
- Uses sealed class pattern
- Includes proper error handling
- Handles Persian digit conversion
- Follows naming convention: `{Shop}FixtureParser.cs`

### Optimization Mode
Analyzes existing fixtures to suggest improvements:
- Scans `Test/VWare.Crawler.Lab/Fixtures/{Shop}/`
- Identifies alternative selectors
- Suggests stock detection improvements
- Recommends price parsing fixes
- Prioritizes suggestions: High, Medium, Low
