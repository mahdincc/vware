# VWare Knowledge Base

> Comprehensive documentation for the VWare omnichannel retail automation platform.
> This document is used by the AI chatbot to provide accurate, source-cited responses.

## Overview

**VWare** is an omnichannel retail automation platform built with **.NET 9.0 / C# 13**. It automates price monitoring, competitive analysis, and marketplace integration for e-commerce businesses.

### Main Components
- **Crawler Service**: Extracts product prices from competitor websites
- **Calculator**: Determines optimal pricing based on margins and competition
- **Dashboard**: Web-based control panel with AI chatbot
- **Lite Tools**: Standalone executables for end users

---

## Project Structure

```
VWare/
├── Client/
│   └── VWare.Crawler.Service/
│       ├── Configuration/         # Options classes
│       ├── Core/
│       │   ├── AI/               # LLM integrations
│       │   ├── Calculators/      # Pricing logic
│       │   ├── Crawlers/         # Shop parsers
│       │   └── Services/         # Business logic
│       ├── Infrastructure/       # DB, caching, health
│       ├── Models/              # Domain models
│       └── appsettings.json     # Main configuration
├── Presentation/
│   └── index.html               # Dashboard with AI chat
├── docs/
│   ├── gapgpt-integration.md
│   ├── llm-integration-plan.md
│   └── vware-knowledge-base.md  # This file
└── Test/
    └── VWare.Crawler.Lab/       # Test fixtures
```

---

## Shop Crawlers

Shop-specific parsers that extract product data from e-commerce websites.

### Supported Shops

| Shop | Method | Status | Config Key |
|------|--------|--------|------------|
| Lipak | HtmlAgilityPack | Active | `Settings.Calculator.Lipak` |
| Farnaa | HtmlAgilityPack | Active | `Settings.Calculator.Farnaa` |
| GooshiOnline | HtmlAgilityPack | Active | `Settings.Calculator.GooshiOnline` |
| Zitro | HtmlAgilityPack | Active | `Settings.Calculator.Zitro` |
| NineteenKala | HtmlAgilityPack | Active | `Settings.Calculator.NineteenKala` |
| Kalatik | HtmlAgilityPack | Active | `Settings.Calculator.Kalatik` |
| Digikala | Api | Inactive | `Settings.Calculator.Digikala` |
| Mobile140 | Api | Inactive | `Settings.Calculator.Mobile140` |
| SnappShop | Api | Active | `Settings.Calculator.SnappShop` |

### Crawl Methods

- **HtmlAgilityPack**: Parses HTML directly using the HtmlAgilityPack library
- **Api**: Uses official or reverse-engineered APIs
- **Selenium**: Browser automation for JavaScript-heavy sites (deprecated)

### Crawler Configuration

```json
{
  "Settings": {
    "Calculator": {
      "Lipak": {
        "IsActive": true,
        "Method": "HtmlAgilityPack",
        "ShowChrome": false,
        "NumberCrawlAttempts": 5,
        "TaskDelay": 0.3,
        "BatchSizeForRunTasks": 15
      }
    }
  }
}
```

**Source**: `Core/Crawlers/`

---

## Calculator & Pricing

The price calculation engine determines optimal prices based on competitor data.

### Features
- Minimum price detection across competitors
- Profit margin calculation with commission rates
- Category-based pricing profiles
- Stock management and lead time settings

### Key Configuration

```json
{
  "Settings": {
    "Calculator": {
      "MinimumProfitPercentage": 5,
      "MaximumProfitPercentage": 20,
      "StockQuantity": 10,
      "RoundPriceRatio": 1000,
      "Commission": 2
    }
  }
}
```

### Category Pricing

Category-specific pricing rules allow different margins for different product types:

```json
{
  "CategoryPricing": {
    "CategoryProfiles": [
      {
        "CategoryKey": "mobile",
        "CategoryName": "Mobile Phones",
        "CommissionRate": 2.5,
        "TargetMarginPercent": 8,
        "MinMarginPercent": 5,
        "MaxMarginPercent": 15
      }
    ],
    "DefaultProfile": {
      "CategoryKey": "default",
      "TargetMarginPercent": 10
    }
  }
}
```

**Source**: `Core/Calculators/`

---

## SnappShop Integration

Primary marketplace integration for product listing and pricing.

### Configuration

```json
{
  "Settings": {
    "Calculator": {
      "SnappShop": {
        "IsActive": true,
        "Token": "use-env-token",
        "TokenApi": "use-env-token",
        "UseTokenApi": false,
        "ShopCode": "q7eWZN",
        "UserAgent": "REPLACE_WITH_UNIQUE_CODE",
        "MaximumOrder": 1,
        "Stock": 1,
        "LeadTime": 1,
        "HasExpressDelivery": true,
        "ResetStockBeforeRun": false
      }
    }
  }
}
```

### Authentication
- **Token**: JWT token for web interface operations
- **TokenApi**: API token for backend calls
- **ShopCode**: Unique shop identifier
- **UserAgent**: Request user agent string

**Source**: `Core/Services/SnappShopService.cs`

---

## Google Sheets Integration

Data source and QA tracking via Google Sheets.

### Configuration

```json
{
  "Settings": {
    "GoogleSheet": {
      "SpreadId": "1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0",
      "Name": "Robot - Data Model",
      "QaName": "CrawlersQA",
      "CredentialsPath": "client_secrets.json",
      "ColumnRange": "A:ZZ"
    }
  }
}
```

