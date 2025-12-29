# QUICK REFERENCE CARD — Data Responsibility Model

## The Golden Rule
```
SupplierOffers = Single Source of Truth for Competitor Pricing
```

---

## Table at a Glance

| Table | Purpose | Read? | Write? | For Pricing? |
|-------|---------|-------|--------|-------------|
| **SupplierOffers** | Competitor offers | ? **YES** | ? Core only | ? **PRIMARY** |
| **VWareProductVariants** | Variant identity | ? **YES** (joins) | ? Core only | ? **SECONDARY** |
| **SnappShopProducts** | Product metadata | ? (reference) | ?? Admin | ? NO |
| **Products** | **Legacy snapshot** | ? **NO** | ? Core only | ? **DO NOT USE** |
| **Crawlers** | Audit trail | ? (optional) | ? Core only | ? NO |

---

## One Query Pattern (Use This)

```csharp
var offers = db.SupplierOffers
    .Where(o => o.VWareProductVariantId == variantId && o.Shop == Shop.SnappShop)
    .OrderByDescending(o => o.IsInBox)
    .ThenBy(o => o.Price)
    .ToListAsync();
```

---

## VendorKey Cheatsheet

```csharp
// Our offers:
offer.VendorKey = "our-company";  // Set to our identifier

// Competitor offers (marketplace):
offer.VendorKey = null;            // Null = marketplace
```

---

## DO / DO NOT (5-Line Version)

### ? DO
1. Read SupplierOffers for pricing
2. Use IsInBox for buybox identification
3. Filter by Shop = SnappShop
4. Join to VWareProductVariants for variant info
5. Use PriceWithDiscount ?? Price for effective price

### ? DO NOT
1. Read Products table (legacy)
2. Parse warranty/color at query time (use variant fields)
3. Assume position = ranking (use IsInBox)
4. Write SupplierOffers without VWareProductVariantId
5. Leave multiple Crawlers.IsActive = true

---

## Variant Identity Rule

**SAME VARIANT** = Same product, color, warranty months  
**DIFFERENT VARIANT** = Any of these differs

```
iPhone 15 Black 12m  ?  One variant
    ?? TaPlaa @ 1M
    ?? Mobile Shop @ 1.05M
    ?? Divar @ 980K
    
iPhone 15 Black 24m  ?  DIFFERENT variant (warranty differs)
iPhone 15 Silver 12m ?  DIFFERENT variant (color differs)
```

---

## Buybox Logic

```
IsInBox = true  ?  First seller from crawl (featured offer)
IsInBox = false ?  Alternative sellers (for comparison)
```

---

## Calculator Read Algorithm

```
1. Get variantId (from product lookup)
2. Query: SELECT * FROM SupplierOffers 
           WHERE VWareProductVariantId = @variantId 
             AND Shop = SnappShop
3. Sort: IsInBox DESC, Price ASC
4. Extract:
   - buyboxPrice = first row price
   - cheapestPrice = min(priceWithDiscount ?? price)
   - margin = (cheapestPrice - ourCost) / cheapestPrice
5. Store: INSERT INTO PurchasePriceSnapshots (pricing snapshot)
```

---

## Validation Queries

### Check: Buybox Count Per Variant Per Run
```sql
SELECT CrawlerRunId, VWareProductVariantId, COUNT(*) FILTER (WHERE IsInBox = 1) as Count
FROM SupplierOffers
WHERE Shop = 0
GROUP BY CrawlerRunId, VWareProductVariantId
HAVING COUNT(*) FILTER (WHERE IsInBox = 1) > 1
-- Should return: EMPTY (0 rows)
```

### Check: Only One Active Crawler
```sql
SELECT COUNT(*) FROM Crawlers WHERE IsActive = 1
-- Should return: 1
```

### Check: SupplierOffers Integrity
```sql
SELECT COUNT(*) 
FROM SupplierOffers 
WHERE VWareProductVariantId IS NULL 
   OR Shop NOT IN (0)  -- Only SnappShop
-- Should return: 0
```

---

## When in Doubt

| Question | Answer |
|----------|--------|
| Where do I get competitor prices? | SupplierOffers |
| How do I find the buybox? | IsInBox = true column |
| Do I need to parse warranty? | No, use VWareProductVariants.WarrantyMonths |
| Should I query Products? | **NO. Never.** |
| Can I assume seller order = ranking? | **NO.** Use IsInBox flag. |
| What about other shops? | Filter by Shop enum (Divar, Gooshi, etc.) |
| Do I need color normalization? | No, use VWareProductVariants.ColorKey |
| How old is this data? | Check CrawlerRunId.InsertDateTime |

---

## Three Lines of Code (Complete Pricing Logic)

```csharp
var offers = await db.SupplierOffers
    .Where(o => o.VWareProductVariantId == variantId && o.Shop == Shop.SnappShop)
    .OrderByDescending(o => o.IsInBox).ThenBy(o => o.Price).ToListAsync();

var targetPrice = offers.Min(o => (o.PriceWithDiscount ?? o.Price)) * 1.15m;
var buyboxPrice = offers.FirstOrDefault(o => o.IsInBox)?.PriceWithDiscount ?? offers.FirstOrDefault(o => o.IsInBox)?.Price;
```

---

**Status:** FINAL | Ready to use | No ambiguity remaining
