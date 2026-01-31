# VWare Schema Migration - Phase 4 Validation Task

## Context
Read these files first:
- `docs/SCHEMA_MIGRATION_PROMPT.md` - Full implementation guide
- `docs/SCHEMA_REDESIGN.md` - Quick overview
- `docs/ARCHITECTURE_DIAGRAM.txt` - Visual reference

## Current Status
- Phase 1-3: ✅ Complete
- Phase 4: ✅ Complete (validated 2026-01-31, 106 SUCCESS)
- Post-Phase 4: ✅ Smart features (2026-02-01) - Auto-trigger Crawler, Smart Inventory Reset, Success Tracking
- Crawler: `EnableNewSchemaPersistence: true`
- Calculator: `ReadFromNewSchema: true`

## Your Task
Run the Crawler service to populate the new schema tables, then validate data parity.

### Step 1: Run Crawler
```bash
cd Client/VWare.Crawler.Service
dotnet run -- --source Live --shop Farnaa --max 50
```

### Step 2: Run Validation SQL
Connect to VWareCrawlerDB and execute:
```sql
-- Check new tables populated
SELECT 
    (SELECT COUNT(*) FROM VWareProducts) AS Products,
    (SELECT COUNT(*) FROM VWareProductVariants) AS Variants,
    (SELECT COUNT(*) FROM SupplierOffers) AS Offers,
    (SELECT COUNT(*) FROM SupplierPriceEvents) AS Events;

-- Compare prices between schemas (Link not SupplierUrl!)
SELECT 
    so.Link,
    so.Price AS NewPrice,
    sop.Price AS OldPrice,
    CASE WHEN so.Price = sop.Price THEN 'Match' ELSE 'MISMATCH' END AS Status
FROM SupplierOffers so
JOIN SupplierOfferPrices sop ON so.Link = sop.SupplierUrl
WHERE so.Status = 'OK' AND sop.Status = 'OK';
```

### Step 3: Report Results
- How many rows in each new table?
- Any MISMATCH between old and new prices?
- Any errors in crawler logs?

### Step 4: If Validation Passes
Run Calculator in QA mode to verify it reads correctly:
```bash
cd Client/VWare.Calculator.Service
dotnet run -- --qa-mode
```

## Important Column Names (Don't use wrong names!)
- `SupplierOffers.Link` (NOT SupplierUrl)
- `SupplierOffers.Price` (NOT CurrentPrice)
- `SupplierOffers.Shop` is int enum (NOT string)
- `SupplierOffers.VWareProductVariantId` (FK to variant)

## Rollback if needed
```json
// Crawler: { "FeatureFlags": { "EnableNewSchemaPersistence": false } }
// Calculator: { "FeatureFlags": { "ReadFromNewSchema": false } }
```
