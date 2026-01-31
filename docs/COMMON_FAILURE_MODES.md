# VWare Pricing Pipeline - Common Failure Modes

**Purpose:** Catalog of known failure modes with exact queries and fixes.

---

## Failure Mode Index

| Code | Name | Symptom | Severity |
|------|------|---------|----------|
| FM01 | NoProductBox Always-Skip | SUCCESS=0, NoProductBox>0 | CRITICAL |
| FM02 | FindSnappShopProduct Null | NoSnappProduct high | HIGH |
| FM03 | Color Mismatch | NoSupplierPrices high + color warnings | MEDIUM |
| FM04 | Warranty Mismatch | NoSupplierPrices high + warranty warnings | MEDIUM |
| FM05 | Low Supplier Coverage | OK+Price <5% in SupplierOfferPrices | HIGH |
| FM06 | FloorPrice Too High | FloorPriceHigh counter > 0 | LOW |
| FM07 | Stale Prices | Calculator runs with outdated supplier data | MEDIUM |

---

## FM01: NoProductBox Always-Skip

### Symptom
```
SUCCESS count: 0
NoProductBox (no BuyBox found): 36
```

### Root Cause
Bug in `Core.cs:1408-1417`: The `continue` statement is outside the `OnlyBoxMode` check, causing all items without BuyBox to be skipped regardless of settings.

### Verification Query
```sql
-- Check if BuyBox data exists
SELECT COUNT(*) as BoxCount,
       SUM(CASE WHEN IsInBox = 1 THEN 1 ELSE 0 END) as InBoxCount
FROM Products
WHERE CrawlerId = (SELECT Id FROM Crawlers WHERE Name = 'SnappShop')
  AND CreatedAt > DATEADD(day, -7, GETUTCDATE());
```

### Fix
Apply patch: `docs/patches/FIX_RC1_NoProductBox.patch`

### Post-Fix Verification
```
# After fix, should see:
SUCCESS count: >0
FloorPriceOnly mode: BuyBox missing, using floor price. (new log messages)
```

---

## FM02: FindSnappShopProduct Null

### Symptom
```
[WRN] FindSnappShopProduct returned null for Link=/product/snp-1769388504, Color=سفید, ProductNumber=1769388504, SnappShopProductsCount=5384
```

### Root Cause
ProductNumber in sheet is variant-level (e.g., 1769388504) but SnappShopProducts table stores parent-level ProductNumber. Link fuzzy matching also fails due to format differences.

### Verification Query
```sql
-- Check if ProductNumber exists as ParentProductId
SELECT UniqId, ProductNumber, ParentProductId, Link, Color
FROM SnappShopProducts
WHERE ProductNumber = 1769388504
   OR ParentProductId = '1769388504';
```

### Fix
Apply patch: `docs/patches/FIX_RC2_SnappShopUniqId.patch`

Key changes:
1. Use UniqId as primary lookup key
2. Add ParentProductId fallback
3. Add diagnostic logging for match type

### Post-Fix Verification
```
# After fix, should see:
- Fewer "FindSnappShopProduct returned null" warnings
- New log: "Matched by UniqId" or "Matched by ParentProductId"
```

---

## FM03: Color Mismatch

**Status: RESOLVED for new schema path (2026-01-31)**

### Symptom (old schema path only)
```
[WRN] GooshiOnline: No variants found for color 'سفید' on https://gooshi.online/apple-airpods-pro-2-2023. Available colors: خاکستری.
```

### Root Cause
1. Sheet specifies color "سفید" (white) but supplier only has "خاکستری" (gray)
2. Color alias dictionary missing this mapping
3. Product may be color-agnostic (e.g., AirPods are same regardless of "color")

### Resolution (New Schema)
Color matching was **removed entirely** from the new schema path in Calculator. The new schema matches only by VendorKey (shop + link), trusting the Google Sheet's user-approved cross-color mappings. This fix increased SUCCESS from 32 to 106.

### Old Schema Behavior (fallback)
Old schema path still uses color matching. If `ReadFromNewSchema` is disabled, this failure mode reappears.

### Verification Query
```sql
-- New schema: check offers per link (no color filtering)
SELECT Shop, Link, ColorRaw, Price, Status
FROM SupplierOffers
WHERE Status = 'OK' AND Price > 0
ORDER BY Link;

-- Old schema: color distribution by supplier
SELECT
    SupplierName,
    ColorKey,
    COUNT(*) as Count,
    SUM(CASE WHEN Status = 'OK' AND Price > 0 THEN 1 ELSE 0 END) as OKWithPrice
FROM SupplierOfferPrices
WHERE LastCrawledAtUtc >= DATEADD(day, -7, GETUTCDATE())
GROUP BY SupplierName, ColorKey
ORDER BY SupplierName, Count DESC;
```

---

## FM04: Warranty Mismatch

**Status: RESOLVED for new schema path (2026-01-31)**

### Symptom (old schema path only)
```
[WRN] Farnaa: No variants found for warranty '18' (months=18) on https://farnaa.com/product/43111/. Available warranties: 12.
```

### Root Cause
Sheet requests 18-month warranty but supplier only offers 12-month. In the new schema, all `WarrantyRaw` values are currently NULL.

### Resolution (New Schema)
When all `SupplierOffers` for a given link have `WarrantyRaw = NULL`, the warranty filter is bypassed entirely. This prevents rejecting all offers when warranty data isn't available. This fix increased SUCCESS from 0 to 32.

