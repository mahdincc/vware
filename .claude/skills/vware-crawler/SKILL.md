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
