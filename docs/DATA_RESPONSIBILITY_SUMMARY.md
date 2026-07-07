# DATA RESPONSIBILITY MODEL — EXECUTIVE SUMMARY

## Single Source of Truth

| Decision Type | Table | Rationale |
|---------------|-------|-----------|
| **Competitor Prices** | `SupplierOffers` | One row per offer; all pricing fields; fast query |
| **Buybox Detection** | `SupplierOffers.IsInBox` | Boolean flag; no calculation needed |
| **Shipping Comparison** | `SupplierOffers.ColorRaw`, `WarrantyRaw` | Denormalized per-offer for comparison |

---

## Table Ownership

| Table | Reads From | Writes To | Purpose |
|-------|-----------|-----------|---------|
| **SupplierOffers** | Calculator Pricing Logic | Core.SaveDataToDbAsync() | ? Competitor offers (PRIMARY) |
| **VWareProductVariants** | Calculator variant lookups | ResolveOrCreateVariantAsync() | ? Variant identity (SECONDARY) |
| **SnappShopProducts** | Warranty resolver | SnappShopAdmin sync | ?? Product metadata (REFERENCE) |
| **Products** | ? NONE (legacy) | Core.SaveDataToDbAsync() | ? Archive only (DO NOT READ) |

---

## Calculator Read Pattern (Exact)

```csharp
// Get competitor offers for a variant:
var offers = db.SupplierOffers
    .Where(o => o.VWareProductVariantId == variantId 
             && o.Shop == Shop.SnappShop)
    .OrderByDescending(o => o.IsInBox)
    .ThenBy(o => o.Price)
    .ToList();

// Extract pricing signals:
var buybox = offers.FirstOrDefault(o => o.IsInBox);
var cheapest = offers.Min(o => o.PriceWithDiscount ?? o.Price);
var margin = (cheapest - ourCost) / cheapest * 100;
```

**That's it. No joins to Products. No parsing. No exceptions.**

---

## VendorKey Strategy (Critical)

```csharp
// OUR offers:
offer.VendorKey = "our-company";
offer.Shop = Shop.SnappShop;

// COMPETITORS (SnappShop marketplace):
offer.VendorKey = null;  // Null = marketplace
offer.Shop = Shop.SnappShop;
```

Query accordingly:
- `WHERE VendorKey = 'our-company'` ? our pricing
- `WHERE VendorKey IS NULL` ? competitor pricing

---

## DO / DO NOT (Absolute)

### ? DO
1. Read SupplierOffers for competitor prices
2. Use IsInBox to identify buybox
3. Join to VWareProductVariants for variant lookup
4. Filter by Shop = SnappShop
5. Audit via CrawlerRunId

### ? DO NOT
1. Read Products table (legacy only)
2. Parse color or warranty at query time (use normalized fields)
3. Assume seller position = ranking (use IsInBox flag)
4. Write SupplierOffers without VWareProductVariantId
5. Leave multiple Crawlers.IsActive = true

---

## One-Line Summary

**SupplierOffers is the single source of truth for SnappShop competitor pricing. Query it. Trust it. Don't read Products.**
