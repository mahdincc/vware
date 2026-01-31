# How to Debug VWare Pricing Runs

**Purpose:** Quick reference for diagnosing Calculator/Crawler pipeline failures.

---

## 1. Quick Diagnostics Checklist

### Step 1: Check Calculator Summary Log

After running the calculator, look for the `=== CALCULATOR RUN SUMMARY ===` section:

```
[WRN] VWare.Calculator.Service.Infrastructure.Core.RunCalculatorAsync(): === CALCULATOR RUN SUMMARY ===
[WRN] Total items processed: 2307
[WRN] Skip reasons breakdown:
[WRN]   - NoPriceList (no supplier data): 0           ← Sheet has supplier links
[WRN]   - EmptyLink: 0                                ← Sheet has SnappShop links
[WRN]   - NoSupplierPrices (no buy price > 0): 2271   ← INVESTIGATE THIS
[WRN]   - NoEngine (engine returned null): 0
[WRN]   - NoProductBox (no BuyBox found): 36          ← INVESTIGATE THIS (if high)
[WRN]   - FloorPriceHigh (floor > buybox): 0
[WRN]   - ZeroPrice (mainPrice <= 0): 0
[WRN]   - NoSnappProduct (can't find product): 0
[WRN] SUCCESS count: 50                               ← TARGET: > 0
```

### Step 2: Identify Dominant Skip Reason

| Skip Reason | Root Cause | Action |
|-------------|------------|--------|
| `NoSupplierPrices` high | SupplierOfferPrices has low OK+Price coverage | Run Query 1 below |
| `NoProductBox` high | BuyBox missing (but might have BuyPrice) | Check `OnlyBoxMode` setting or apply FIX RC1 |
| `NoSnappProduct` high | FindSnappShopProduct returning null | Run Query 3 below |
| `FloorPriceHigh` high | Floor price exceeds BuyBox price | Check pricing profile margins |

---

## 2. SQL Verification Queries

### Query 1: SupplierOfferPrices Health Check

```sql
-- Run this to understand supplier price coverage
SELECT
    'Total' as Metric, COUNT(*) as Count, NULL as Pct
FROM SupplierOfferPrices
WHERE LastCrawledAtUtc >= DATEADD(day, -7, GETUTCDATE())
UNION ALL
SELECT
    'WithPrice (Price > 0)',
    COUNT(*),
    CAST(COUNT(*) * 100.0 / NULLIF((SELECT COUNT(*) FROM SupplierOfferPrices WHERE LastCrawledAtUtc >= DATEADD(day, -7, GETUTCDATE())), 0) as decimal(5,1))
FROM SupplierOfferPrices
WHERE LastCrawledAtUtc >= DATEADD(day, -7, GETUTCDATE()) AND Price > 0
UNION ALL
SELECT
    'Status=OK',
    COUNT(*),
    CAST(COUNT(*) * 100.0 / NULLIF((SELECT COUNT(*) FROM SupplierOfferPrices WHERE LastCrawledAtUtc >= DATEADD(day, -7, GETUTCDATE())), 0) as decimal(5,1))
FROM SupplierOfferPrices
WHERE LastCrawledAtUtc >= DATEADD(day, -7, GETUTCDATE()) AND Status = 'OK'
UNION ALL
SELECT
    'OK + Price > 0',
    COUNT(*),
    CAST(COUNT(*) * 100.0 / NULLIF((SELECT COUNT(*) FROM SupplierOfferPrices WHERE LastCrawledAtUtc >= DATEADD(day, -7, GETUTCDATE())), 0) as decimal(5,1))
FROM SupplierOfferPrices
WHERE LastCrawledAtUtc >= DATEADD(day, -7, GETUTCDATE()) AND Status = 'OK' AND Price > 0;
```

**Healthy Result:**
- `OK + Price > 0` should be >5% of Total
- If <5%, investigate Query 2

### Query 2: Status/StatusDetail Breakdown by Supplier

```sql
SELECT
    SupplierName,
    Status,
    COALESCE(StatusDetail, '(null)') as StatusDetail,
    COUNT(*) as Count,
    SUM(CASE WHEN Price > 0 THEN 1 ELSE 0 END) as WithPrice
FROM SupplierOfferPrices
WHERE LastCrawledAtUtc >= DATEADD(day, -7, GETUTCDATE())
GROUP BY SupplierName, Status, StatusDetail
ORDER BY SupplierName, Count DESC;
```