### Column Mapping

Shop-specific columns are defined in `Settings.GoogleSheet.ColumnIndex`:

```json
{
  "ColumnIndex": {
    "LipakLink": 30,
    "LipakColor": 31,
    "FarnaaLink": 34,
    "FarnaaColor": 35
    // ... more columns
  }
}
```

**Source**: `Core/Services/GoogleSheetService.cs`

---

## AI Integrations

### Ollama (Local LLM)

```json
{
  "Ollama": {
    "Enabled": true,
    "BaseUrl": "http://127.0.0.1:11434",
    "Model": "qwen3:8b",
    "MaxTokens": 512,
    "Temperature": 0.3,
    "TimeoutSeconds": 30
  }
}
```

**Use Cases**: Match explanation, error triage, QA enrichment

**Source**: `Core/AI/OllamaClient.cs`

### GapGPT (OpenAI-compatible Proxy)

```json
{
  "GapGpt": {
    "Enabled": true,
    "PrimaryBaseUrl": "https://api.gapgpt.app/v1",
    "FallbackBaseUrl": "https://api.gapapi.com/v1",
    "ApiKey": "sk-...",
    "Model": "claude-sonnet-4-20250514",
    "MaxTokens": 2048,
    "Temperature": 0.3
  }
}
```

**Available Models**:
- `claude-sonnet-4-20250514` - Best for coding
- `claude-opus-4-5-20251101` - Most powerful
- `claude-3-5-haiku-20241022` - Fast and cheap
- `gpt-4o`, `gpt-4.1`

**Source**: `Core/AI/GapGptClient.cs`

### LLM Enrichment Pipeline

Async queue-based processing for LLM tasks:

```json
{
  "LlmEnrichment": {
    "Enabled": true,
    "QueueCapacity": 1000,
    "BatchSize": 10,
    "ProcessingIntervalMs": 100,
    "MaxConcurrentRequests": 3
  }
}
```

**Source**: `Core/AI/LlmEnrichmentQueue.cs`

---

## CLI Commands

### Crawler (VWare-Crawler-Lite.exe)

| Command | Description |
|---------|-------------|
| `--init` | Initialize workspace with folder structure |
| `--crawl` | Run price crawling for all active shops |
| `--crawl --shop Lipak` | Crawl specific shop only |
| `--dry-run` | Simulate run without making changes |
| `--health` | Run health diagnostics |
| `--help` | Show all available commands |

### Calculator (VWare-Calculator-Lite.exe)

| Command | Description |
|---------|-------------|
| `--calculate` | Run price calculations |
| `--update` | Update prices on SnappShop |
| `--dry-run` | Preview changes without applying |
| `--health` | Run health diagnostics |

**Source**: `Client/VWare.Crawler.Service/Program.cs`

---

## Configuration Reference

### Main File: `appsettings.json`

| Section | Description |
|---------|-------------|
| `ConnectionStrings` | Database connection string |
| `Settings` | Main application settings |
| `Settings.Calculator` | Calculator and crawler configuration |
| `CrawlerService` | Crawler service settings (retry, throttling) |
| `Claude` / `Ollama` / `GapGpt` | AI provider configurations |
| `LlmEnrichment` | LLM enrichment pipeline settings |
| `CrawlersQA` | QA sheet configuration |
| `Serilog` | Logging configuration |

### Environment Variables

| Variable | Description |
|----------|-------------|
| `GAPGPT_API_KEY` | GapGPT API key (overrides config) |
| `SNAPPSHOP_TOKEN` | SnappShop authentication token |

---

## Troubleshooting

### Crawler returns empty results
- Check if shop website structure changed
- Increase `NumberCrawlAttempts` in config
- Check network connectivity
- Review logs in `logs/` folder

### SnappShop update fails
- Verify Token is valid and not expired
- Check ShopCode is correct
- Ensure `UseTokenApi` matches token type

### Google Sheets authentication error
- Verify `client_secrets.json` exists
- Re-authorize if token expired
- Check `SpreadId` is correct

### AI/LLM not responding
- Check Ollama is running (`http://127.0.0.1:11434`)
- Verify API key for GapGPT
- Check circuit breaker state (may be open after failures)

---

## Data Flow

```
┌─────────────────┐
│  Google Sheet   │  (Product links & metadata)
└────────┬────────┘
         │
         ▼
┌─────────────────┐
│    Crawler      │  (Fetches competitor prices)
└────────┬────────┘
         │
         ▼
┌─────────────────┐
│   Calculator    │  (Determines optimal price)
└────────┬────────┘
         │
         ▼
┌─────────────────┐
│   SnappShop     │  (Updates products)
└────────┬────────┘
         │
         ▼
┌─────────────────┐
│    QA Sheet     │  (Records results)
└─────────────────┘
```

---

## Best Practices

1. **Always run `--dry-run` before actual updates**
2. **Monitor QA sheet for crawl failures**
3. **Use category pricing for different product types**
4. **Set appropriate delays to avoid rate limiting**
5. **Keep tokens secure using environment variables**
6. **Review logs in `logs/` folder for debugging**
7. **Use `--health` command regularly to verify setup**

---

## Version History

- **v1.0** - Initial knowledge base creation (Jan 2026)

---

*This document is automatically used by the VWare AI Assistant chatbot.*
