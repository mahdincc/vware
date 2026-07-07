# TapsiShopQA Mode Runbook

**Version:** 1.0
**Date:** 2026-01-04
**Author:** VWare Team

---

## Overview

TapsiShopQA is a QA-only execution mode for `Viravin.TapsiShop.Service` that:
- Reads product inputs from a Google Sheet tab (`TapsiShopQA`)
- Computes target prices and stock using the same DB and pricing logic as the live service
- Writes computed outputs back to the **same row** (in-place update)
- **Does NOT call any Tapsi API endpoints** - this is strictly for QA/verification

---

## How to Run

```bash
# From the TapsiShop.Service directory
cd Client/Viravin.TapsiShop.Service

# Run in TapsiShopQA mode
dotnet run -- --mode=tapsishopqa

# Alternative formats also work:
dotnet run -- --mode tapsishopqa
dotnet run -- --mode=TapsiShopQA    # case-insensitive
```

---

## Prerequisites

### 1. Database Connection
The service needs access to the VWare database for:
- Supplier price lookups
- Product mapping resolution

Ensure `appsettings.json` has a valid connection string:
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=...;Database=VWareDB;..."
  }
}
```

### 2. Google Sheets Credentials
The service needs Google API credentials to read/write the sheet:
```json
{
  "TapsiShopQa": {
    "CredentialsPath": "path/to/vware-gsheet-integration-xxx.json"
  }
}
```

### 3. Spreadsheet Configuration
Default configuration:
- **SpreadsheetId:** `1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0`
- **SheetName:** `TapsiShopQA`

---

## Sheet Schema (V2)

The sheet uses a 52-column schema (A-AZ):

### Input Columns (A-V) - User Managed
| Column | Name | Description |
|--------|------|-------------|
| A | Enabled | TRUE/FALSE - whether to process this row |
| B | RowKey | Unique identifier for the row |
| C | PricingProfile | Pricing profile name (e.g., "mobile") |
| D | StockProfile | Stock profile name |
| E | Notes(User) | User notes |
| F | TapsiProductId | Tapsi product ID |
| G | TapsiSKU | Tapsi SKU (required if TapsiProductId empty) |
| H | HSIN | HSIN identifier |
| I | Title | Product title |
| J | Link | Product link |
| K | Status | Status field |
| L | Color | Color variant |
| M | WarrantyMonths | Warranty in months |
| N | VariantKey | Variant key |
| O | CommissionRate | Commission rate % (overrides profile) |
| P | DeliveryCostRial | Delivery cost in Rial |
| Q | MinMarginType | "Percent" or "Rial" |
| R | MinMarginValue | Minimum margin value |
| S | PriceFloorRial | Price floor constraint |
| T | PriceCeilRial | Price ceiling constraint |
| U | ForceSpecialPrice | TRUE/FALSE |
| V | SpecialPriceDeltaRial | Special price delta |

### Output Columns (W-AZ) - VWare Managed
| Column | Name | Description |
|--------|------|-------------|
| W | DbProductKey | Resolved DB product key |
| X | SupplierName | Selected supplier |
| Y | SupplierUrl | Supplier URL |
| Z | BuyPriceRial | Buy price in Rial |
| AA | BuyPriceAtUtc | Buy price timestamp |
| AB | CrawlAgeHours | Age of crawled data |
| AC | CrawlerSource | Crawler source |
| AD | SupplierScore | Supplier score |
| AE | DbFreshnessVerdict | Fresh/Stale/Unknown |
| AF | TargetBasePriceRial | Computed base price |
| AG | TargetFinalPriceRial | Computed final price |
| AH | TargetSpecialPriceRial | Computed special price |
| AI | FeeRial | Fee in Rial |
| AJ | NetPaymentRial | Net payment |
| AK | TargetStock | Target stock quantity |
| AL | MarginRial | Margin in Rial |
| AM | MarginPct | Margin percent |
| AN | RoundingRule | Rounding rule applied |
| AO | ConstraintsApplied | Constraints applied |
| AP | GuardVerdict | Allowed/Blocked |
| AQ | GuardReasonCodes | Reason codes if blocked |
| AR | Action | Update/Skip/Error |
| AS | ErrorFlag | Error flags |
| AT | Notes(VWare) | System notes |
| AU | RunId | Run identifier |
| AV | Mode | TapsiShopQA |
| AW | ComputedAtUtc | Computation timestamp |
| AX | ReferenceCode | Deterministic reference |
| AY | QaSinkStatus | Written/Failed |
| AZ | QaSinkMessage | Sink message |

---

## Configuration Options

In `appsettings.json`:

```json
{
  "TapsiShopQa": {
    "SpreadsheetId": "1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0",
    "SheetName": "TapsiShopQA",
    "CredentialsPath": "path/to/credentials.json",
    "EnforceSchema": true,
    "Enabled": true,
    "ReadBatchSize": 500,
    "WriteBatchSize": 50,
    "MaxCrawlAgeHours": 24,
    "DefaultStock": 2,
    "BlockedStock": 0,
    "RoundingStepRial": 10000,
    "FailOnFirstError": false,
    "LockFilePath": "Cache/Locks/TapsiShopQA.lock",
    "EnforceNoApiCalls": true
  }
}
```

### Key Options

| Option | Default | Description |
|--------|---------|-------------|
| `EnforceSchema` | true | Auto-create/validate headers on startup |
| `MaxCrawlAgeHours` | 24 | Max age before marking as "Stale" |
| `DefaultStock` | 2 | Stock for allowed rows |
| `BlockedStock` | 0 | Stock for blocked rows |
| `RoundingStepRial` | 10000 | Price rounding step |
| `EnforceNoApiCalls` | true | Fail if Tapsi API is called |

---

## Common Error Flags

| ErrorFlag | Meaning | Resolution |
|-----------|---------|------------|
| `MISSING_SKU` | TapsiSKU and TapsiProductId both empty | Add TapsiSKU or TapsiProductId |
| `VALIDATION_ERROR` | Input validation failed | Check input values |
| `PROCESSING_ERROR` | Exception during processing | Check logs |

---

## Common Guard Reason Codes

| GuardReasonCode | Meaning | Resolution |
|-----------------|---------|------------|
| `NO_DB_MAPPING` | Could not resolve DB product | Verify HSIN/SKU in DB |
| `NO_SUPPLIER_PRICE` | No supplier price in DB | Check crawler data |
| `STALE_PRICE` | Crawl data older than MaxCrawlAgeHours | Re-crawl supplier |
| `MARGIN_BELOW_MIN` | Computed margin below minimum | Adjust MinMarginValue or pricing |
| `PRICING_FAILED` | Pricing engine returned null | Check pricing configuration |

---

## Troubleshooting

### "Failed to acquire run lock"
Another instance is running. Check for:
- Other TapsiShopQA processes
- Stale lock file at `Cache/Locks/TapsiShopQA.lock`

To force release: Delete the lock file (only if sure no process is running).

### "Google Sheets service not initialized"
- Check `CredentialsPath` in config
- Verify credentials file exists and has correct permissions
- Ensure Google Sheets API is enabled in GCP project

### No rows being processed
- Verify `Enabled` column is `TRUE`
- Verify `RowKey` is not empty
- Verify either `TapsiSKU` or `TapsiProductId` is set

### Prices not matching expectations
- Check `RoundingStepRial` setting
- Verify pricing profile configuration
- Check `ConstraintsApplied` column for floor/ceiling adjustments

---

## Safety Features

1. **No API Calls:** `TapsiApiGuard` blocks all Tapsi API calls in QA mode
2. **Run Lock:** Prevents concurrent runs via file lock
3. **In-Place Updates:** Outputs overwrite same row, no duplicate rows
4. **Deterministic:** Same inputs produce same outputs

---

## Output Interpretation

After a run, check these columns:

1. **GuardVerdict (AP):** "Allowed" means pricing succeeded
2. **Action (AR):** "Update" = would update, "Skip" = blocked, "Error" = failed
3. **ErrorFlag (AS):** Check for specific errors
4. **GuardReasonCodes (AQ):** Why a row was blocked

---

## Example Run Output

```
[12:34:56 INF] TapsiShopQA mode starting.
[12:34:56 WRN] TapsiApiGuard: Mode set to QA
[12:34:57 INF] TapsiShopQA: Starting run QA-20260104123456-ABC123
[12:34:57 INF] TapsiShopQA: Read 50 rows from sheet
[12:34:57 INF] TapsiShopQA: 45 rows are enabled for processing
[12:34:59 INF] TapsiShopQA: Run QA-20260104123456-ABC123 completed.
               Total=50, Enabled=45, Processed=45,
               Allowed=40, Blocked=3, Errors=2, Written=50
```