**Interpretation:**
- `Status='NOT_FOUND'` + `StatusDetail='color-not-available'` → Color mismatch
- `Status='NOT_FOUND'` + `StatusDetail='no-match-found'` → Product not found on supplier site
- `Status='DUPLICATE_SKIPPED'` → Expected for duplicate sheet rows
- `Status='PARSE_FAILED'` → Crawler HTML parsing issue

### Query 3: SnappShopProducts Lookup Check

```sql
-- Check if ProductNumbers from failed lookups exist in DB
-- Replace the numbers with actual values from logs
DECLARE @ProductNumbers TABLE (num bigint);
INSERT INTO @ProductNumbers VALUES
    (1769388504), (1829849320), (1993060032), (431858125), (664598336);

SELECT
    'ByProductNumber' as MatchType,
    p.ProductNumber,
    p.ParentProductId,
    p.UniqId,
    p.Link,
    p.Color
FROM SnappShopProducts p
WHERE p.ProductNumber IN (SELECT num FROM @ProductNumbers)

UNION ALL

SELECT
    'ByParentProductId',
    p.ProductNumber,
    p.ParentProductId,
    p.UniqId,
    p.Link,
    p.Color
FROM SnappShopProducts p
WHERE p.ParentProductId IN (SELECT CAST(num as nvarchar(50)) FROM @ProductNumbers);
```

**If results are empty:** The ProductNumber from the sheet doesn't exist in SnappShopProducts.
**Action:** Check if UniqId is available in the sheet and use it for lookup.

### Query 4: Sample Trace for Specific Supplier URL

```sql
-- Trace full path for a specific supplier URL
DECLARE @SupplierUrl nvarchar(500) = 'https://gooshi.online/apple-airpods-pro-2-2023';

SELECT
    'CrawlerPage' as Layer,
    cp.SourceShop,
    cp.SourceUrl,
    cp.CapturedAtUtc,
    NULL as Color,
    NULL as Price,
    NULL as Status
FROM CrawlerPages cp
WHERE cp.SourceUrl = @SupplierUrl

UNION ALL

SELECT
    'NormalizedItem',
    cni.SourceShop,
    cni.SourceUrl,
    NULL,
    cni.Color,
    CAST(cni.Price as nvarchar(50)),
    NULL
FROM CrawlerNormalizedItems cni
WHERE cni.SourceUrl = @SupplierUrl

UNION ALL

SELECT
    'SupplierOfferPrice',
    sop.SupplierName,
    sop.SupplierUrl,
    sop.LastCrawledAtUtc,
    sop.ColorKey,
    CAST(sop.Price as nvarchar(50)),
    sop.Status + ': ' + COALESCE(sop.StatusDetail, '')
FROM SupplierOfferPrices sop
WHERE sop.SupplierUrl = @SupplierUrl;
```

---

## 3. Common Failure Patterns

### Pattern A: High NoSupplierPrices + Low OK Count

**Symptoms:**
- `NoSupplierPrices: 2000+`
- Query 1 shows `OK + Price > 0` < 5%

**Root Causes:**
1. **Color mismatch** - Sheet color doesn't match supplier colors
2. **Warranty mismatch** - Sheet warranty doesn't match supplier offerings
3. **Crawler parsing failures** - Supplier website changed structure

**Debug Steps:**
1. Run Query 2 to see Status/StatusDetail distribution
2. Look for `color-not-available` in StatusDetail
3. Check logs for "No variants found for color 'X'" warnings

### Pattern B: High NoProductBox

**Symptoms:**
- `NoProductBox: 50+`
- Even items with valid supplier prices are skipped

**Root Causes:**
1. **BUG (FIX RC1)** - `continue` outside `OnlyBoxMode` check
2. BuyBox crawler not running or failing
3. Products table missing data

**Debug Steps:**
1. Check if `OnlyBoxMode` is set correctly in settings
2. Verify Products table has `IsInBox=true` records
3. Apply FIX RC1 if not already applied

