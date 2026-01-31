---
name: vware-calculator
description: Develop VWare Calculator Service for computing optimal selling prices on SnappShop marketplace. Use when working with price calculations, profit margins, GoogleSheets integration, commission rates, or the pricing algorithm.
allowed-tools: Read, Grep, Glob, Bash(dotnet:*)
---

# VWare Calculator Service

## Overview
The Calculator Service computes optimal selling prices for products on SnappShop marketplace based on supplier costs, competitor prices, commission rates, and profit margins.

## Key Directories
- `Client/VWare.Calculator.Service/` - Main calculator service
- `Client/VWare.Calculator.Service/Infrastructure/` - Core implementations
- `Client/VWare.Calculator.Service/Infrastructure/Qa/` - QA export functionality
- `Client/VWare.Calculator.Service.Tests/` - Unit tests

## Key Files
- `Infrastructure/Price.cs` - Core pricing logic
- `Infrastructure/Core.cs` - Main pipeline orchestration
- `Infrastructure/SuccessTracker.cs` - DB-backed success tracking
- `Infrastructure/CrawlerLauncher.cs` - Auto-trigger Crawler when prices stale
- `Infrastructure/SmartInventoryResetter.cs` - Incremental inventory reset logic
- `Infrastructure/SupplierOfferReader.cs` - New schema DB queries
- `Infrastructure/Qa/GoogleSheetsCalculatorQaExporter.cs` - QA export to GoogleSheets
- `appsettings.json` - Configuration
- `appsettings.Production.json` - Production settings

## Pricing Algorithm

### Input Data
1. **Supplier Price** - Cost from crawler data
2. **Competitor Prices** - From crawled shops
3. **Commission Rate** - SnappShop commission (typically 2%)
4. **Target Margin** - Desired profit percentage

### Price Calculation Formula
```
FinalPrice = SupplierPrice * (1 + Commission) * (1 + TargetMargin)
FinalPrice = Round(FinalPrice, RoundPriceRatio)  // Round to nearest 1000
```

### Win Conditions (BuyBox)
- `WinBuyBox` - Lowest price wins
- `WinAdi` - Best price with warranty
- `WinSarfe` - Best economical option
- `WinExpress` - Fastest delivery wins

## Configuration (appsettings.json)
```json
{
  "Settings": {
    "Calculator": {
      "MinimumProfitPercentage": 5,
      "MaximumProfitPercentage": 20,
      "RoundPriceRatio": 1000,
      "SnappShop": {
        "Commission": 2,
        "DeliveryCost": 0,
        "InfrastructureFeeRate": 0,
        "Stock": 1,
        "LeadTime": 1,
        "HasExpressDelivery": true
      }
    }
  },
  "CrawlerAutoTrigger": {
    "Enabled": true,
    "TimeoutMinutes": 35,
    "PollIntervalSeconds": 30,
    "CrawlerProjectPath": "../VWare.Crawler.Service"
  },
  "SmartInventoryReset": {
    "Enabled": true
  }
}
```

## GoogleSheets Integration

### QA Export Columns (SnappShopQA sheet)
| Column | Index | Description |
|--------|-------|-------------|
| A | 0 | SnappShopID (key) |
| G | 6 | SupplierName |
| H | 7 | SupplierPrice |
| I | 8 | CrawledAt |
| J | 9 | SnappshopFinalPrice |
| K | 10 | WinBuyBox (0/1) |
| L | 11 | WinAdi (0/1) |
| M | 12 | WinSarfe (0/1) |
| N | 13 | WinExpress (0/1) |
| S | 18 | ErrorFlag |

### Important: Clear Before Write
Always clear VWare columns before writing fresh data to avoid stale data:
```csharp
private static readonly int[] VWareColumns = new[]
{
    ColG_SupplierName, ColH_SupplierPrice, ColI_CrawledAt,
    ColJ_FinalPrice, ColK_WinBuyBox, ColL_WinAdi,
    ColM_WinSarfe, ColN_WinExpress, ColS_ErrorFlag
};
```

## Common Tasks

### Run Calculator Service
```bash
cd Client/VWare.Calculator.Service
dotnet run
```

### Run Calculator Tests
```bash
dotnet test Client/VWare.Calculator.Service.Tests
```

### Run QA Mode
```bash
cd Client/VWare.Calculator.Service
dotnet run -- --qa
```

## Important Patterns

### Timezone Handling
- `LastCrawledAt` MUST be converted to Tehran timezone
- Use: `TimeZoneInfo.ConvertTimeFromUtc(utcTime, tehranZone)`
- Tehran zone ID: `"Iran Standard Time"` or `"Asia/Tehran"`

### Rate Limiting (GoogleSheets API)
```csharp
private const int MaxRetries = 3;
private static readonly TimeSpan InitialRetryDelay = TimeSpan.FromSeconds(2);
```

### Credentials Path
```
Client/VWare.SnappShop.Service/credentials/vware-gsheet-integration-*.json
```

## Debugging
- Check `qa_*.txt` files for debug output
- Review `calc_matched.txt` for matching results
- Check `calc_full_output.txt` for complete run data
