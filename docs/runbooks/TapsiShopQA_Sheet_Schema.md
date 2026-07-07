# TapsiShopQA Google Sheet Schema

## Overview

This document describes the schema for the TapsiShopQA Google Sheet tab, which mirrors the SnappShopQA pattern from VWare.Calculator.Service.

**Target Sheet:** https://docs.google.com/spreadsheets/d/1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0/edit?gid=1659926833

**Tab Name:** `TapsiShopQA`

## Column Schema (A-Z)

| Column | Name | Type | Description |
|--------|------|------|-------------|
| A | RunId | string | Unique identifier for the run (format: `tapsi-{timestamp}-{guid}`) |
| B | TimestampUtc | datetime | UTC timestamp when row was processed (ISO format) |
| C | TimestampLocal | datetime | Tehran local time (UTC+3:30) |
| D | SKU | string | TapsiShop marketplace SKU (primary identifier) |
| E | HSIN | string | TapsiShop internal product identifier (optional) |
| F | SupplierName | string | Selected supplier name (e.g., "Mobile140", "TechnoLife") |
| G | SupplierPriceToman | decimal | Supplier purchase price in Toman |
| H | SupplierPriceRial | decimal | Supplier purchase price in Rial (G × 10) |
| I | CrawledAt | datetime | When the supplier price was crawled |
| J | TargetOriginalPrice | long | Computed target original price in Rial |
| K | TargetSpecialPrice | long | Computed target special/final price in Rial |
| L | TargetStock | int | Target stock quantity |
| M | GuardVerdict | enum | "Allowed" or "Blocked" |
| N | GuardReason | string | Reason codes for guard decision |
| O | DiffDetected | int | 1 if price/stock differs from remote, 0 otherwise |
| P | RemoteOriginalPrice | decimal | Current price on TapsiShop before update |
| Q | RemoteSpecialPrice | decimal | Current special price on TapsiShop |
| R | RemoteStock | int | Current stock on TapsiShop |
| S | ReferenceCode | string | Idempotent API request reference code |
| T | ApiResult | enum | "Success", "Failed", "DryRun", "Skipped" |
| U | ApiMessage | string | API response message or error details |
| V | RetryCount | int | Number of retry attempts for this request |
| W | TokenRefreshed | int | 1 if token was refreshed during request, 0 otherwise |
| X | CategoryKey | string | Category key used for pricing (e.g., "mobile") |
| Y | AchievedMarginPercent | decimal | Actual margin achieved after pricing calculation |
| Z | ErrorFlag | string | Error/warning flags separated by "|" |

## Error Flag Codes

| Code | Description |
|------|-------------|
| `NO_SUPPLIER` | No supplier price available |
| `STALE_PRICE` | Supplier price is stale (>30 minutes old) |
| `BELOW_MIN_MARGIN` | Calculated margin below minimum threshold |
| `ABOVE_MAX_MARGIN` | Calculated margin above maximum threshold |
| `NEGATIVE_PROFIT` | Calculation resulted in negative profit |
| `INVALID_FEE_CONFIG` | Fee configuration invalid (total >= 100%) |
| `MASSIVE_STOCK_CLEAR` | Blocked: Would clear >50% of stock |
| `API_ERROR` | API call failed |
| `RATE_LIMITED` | Hit API rate limit |
| `UNAUTHORIZED` | Token refresh required or failed |

## Guard Verdicts

| Verdict | Description |
|---------|-------------|
| `Allowed` | Update is permitted to proceed |
| `Blocked` | Update blocked by safety guard |

## API Result States

| State | Description |
|-------|-------------|
| `Success` | API call completed successfully |
| `Failed` | API call failed after retries |
| `DryRun` | Dry run mode - no actual API call made |
| `Skipped` | Item skipped (no price, blocked by guard, etc.) |

## Run Modes

The QA sink is used in the following modes:

1. **QA Mode** - No outbound API calls, full sheet logging
2. **Verify Mode** - GET-only, drift detection, sheet logging
3. **Live Mode** - Full updates with diff-only push and sheet logging

## Sample Row

```
| A | B | C | D | E | F | G | H | I | J | K | L | M | N | O | P | Q | R | S | T | U | V | W | X | Y | Z |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| tapsi-20240115-abc123 | 2024-01-15 10:30:00 | 2024-01-15 14:00:00 | SKU-123 | HSIN-456 | Mobile140 | 1000000 | 10000000 | 2024-01-15 10:25:00 | 12000000 | 11500000 | 5 | Allowed | | 1 | 11000000 | 10500000 | 5 | ref-001 | Success | OK | 0 | 0 | mobile | 7.50 | |
```

## Configuration

Add to `appsettings.json`:

```json
{
  "TapsiQaSheet": {
    "SpreadsheetId": "1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0",
    "SheetName": "TapsiShopQA",
    "CredentialsPath": "path/to/google-credentials.json",
    "Enabled": true,
    "BatchSize": 100
  }
}
```

## Migration Notes

- Schema is append-only: new columns must be added at the end (after Z)
- Never reorder existing columns
- Column names must match exactly for consistency with SnappShopQA
- First row contains headers (written by `EnsureHeadersAsync()`)

## Related Files

- `Viravin.TapsiShop.Service/Core/Qa/TapsiQaRow.cs` - Row model
- `Viravin.TapsiShop.Service/Core/Qa/ITapsiQaSink.cs` - Sink interface
- `Viravin.TapsiShop.Service/Core/Qa/TapsiGoogleSheetsQaSink.cs` - Implementation
- `Viravin.TapsiShop.Service/Options/TapsiQaSheetOptions.cs` - Configuration
