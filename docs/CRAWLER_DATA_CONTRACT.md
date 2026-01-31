# Crawler Data Contract

## Overview

The VWare.Crawler.Service reads supplier URLs from the Robot Data Model Google Sheet, crawls supplier websites, and persists price data. Currently operates in **dual-write mode**: writes to both old schema (`SupplierOfferPrices`) and new schema (`SupplierOffers`).

---

## Input Source

| Field | Source |
|-------|--------|
| Supplier URLs | Robot Data Model sheet columns (e.g., "21-Mobile140 Links") |
| Color | Sheet column adjacent to link (or SnappShop color as fallback) |
| Warranty | SnappShop warranty column, converted to months |
| PartNumber | Optional, from sheet if available |

---

## Output: Dual-Write Mode

### Old Schema: SupplierOfferPrices Table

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

**Canonical Key:** `(SupplierName, SupplierUrl, ColorKey, WarrantyMonths)` - case-insensitive MERGE

### New Schema: SupplierOffers Table

| Column | Type | Description |
|--------|------|-------------|
| Id | GUID | Auto-generated |
| Link | nvarchar | Supplier product URL |
| Shop | int | Shop enum value |
| Price | decimal? | Supplier price |
| Status | nvarchar | Status code |
| ColorRaw | nvarchar | Raw color from supplier (preserved, not normalized) |
| WarrantyRaw | nvarchar | Raw warranty text (preserved) |
| Seller | nvarchar? | Seller name |
| VWareProductVariantId | GUID | FK to VWareProductVariants |
| VendorKey | nvarchar? | Vendor identifier |
| InsertDateTime | datetime2 | When record was created |
| LastCrawledAtUtc | datetime2 | UTC timestamp of crawl |
| CrawlerRunId | GUID? | FK to CrawlerRuns |

**Key difference:** New schema preserves raw color/warranty text and links to canonical product variants instead of using normalized color + warranty as composite key.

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
-- Old schema
SELECT * FROM SupplierOfferPrices WHERE Status = 'OK' AND Price IS NOT NULL AND Price > 0

-- New schema
SELECT * FROM SupplierOffers WHERE Status = 'OK' AND Price IS NOT NULL AND Price > 0
```

---

## EvidenceHash Policy

- **Purpose**: Deduplication and change detection
- **Computed from**: SHA256 of raw HTML response
- **When NULL**: Non-crawled attempts (duplicates, unsupported, errors)
- **Not a bug**: NULL EvidenceHash is expected for most rows

---

## Dual-Write Implementation

The Crawler writes to both schemas simultaneously when `FeatureFlags.EnableNewSchemaPersistence` is true:

```
Crawl Result
    |
    +---> SupplierOfferPricePersister.UpsertAsync() --> SupplierOfferPrices (old)
    |
    +---> NewSchemaPersister --> VariantResolver --> SupplierOfferPersisterV2 --> SupplierOffers (new)
                                                     |
                                                     +--> CrawlAttemptWriter --> CrawlAttempts
                                                     +--> SupplierPriceEvents (on price change)
```

**Phase 5 plan:** Remove old schema writes once new schema is validated in production.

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

1. Every crawl attempt produces exactly one row in SupplierOfferPrices (and one in SupplierOffers when dual-write enabled)
2. Status reflects the final outcome of the attempt
3. Price is only set for `Status='OK'`
4. EvidenceHash is only set when raw HTML was successfully fetched

---

## Known Behaviors

### DUPLICATE_SKIPPED Dominance
When the Robot sheet has multiple rows referencing the same (Shop, URL, Color), only the first is crawled. Subsequent rows get `DUPLICATE_SKIPPED` status with inherited price/EvidenceHash from the canonical attempt.

### Color Handling
- **Old schema:** Colors are normalized via ColorKeyNormalizer and stored as `ColorKey`
- **New schema:** Colors are stored as raw text in `ColorRaw`, preserving the original supplier color name

### Warranty Handling
- **Old schema:** Warranty is parsed to months and stored as `WarrantyMonths`
- **New schema:** Warranty is stored as raw text in `WarrantyRaw`

*Last updated: 2026-01-31*
