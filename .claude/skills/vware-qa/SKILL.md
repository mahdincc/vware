---
name: vware-qa
description: Run QA tests and validation for VWare services. Use when testing QA functionality, validating GoogleSheets exports, debugging test failures, or checking data integrity across services.
allowed-tools: Read, Grep, Glob, Bash(dotnet:*)
---

# VWare QA Testing

## Overview
QA testing validates data integrity across VWare services by exporting results to GoogleSheets for manual verification and automated checks.

## QA-Enabled Services
| Service | QA Sheet | Purpose |
|---------|----------|---------|
| VWare.Calculator.Service | SnappShopQA | Validate price calculations |
| VWare.Crawler.Service | CrawlersQA | Validate crawl results |
| Viravin.TapsiShop.Service | TapsiShopQA | Validate TapsiShop pricing |

## GoogleSheets Configuration
- **SpreadsheetId**: `1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0`
- **Credentials**: `Client/VWare.SnappShop.Service/credentials/vware-gsheet-integration-*.json`

## Running Tests

### All Calculator Tests
```bash
dotnet test Client/VWare.Calculator.Service.Tests
```

### All Crawler Tests
```bash
dotnet test tests/VWare.Crawler.Service.Tests
```

### All TapsiShop Tests
```bash
dotnet test tests/Viravin.TapsiShop.Service.Tests
```

### Run Specific Test
```bash
dotnet test --filter "FullyQualifiedName~TestMethodName"
```

## QA Export Patterns

### Calculator QA Export
```csharp
// Key class: GoogleSheetsCalculatorQaExporter
// Location: Client/VWare.Calculator.Service/Infrastructure/Qa/

// Always clear VWare columns before writing
private static readonly int[] VWareColumns = { 6, 7, 8, 9, 10, 11, 12, 13, 18 };

// Export with retry logic for rate limiting
await ExportWithRetryAsync(data);
```

### Crawler QA Export
```csharp
// Key interface: ICrawlerQaExporter
// Columns: SnappShopID, ShopName, Price, InStock, CrawledAt, Error

// Batch writes to avoid rate limits
BatchSize: 100,
MinDelayBetweenWritesMs: 800
```

### TapsiShop QA Export
```csharp
// Key class: TapsiGoogleSheetsQaSink
// Key interface: ITapsiQaSink
// Fallback: TapsiFallbackCsvWriter (when GoogleSheets fails)
```

## Common Validation Checks

### 1. Timezone Validation
All timestamps must be in Tehran timezone:
```csharp
var tehranZone = TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time");
var tehranTime = TimeZoneInfo.ConvertTimeFromUtc(utcTime, tehranZone);
```

### 2. Price Data Integrity
- SupplierPrice > 0
- FinalPrice >= SupplierPrice
- No null or empty SnappShopID

### 3. Stock Status
- InStock flag matches actual availability
- Recent fix: GooshiOnline stock detection

### 4. Column Mapping
Verify column indices match sheet layout:
```
A=0, B=1, C=2, ..., G=6, H=7, ...
```

## Debug Output Files
Located in service root directories:
- `qa_debug.txt` - Debug information
- `qa_run_output.txt` - Full run output
- `qa_matched.txt` - Matched products
- `calc_full_output.txt` - Calculator results

## Troubleshooting

### GoogleSheets API Errors
1. Check credentials file exists
2. Verify service account has sheet access
3. Check rate limiting (429 errors)
4. Review retry logic implementation

### Test Failures
1. Check fixture files are up-to-date
2. Verify appsettings.json configuration
3. Check database connection string
4. Review log files in `logs/` directory

### Data Mismatches
1. Compare debug output with GoogleSheets
2. Check timezone conversions
3. Verify column mappings
4. Check for stale cached data

## QA Configuration (appsettings.json)
```json
{
  "CrawlersQA": {
    "Enabled": true,
    "SpreadsheetId": "1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0",
    "SheetName": "CrawlersQA",
    "BatchingEnabled": true,
    "BatchSize": 100,
    "MinDelayBetweenWritesMs": 800,
    "FlushIntervalMs": 5000
  }
}
```
