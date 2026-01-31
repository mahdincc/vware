# VWare Schema Redesign - Overview

## Current Status: Phase 4 Complete + Smart Features Active

**Last Updated:** 2026-02-01
**Validation:** 106 SUCCESS in LIVE mode (up from 56 with old schema)
**New (2026-02-01):** Auto-trigger Crawler, Smart Inventory Reset, Success Tracking

---

## Goal

Redesign VWare database to support **200,000+ product variants** with:
- Unified product catalog (Single Source of Truth)
- Event-sourced price history
- Hot/Cold data separation
- No raw HTML storage

---

## Migration Progress

| Phase | Description | Status |
|-------|-------------|--------|
| **1** | Schema Creation | Done |
| **2** | Parallel Write (Crawler) | Done |
| **3** | Calculator Migration | Done |
| **4** | Data Validation & Fixes | Done |
| **5** | Cleanup | After monitoring |

---

## Phase 4 Final Results (2026-01-31)

### Calculator Performance:
| Metric | Old Schema | New Schema |
|--------|-----------|------------|
| SUCCESS count | 56 | **106** |
| Improvement | baseline | **+89%** |
| LIVE mode | working | **working** |

### Fixes Applied During Validation:

**1. Warranty Filter Bypass**
- Problem: All `SupplierOffers` had `WarrantyRaw = NULL`, so warranty matching rejected everything
- Fix: When all offers have NULL warranty, skip warranty filtering entirely
- Result: 0 SUCCESS -> 32 SUCCESS

**2. Color Filter Removal**
- Problem: Color matching rejected valid cross-color mappings that users had approved in Google Sheet (e.g., SnappShop product 'blue-dark' getting price from supplier with color 'navy')
- Fix: Removed color matching entirely from new schema path. Match only by VendorKey (shop + link). Trust the Google Sheet cross-color mappings.
- Result: 32 SUCCESS -> 106 SUCCESS

**3. Inventory Reset Throttling**
- Problem: SnappShop API returned 429 rate limit errors during inventory reset (109 batches of 50 products)
- Fix: Increased `delayBetweenBatchesMs` from 1000 to 3000, `maxRetries` from 3 to 5
- Result: All 109 batches complete successfully (~7 min total)

### Data in New Schema:
```sql
SELECT
    (SELECT COUNT(*) FROM VWareProducts) AS Products,
    (SELECT COUNT(*) FROM VWareProductVariants) AS Variants,
    (SELECT COUNT(*) FROM SupplierOffers WHERE Status = 'OK' AND Price > 0) AS OKOffers;
```

---

## Current Configuration

```json
// Crawler - dual-writes enabled
{ "FeatureFlags": { "EnableNewSchemaPersistence": true } }

// Calculator - reads from new schema
{ "FeatureFlags": { "ReadFromNewSchema": true } }
```

### Calculator New Schema Path (Price.cs):
- Reads from `SupplierOffers` via `SupplierOfferReader.cs`
- Matches by VendorKey (shop + link) only - **no color filtering**
- Warranty filtering: bypassed when all offers have NULL WarrantyRaw
- Falls back to old schema path when `ReadFromNewSchema: false`

---

## Key Files (Schema Migration)

### Phase 2 (Crawler):
```
VWare.Crawler.Service/
  Configuration/FeatureFlags.cs
  Sinks/VariantResolver.cs
  Sinks/SupplierOfferPersisterV2.cs
  Sinks/CrawlAttemptWriter.cs
  Sinks/NewSchemaPersister.cs
```

### Phase 3-4 (Calculator):
```
VWare.Calculator.Service/
  Configuration/CalculatorFeatureFlags.cs
  Infrastructure/SupplierOfferDto.cs        (new - DTO for new schema)
  Infrastructure/SupplierOfferReader.cs     (new - reads SupplierOffers)
  Infrastructure/CalculatorRunTracker.cs    (new - run tracking)
  Infrastructure/Price.cs                   (modified - dual-path)
  Infrastructure/Core.cs                    (modified - throttling fix, smart reset, auto-trigger)
```

### Smart Features (2026-02-01):
```
Domains/
  Domains/CalculatorSuccessTracking.cs      (new - tracking entity)
  Persistence/Configurations/CalculatorSuccessTrackingConfiguration.cs (new)

VWare.Calculator.Service/
  Infrastructure/SuccessTracker.cs          (new - DB tracking service)
  Infrastructure/CrawlerLauncher.cs         (new - auto-trigger Crawler)
  Infrastructure/SmartInventoryResetter.cs  (new - incremental reset)
```

---

## Post-Phase 4 Improvements (2026-02-01)

### Auto-Trigger Crawler
Calculator checks if supplier prices are fresh before each run. If stale (>30 min), it auto-launches Crawler and waits (35 min timeout). Config: `CrawlerAutoTrigger:Enabled`.

### Smart Inventory Reset
First run: full reset (5428 products, ~7 min). Subsequent runs: only reset products that lost prices (typically 0, <1 sec). Config: `SmartInventoryReset:Enabled`. Uses `CalculatorSuccessTracking` DB table.

### Success Tracking
`CalculatorSuccessTracking` table stores which products were priced (SnappShopProductId, LastPrice, LastSupplierKey). Updated after each run via upsert. Stale records removed for products that lost prices.

---

## Next Steps

1. Monitor production for 1 week
2. Phase 5: Remove dual-write, archive old tables, remove feature flags

---

## Rollback

```json
// Stop new schema writes
{ "FeatureFlags": { "EnableNewSchemaPersistence": false } }

// Revert to old schema reads
{ "FeatureFlags": { "ReadFromNewSchema": false } }
```

Both instant, no data loss.

---

## Related Documents

- `SCHEMA_MIGRATION_PROMPT.md` - Full implementation guide
- `CALCULATOR_DATA_CONTRACT.md` - Calculator input/output contract
- `CALCULATOR_READ_PATTERNS.md` - Reference query patterns for new schema
