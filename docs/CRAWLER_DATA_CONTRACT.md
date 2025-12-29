# Crawler Data Contract

## Overview

The VWare.Crawler.Service reads supplier URLs from the Robot Data Model Google Sheet, crawls supplier websites, and persists price data to `dbo.SupplierOfferPrices`.

---

## Input Source

| Field | Source |
|-------|--------|
| Supplier URLs | Robot Data Model sheet columns (e.g., "21-Mobile140 Links") |
| Color | Sheet column adjacent to link (or SnappShop color as fallback) |
| Warranty | SnappShop warranty column, converted to months |
| PartNumber | Optional, from sheet if available |

---

## Output: SupplierOfferPrices Table

### Schema

| Column | Type | Description |
|--------|------|-------------|
| Id | GUID | Auto-generated |
| SupplierName | nvarchar | Shop enum name (e.g., "Mobile140", "Zitro") |
| SupplierUrl | nvarchar | Normalized supplier product URL |
| ColorKey | nvarchar | Normalized color (via ColorKeyNormalizer) |
| WarrantyMonths | int? | Extracted warranty months |
| Price | decimal? | Supplier price (NULL if not found) |
| Currency | nvarchar? | Currency code (e.g., "IRR") |
| LastCrawledAtUtc | datetime2 | UTC timestamp of crawl |
| Status | nvarchar | Status code (see below) |
| StatusDetail | nvarchar? | Error detail message |
| EvidenceHash | nvarchar? | SHA256 of raw HTML (NULL for non-crawled) |

### Canonical Key

`(SupplierName, SupplierUrl, ColorKey, WarrantyMonths)` - case-insensitive MERGE

---

## Status Codes

| Status | Meaning | Price | EvidenceHash |
|--------|---------|-------|--------------|
| `OK` | Valid price found with matching variant | Set | Set |
| `NOT_FOUND` | No matching color/warranty variant | NULL | NULL |
| `DUPLICATE_SKIPPED` | Same attempt seen earlier in run | Inherited | Inherited |
| `OUT_OF_STOCK` | Products exist but unavailable | NULL | Set |
| `PARSE_FAILED` | HTML parsing error | NULL | May be set |
| `NOT_SUPPORTED` | Shop not configured | NULL | NULL |
| `HTTP_xxx` | HTTP error (e.g., HTTP_429, HTTP_403) | NULL | NULL |
| `TIMEOUT` | Request timeout | NULL | NULL |
| `BLOCKED` | Request blocked (CAPTCHA) | NULL | NULL |
| `NETWORK` | DNS/connection error | NULL | NULL |

---

## Usable Price Criteria

For Calculator to use a row, it must satisfy:
```sql
Status = 'OK' AND Price IS NOT NULL AND Price > 0
```

---

## EvidenceHash Policy

- **Purpose**: Deduplication and change detection
- **Computed from**: SHA256 of raw HTML response
- **When NULL**: Non-crawled attempts (duplicates, unsupported, errors)
- **Not a bug**: NULL EvidenceHash is expected for most rows

---

## QA Output Columns (Crawler QA Sheet)

| Column | Description |
|--------|-------------|
| Outcome | Success/Failed/Skipped |
| HttpStatus | HTTP response code |
| ErrorCode | Error classification |
| PriceRaw | Extracted price value |
| DbWrite | Whether row was persisted |
| EvidenceHash (UrlHash) | First 8 chars of SHA256 |

---

## Consistency Guarantees

1. Every crawl attempt produces exactly one row in SupplierOfferPrices
2. Status reflects the final outcome of the attempt
3. Price is only set for `Status='OK'`
4. EvidenceHash is only set when raw HTML was successfully fetched

---

## Known Behaviors

### DUPLICATE_SKIPPED Dominance
When the Robot sheet has multiple rows referencing the same (Shop, URL, Color), only the first is crawled. Subsequent rows get `DUPLICATE_SKIPPED` status with inherited price/EvidenceHash from the canonical attempt.

### Color Matching Strictness
When `preferExactColor=true` (default for most shops), the crawler requires exact color match. Fuzzy matching only happens when exact match fails AND `preferExactColor=false`.

This causes many `NOT_FOUND: color-not-available` when sheet color doesn't exactly match supplier's color name.