### Old Schema Behavior (fallback)
Old schema path still matches by `WarrantyMonths`. If `ReadFromNewSchema` is disabled, this failure mode reappears.

### Verification Query
```sql
-- New schema: check warranty distribution
SELECT WarrantyRaw, COUNT(*) as Count
FROM SupplierOffers
WHERE Status = 'OK' AND Price > 0
GROUP BY WarrantyRaw;

-- Old schema: warranty distribution by supplier
SELECT
    SupplierName,
    WarrantyMonths,
    COUNT(*) as Count
FROM SupplierOfferPrices
WHERE LastCrawledAtUtc >= DATEADD(day, -7, GETUTCDATE())
  AND Status = 'OK'
GROUP BY SupplierName, WarrantyMonths
ORDER BY SupplierName, WarrantyMonths;
```

---

## FM05: Low Supplier Coverage

### Symptom
Query 1 shows `OK + Price > 0` < 5% of total.

### Root Cause
Crawler producing too many failures:
- `NOT_FOUND: color-not-available`
- `NOT_FOUND: no-match-found`
- `PARSE_FAILED`
- `DUPLICATE_SKIPPED`

### Verification Query
```sql
SELECT
    Status,
    StatusDetail,
    COUNT(*) as Count,
    CAST(COUNT(*) * 100.0 / (SELECT COUNT(*) FROM SupplierOfferPrices WHERE LastCrawledAtUtc >= DATEADD(day, -7, GETUTCDATE())) as decimal(5,1)) as Pct
FROM SupplierOfferPrices
WHERE LastCrawledAtUtc >= DATEADD(day, -7, GETUTCDATE())
GROUP BY Status, StatusDetail
ORDER BY Count DESC;
```

### Fix
Depends on dominant StatusDetail:
- `color-not-available` → See FM03
- `no-match-found` → Check if supplier URL is correct in sheet
- `PARSE_FAILED` → Update shop parser for website changes
- `DUPLICATE_SKIPPED` → Expected, not a bug

---

## FM06: FloorPrice Too High

### Symptom
```
[INF] OnlyBoxMode: FloorPrice above BuyBox price. Cannot win box safely, skipping. Floor=19500000, BuyBox=18000000
```

### Root Cause
Floor price (minimum profitable price) exceeds current BuyBox price. Cannot compete profitably.

### Verification
This is expected business logic, not a bug. Items are correctly skipped because:
1. BuyPrice is too high
2. Margins are too tight
3. Competition is pricing below our floor

### No Fix Required
This is correct behavior. To reduce this counter:
- Negotiate better buy prices with suppliers
- Adjust pricing profiles for wider margins

---

## Diagnostic Summary Query

Run this to get a complete health check:

```sql
WITH Stats AS (
    SELECT
        COUNT(*) as Total,
        SUM(CASE WHEN Status = 'OK' THEN 1 ELSE 0 END) as OKCount,
        SUM(CASE WHEN Status = 'OK' AND Price > 0 THEN 1 ELSE 0 END) as OKWithPrice,
        SUM(CASE WHEN Status = 'NOT_FOUND' THEN 1 ELSE 0 END) as NotFound,
        SUM(CASE WHEN Status = 'DUPLICATE_SKIPPED' THEN 1 ELSE 0 END) as Duplicates,
        SUM(CASE WHEN Status = 'PARSE_FAILED' THEN 1 ELSE 0 END) as ParseFailed
    FROM SupplierOfferPrices
    WHERE LastCrawledAtUtc >= DATEADD(day, -7, GETUTCDATE())
)
SELECT
    Total,
    OKCount,
    OKWithPrice,
    CAST(OKWithPrice * 100.0 / NULLIF(Total, 0) as decimal(5,1)) as OKWithPricePct,
    NotFound,
    Duplicates,
    ParseFailed,
    CASE
        WHEN OKWithPrice * 100.0 / NULLIF(Total, 0) < 5 THEN 'CRITICAL: Low coverage'
        WHEN OKWithPrice * 100.0 / NULLIF(Total, 0) < 20 THEN 'WARNING: Below target'
        ELSE 'HEALTHY'
    END as HealthStatus
FROM Stats;
```

**Target:**
- `OKWithPricePct >= 20%` = Healthy
- `OKWithPricePct 5-20%` = Warning
- `OKWithPricePct < 5%` = Critical

---

## FM07: Stale Prices

**Status: MITIGATED by Auto-Trigger Crawler (2026-02-01)**

### Symptom
Calculator runs with supplier prices that are >30 minutes old, leading to outdated pricing decisions.

### Root Cause
Crawler service didn't run recently, or failed silently, leaving old `SupplierOffers` data.

### Resolution (Auto-Trigger Crawler)
Calculator now checks price freshness before each run via `CrawlerLauncher.ArePricesFreshAsync()`. If prices are stale, it automatically launches the Crawler service and waits for fresh data. If Crawler fails or times out (35 min), Calculator aborts the run.

- Feature flag: `CrawlerAutoTrigger:Enabled` in appsettings.json
- File: `Infrastructure/CrawlerLauncher.cs`

### Manual Verification
```
Check logs for:
- "Prices are fresh. Proceeding with calculations." (normal)
- "PRICES ARE STALE" + "Launching Crawler service automatically..." (auto-trigger)
- "Fresh prices available!" (Crawler completed)
- "ERROR: Crawler failed" (investigate Crawler logs)
```

---

*Last updated: 2026-02-01*
