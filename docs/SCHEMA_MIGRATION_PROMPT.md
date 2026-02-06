# VWare Database Schema Redesign - Implementation Prompt

## Mission Statement

VWare database schema redesign for scalability from 2,000 to 200,000+ product variants. **All phases complete. Production-validated with 106 SUCCESS.**

---

## Project Status

| Phase | Description | Status |
|-------|-------------|--------|
| **1** | Schema Creation | Done |
| **2** | Parallel Write | Done |
| **3** | Calculator Migration | Done |
| **4** | Data Validation & Fixes | Done |
| **5** | Cleanup | After 1 week monitoring |

---

## Phase 4 Validation Summary

### Test Run Results:
- **Crawler:** Dual-write to old + new schema, all shops
- **New tables populated:** VWareProducts, VWareProductVariants, SupplierOffers, SupplierPriceEvents, CrawlAttempts
- **Price parity:** Confirmed (new schema prices match old schema)
- **Calculator LIVE mode:** 106 SUCCESS (89% improvement over old schema's 56)

### Bugs Fixed:
1. **DUPLICATE_SKIPPED overwrite** - `SupplierOfferPersisterV2.cs` was overwriting OK offers with DUPLICATE_SKIPPED status. Fixed with early return guard.
2. **Warranty filter bypass** - All SupplierOffers had NULL WarrantyRaw, causing all offers to be rejected. Fixed: skip warranty filter when all offers have NULL warranty.
3. **Color filter removal** - Color matching rejected valid cross-color mappings approved by users in Google Sheet. Fixed: removed color matching entirely from new schema path, match by VendorKey only.
4. **Inventory reset throttling** - SnappShop API 429 rate limiting during 109-batch inventory reset. Fixed: 3s delay between batches, 5 retries.

---

## Current State

### Feature Flags (Both Enabled):
```json
// VWare.Crawler.Service/appsettings.json
{ "FeatureFlags": { "EnableNewSchemaPersistence": true } }

// VWare.Calculator.Service/appsettings.json
{ "FeatureFlags": { "ReadFromNewSchema": true } }
```

### Data Flow:
```
Crawler -> Writes to BOTH schemas (old + new)
Calculator -> Reads from NEW schema (SupplierOffers via SupplierOfferReader)
           -> No color filter, warranty bypass for NULL values
           -> Falls back to old schema when feature flag disabled
```

---

## Remaining Tasks

### After Monitoring: Phase 5 Cleanup
1. Remove dual-write from Crawler (delete NewSchemaPersister calls)
2. Remove old read path from Calculator (delete GetPriceListFromCrawlerDBAsync)
3. Archive legacy tables (SupplierOfferPrices)
4. Remove feature flags

---

## Key Files

### Phase 2 (Crawler):
```
VWare.Crawler.Service/
  Configuration/FeatureFlags.cs
  Sinks/VariantResolver.cs
  Sinks/SupplierOfferPersisterV2.cs (bug fixed)
  Sinks/CrawlAttemptWriter.cs
  Sinks/NewSchemaPersister.cs
```

### Phase 3-4 (Calculator):
```
VWare.Calculator.Service/
  Configuration/CalculatorFeatureFlags.cs
  Infrastructure/SupplierOfferDto.cs        (new)
  Infrastructure/SupplierOfferReader.cs     (new)
  Infrastructure/CalculatorRunTracker.cs    (new)
  Infrastructure/Price.cs                   (modified - dual-path, no color filter)
  Infrastructure/Core.cs                    (modified - inventory reset throttling)
```

---

## Schema Reference

### New Schema Tables:

| Table | Purpose |
|-------|---------|
| VWareProducts | Canonical product catalog |
| VWareProductVariants | Color/warranty variants per product |
| SupplierOffers | Current supplier prices (replaces SupplierOfferPrices) |
| SupplierPriceEvents | Price change history |
| CrawlAttempts | Crawl attempt audit trail |
| MarketplaceListings | Marketplace product listings |
| MarketplaceListingVariantMap | Listing-to-variant mappings |
| PurchasePriceSnapshots | Calculator price decisions |

### SupplierOffers Key Columns:
| Column | Type | Notes |
|--------|------|-------|
| Link | nvarchar | Supplier URL |
| Price | decimal | Current price |
| Shop | int | Enum value |
| Status | nvarchar | 'OK', 'NOT_FOUND', etc. |
| ColorRaw | nvarchar | Raw color from supplier (not used for matching) |
| WarrantyRaw | nvarchar | Raw warranty text (bypass if all NULL) |
| VWareProductVariantId | Guid | FK to variant |

### Validation SQL:
```sql
-- Check new tables
SELECT
    (SELECT COUNT(*) FROM VWareProducts) AS Products,
    (SELECT COUNT(*) FROM VWareProductVariants) AS Variants,
    (SELECT COUNT(*) FROM SupplierOffers WHERE Status = 'OK' AND Price > 0) AS OKOffers;

-- Compare prices between schemas
SELECT so.Link, so.Price AS NewSchema, sop.Price AS OldSchema
FROM SupplierOffers so
JOIN SupplierOfferPrices sop ON so.Link = sop.SupplierUrl
WHERE so.Status = 'OK' AND sop.Status = 'OK';
```

---

## Rollback

```json
// Crawler: stop new schema writes
{ "FeatureFlags": { "EnableNewSchemaPersistence": false } }

// Calculator: revert to old schema reads
{ "FeatureFlags": { "ReadFromNewSchema": false } }
```

Both instant, no data loss.