### Pattern C: FindSnappShopProduct Returns Null

**Symptoms:**
- Logs show: `FindSnappShopProduct returned null for Link=..., ProductNumber=...`
- `SnappShopProductsCount=5000+` (data exists but not found)

**Root Causes:**
1. ProductNumber in sheet is variant-level, DB has parent-level
2. Link format mismatch
3. Color mismatch

**Debug Steps:**
1. Run Query 3 with the ProductNumbers from logs
2. Check if ParentProductId matches instead
3. Consider using UniqId for lookup (FIX RC2)

---

## 4. Log Patterns to Search

### Color Mismatch
```
grep "No variants found for color" calculator-*.log | head -20
```

### Warranty Mismatch
```
grep "No variants found for warranty" calculator-*.log | head -20
```

### FindSnappShopProduct Failures
```
grep "FindSnappShopProduct returned null" calculator-*.log | head -20
```

### FloorPriceOnly Mode (after FIX RC1)
```
grep "FloorPriceOnly mode" calculator-*.log | wc -l
```

---

## 5. Settings to Check

### appsettings.json - Calculator Section

```json
{
  "Calculator": {
    "SnappShop": {
      "OnlyBoxMode": false,  // ← Set to false to enable FloorPriceOnly fallback
      "UseTokenApi": true,
      "PriceBalanceUnit": null,
      "PriceBalancePercentage": 0,
      "PriceBalanceType": "Minus"
    },
    "RoundPriceRatio": 1000
  }
}
```

---

## 6. Quick Fix Reference

| Issue | Fix | File |
|-------|-----|------|
| NoProductBox always skips | Apply FIX RC1 | `Core.cs:1408-1417` |
| FindSnappShopProduct null | Apply FIX RC2 | `Core.cs:2006-2051` |
| Color mismatch | Add aliases to ColorAliasDictionary | `ColorAliasDictionary.cs` |
| Low supplier coverage | Check Crawler logs for parsing errors | Crawler logs |

---

## 7. Smart Inventory Reset Debugging (2026-02-01)

The Calculator now uses Smart Inventory Reset instead of resetting all products every run.

### Log Patterns

#### First Run (Full Reset)
```
=== SMART INVENTORY RESET ===
First run detected - performing FULL inventory reset
=== FIRST RUN: Full inventory reset ===
Full reset complete: 5428 products
```

#### Subsequent Run (Incremental)
```
=== SMART INVENTORY RESET ===
Incremental reset mode - will reset only products that lose prices after calculations
...
No products need reset (all previous SUCCESS products still have prices)
```

#### Products Lost Prices
```
Resetting 5 products that lost their prices...
```

### Tracking Table Query
```sql
-- Check tracking table health
SELECT COUNT(*) as TrackedProducts FROM CalculatorSuccessTracking;
-- Should match latest SUCCESS count (~106)

-- Check recent tracking entries
SELECT TOP 20 SnappShopProductId, LastPrice, LastSupplierKey, LastSuccessAtUtc
FROM CalculatorSuccessTracking
ORDER BY LastSuccessAtUtc DESC;
```

### Reset to First-Run Behavior
If tracking data is corrupted, truncate to force a full reset:
```sql
TRUNCATE TABLE CalculatorSuccessTracking;
```

---

## 8. Auto-Trigger Crawler Debugging (2026-02-01)

Calculator auto-launches Crawler when prices are stale (>30 min old).

### Log Patterns

#### Prices Fresh (Normal)
```
Prices are fresh. Proceeding with calculations.
```

#### Prices Stale (Auto-Trigger)
```
=== PRICES ARE STALE ===
Launching Crawler service automatically...
Crawler started (PID: 12345). Waiting for fresh prices...
Fresh prices available! (waited 15.3 minutes)
```

#### Crawler Failed
```
ERROR: Crawler failed - [error message]
```

### Configuration
```json
"CrawlerAutoTrigger": {
    "Enabled": true,
    "TimeoutMinutes": 35,
    "PollIntervalSeconds": 30,
    "CrawlerProjectPath": "../VWare.Crawler.Service"
}
```

Set `Enabled: false` to disable auto-trigger and revert to manual Crawler management.

---

*Last updated: 2026-02-01*
