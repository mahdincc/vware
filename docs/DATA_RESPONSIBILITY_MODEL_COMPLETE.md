# DATA RESPONSIBILITY MODEL ó COMPLETE DEFINITION
**VWareCrawlerDB SnappShop Competitor Pricing Schema**

**Status:** FINAL & DECISIVE | Date: 2025 | Version: 1.0

---

## SECTION 1: TABLE RESPONSIBILITIES (FINAL & DEFINITIVE)

### PRIMARY TABLES

#### ? SupplierOffers ó SINGLE SOURCE OF TRUTH
**For ALL competitive pricing decisions.**

| Aspect | Definition |
|--------|-----------|
| **Role** | Canonical competitor offer storage |
| **Who Writes** | `Core.SaveDataToDbAsync()` after each crawl |
| **Who Reads** | Calculator pricing logic (ONLY user) |
| **Granularity** | One row per (seller offer) per variant per crawl |
| **Lifecycle** | Append-only; historical retention for audit |
| **Primary Key** | `Id` (GUID) |
| **Foreign Keys** | `VWareProductVariantId` (to VWareProductVariants), `CrawlerRunId` (to Crawlers) |

**Owned Fields (COMPLETE):**
- `VWareProductVariantId` ? Links to canonical variant identity
- `Shop` = SnappShop (enum value 0)
- `Seller` ? Competitor name (e.g., " «Å·«", "TaPlaa")
- `Link` ? Product page URL
- `Price` ? Regular price (decimal)
- `PriceWithDiscount` ? Discounted price if applicable (nullable decimal)
- `ColorRaw` ? Raw color from crawler (e.g., "”?«Â")
- `WarrantyRaw` ? Raw warranty from crawler (e.g., "ê«—«‰ ? 24 „«Â")
- `IsInBox` ? Boolean; TRUE = buybox/featured, FALSE = alternative
- `CanGetBox` ? Boolean; eligible for buybox (currently same as IsInBox)
- `CrawlerRunId` ? FK to Crawlers table for audit trail
- `InsertDateTime` ? Crawl timestamp (UTC)
- `VendorKey` ? Our vendor identifier (null for marketplace competitors)

**Query Pattern (ONLY for pricing):**
```sql
SELECT * FROM SupplierOffers 
WHERE VWareProductVariantId = @variantId 
  AND Shop = 0  -- SnappShop
ORDER BY IsInBox DESC, Price ASC
```

**Status:** ? ACTIVE | ? PRIMARY SOURCE

---

#### ? VWareProductVariants ó VARIANT IDENTITY LAYER
**Canonical internal variant identity; links SupplierOffers to products.**

| Aspect | Definition |
|--------|-----------|
| **Role** | Normalize variant identity across all shops |
| **Who Writes** | `ResolveOrCreateVariantAsync()` in Core.cs |
| **Who Reads** | Calculator for variant lookups, variant caching |
| **Granularity** | One row per unique (color, warranty months) combo per product |
| **Lifecycle** | Created once; stable across runs |
| **Primary Key** | `Id` (GUID) |
| **Foreign Keys** | `ProductId` (to VWareProducts) |
| **Unique Index** | `(ProductId, VariantKey)` |

**Owned Fields:**
- `Id` ? Primary key
- `ProductId` ? FK to VWareProducts
- `ColorKey` ? Normalized color (lowercase, trimmed)
- `WarrantyMonths` ? Parsed warranty duration (int, nullable)
- `VariantKey` ? Composite stable key for uniqueness
- `IsActive` ? Soft-delete flag
- `InsertDateTime` ? Creation timestamp

**Variant Creation Rule:**
```csharp
// Two variants are DIFFERENT if ANY differs:
(ProductName, Brand, Category, ColorKey, WarrantyMonths)

// Same product, different color ? different variant
// Same product, different warranty ? different variant
```

**Status:** ? ACTIVE | ? SECONDARY (required for FK)

---

### SECONDARY TABLES

#### ?? SnappShopProducts ó PRODUCT METADATA ONLY
**Reference table for SnappShop product/variant metadata; NOT for pricing.**

| Aspect | Definition |
|--------|-----------|
| **Role** | Cache SnappShop product structure and metadata |
| **Who Writes** | SnappShopAdmin ProductService OR initial crawl |
| **Who Reads** | Warranty resolver, variant cache warmup (NOT pricing logic) |
| **Granularity** | One row per SnappShop product page |
| **Lifecycle** | Updated on admin sync or recrawl |
| **Primary Key** | `Id` (GUID) |
| **Unique Key** | `UniqId` (case-sensitive) |

**Owned Fields:**
- `UniqId` ? Unique identifier for product page
- `ProductId` ? SnappShop numeric product ID
- `ProductNumber` ? Sequential number
- `ParentProductId` ? For configurable products
- `Title`, `TitleEn` ? Product names
- `Sku` ? If available
- `Link` ? Canonical product URL
- `CategoryId`, `CategoryTitle` ? Category metadata
- `WarrantyId`, `WarrantyTitle` ? Warranty metadata
- `Color` ? If variant-specific

**DO NOT Use For:**
- ? Competitor pricing (use SupplierOffers)
- ? Seller information (use SupplierOffers)
- ? Price lookups (use SupplierOffers)

**Status:** ?? REFERENCE ONLY | ?? Do not read in pricing logic

---

#### ? Products (LEGACY) ó WRITE-ONLY ARCHIVE
**Historical raw snapshot; DO NOT READ for pricing logic.**

| Aspect | Definition |
|--------|-----------|
| **Role** | Backward compatibility; raw crawl audit |
| **Who Writes** | `Core.SaveDataToDbAsync()` (for audit only) |
| **Who Reads** | **NONE** (except for historical analysis) |
| **Granularity** | One row per offer per crawl (raw snapshot) |
| **Lifecycle** | Append-only; accumulates; never updated |

**DO NOT Use For:**
- ? Competitor pricing (use SupplierOffers instead)
- ? Variant lookups (use VWareProductVariants instead)
- ? New features (use canonical tables)

**Migration Path:** Gradual read replacement from Products ? SupplierOffers.

**Status:** ? LEGACY | ?? DO NOT READ

---

### TRACKING TABLES

#### Crawlers ó AUDIT TRAIL
**One row per crawl execution; enables reproducibility.**

| Aspect | Definition |
|--------|-----------|
| **Role** | Track when and what was crawled |
| **Who Writes** | `Core.SaveDataToDbAsync()` at crawl start |
| **Who Reads** | Audit queries only; optional for pricing |
| **Granularity** | One row per crawl run |
| **Lifecycle** | Created once; IsActive toggled |

**Key Fields:**
- `Id` ? Run identifier (GUID)
- `Title` ? Timestamp + description
- `IsActive` ? Only one = true at a time
- `InsertDateTime` ? Run start time

**Usage in SupplierOffers:**
```sql
SELECT so.* FROM SupplierOffers so
WHERE so.CrawlerRunId IN (
    SELECT Id FROM Crawlers WHERE IsActive = 1
)
```

**Status:** ?? AUDIT ONLY

---

## SECTION 2: DATA OWNERSHIP & READ/WRITE RESPONSIBILITY

### Write Authorization

| Table | Who Writes | Method | When | Frequency |
|-------|-----------|--------|------|-----------|
| SupplierOffers | Core.SaveDataToDbAsync() | One row per offer | After crawl | Per run cycle |
| VWareProductVariants | ResolveOrCreateVariantAsync() | Insert if new | During offer persistence | Per run cycle |
| SnappShopProducts | SnappShopAdmin.ProductService | Batch sync | On admin action | Ad-hoc |
| Products | Core.SaveDataToDbAsync() | One row per offer | After crawl | Per run cycle |
| Crawlers | Core.SaveDataToDbAsync() | One row | At crawl start | Per run cycle |

### Read Authorization

| Table | Who Reads | Purpose | Required |
|-------|-----------|---------|----------|
| **SupplierOffers** | **Calculator Pricing Logic** | **Competitor price lookup** | **REQUIRED** |
| VWareProductVariants | Calculator variant joins | Variant identity resolution | REQUIRED |
| SnappShopProducts | Warranty resolver, cache warmup | Product metadata | Optional |
| Products | **NONE** (legacy only) | Historical audit | Deprecated |
| Crawlers | Audit queries | Reproducibility | Optional |

---

## SECTION 3: CALCULATOR READ-PATH (EXACT SPECIFICATION)

### Required Query Pattern

```csharp
// This is the ONLY way Calculator should query for competitor pricing:

public async Task<List<SupplierOffer>> GetCompetitorOffersAsync(
    Guid variantId,
    ApplicationDbContext db)
{
    return await db.SupplierOffers
        .AsNoTracking()
        .Where(o => o.VWareProductVariantId == variantId
                 && o.Shop == Shop.SnappShop)
        .OrderByDescending(o => o.IsInBox)
        .ThenBy(o => o.Price)
        .ToListAsync();
}
```

### Result Usage

```csharp
var offers = await GetCompetitorOffersAsync(variantId, db);

// Extract signals:
var buybox = offers.FirstOrDefault(o => o.IsInBox);
var cheapest = offers.Min(o => o.PriceWithDiscount ?? o.Price);
var avgPrice = offers.Average(o => (decimal)(o.PriceWithDiscount ?? o.Price));

// Pricing decisions:
var targetPrice = cheapest * 1.15m;  // 15% markup
var margin = (cheapest - ourCost) / cheapest * 100;
```

### NO Joins Required

```
SupplierOffers
    ? (VWareProductVariantId FK)
VWareProductVariants
    ? (ProductId FK)
VWareProducts
    
(Use VWareProductVariants ONLY if variant metadata needed)
(Do NOT query VWareProducts in pricing logic)
(Do NOT query Products table at all)
```

---

## SECTION 4: EXPLICIT DO / DO NOT RULES (ABSOLUTE)

### ? MUST DO

**Calculator pricing logic MUST:**

1. ? Read **ONLY** from `SupplierOffers` table
2. ? Filter `WHERE Shop = SnappShop` (enum value 0)
3. ? Filter `WHERE VWareProductVariantId = @variantId`
4. ? Use `IsInBox = true` to identify buybox
5. ? Prefer `PriceWithDiscount` if not null, else `Price`
6. ? Join to `VWareProductVariants` if variant metadata needed
7. ? Audit via `CrawlerRunId` for reproducibility
8. ? Expect one row per seller per variant
9. ? Calculate margin using `PriceWithDiscount ?? Price`
10. ? Order results by `IsInBox DESC, Price ASC`

**Data writers MUST:**

1. ? Write SupplierOffers with valid `VWareProductVariantId` FK
2. ? Set `Shop = SnappShop` enum for all SnappShop offers
3. ? Set `IsInBox = true` for FIRST seller only
4. ? Parse warranty and create VWareProductVariants with `WarrantyMonths`
5. ? Normalize color in `VWareProductVariants.ColorKey`
6. ? Create one `Crawlers` record per run with `IsActive = true`
7. ? Deactivate previous Crawlers: `IsActive = false`
8. ? Set `CrawlerRunId` FK on all SupplierOffers
9. ? Set `InsertDateTime = DateTime.UtcNow` (UTC)

---

### ? MUST NOT

**Calculator pricing logic MUST NOT:**

1. ? Read from `Products` table (legacy; use SupplierOffers)
2. ? Read from `SnappShopProducts` for pricing (metadata only)
3. ? Join SupplierOffers to Products (wrong table entirely)
4. ? Assume seller count/order = ranking (use IsInBox flag)
5. ? Parse warranty or color at query time (use normalized fields from variant)
6. ? Filter by date without CrawlerRunId context
7. ? Write to SupplierOffers directly (use crawler pipeline)
8. ? Skip VWareProductVariantId FK (always required)
9. ? Leave multiple Crawlers with IsActive = true
10. ? Assume SupplierOffers is complete without confirming Crawlers.IsActive = true

---

## SECTION 5: VENDORKEY STRATEGY (CRITICAL FOR MULTI-TENANCY)

### Definition

`VendorKey` distinguishes **our offers** from **marketplace competitors**.

### Rules

```csharp
// OUR product offers to marketplace:
offer.VendorKey = _settings.VendorKey;  // e.g., "our-company"
offer.Shop = Shop.SnappShop;

// COMPETITOR offers from SnappShop marketplace:
offer.VendorKey = null;  // Null = marketplace source
offer.Shop = Shop.SnappShop;
```

### Query Pattern

```sql
-- Get OUR offers for internal pricing:
SELECT * FROM SupplierOffers 
WHERE VendorKey = 'our-company' 
  AND Shop = 0

-- Get COMPETITOR offers for margin analysis:
SELECT * FROM SupplierOffers 
WHERE VendorKey IS NULL 
  AND Shop = 0
```

### In Calculator Logic

```csharp
// Analyze competitors only:
var competitors = offers.Where(o => o.VendorKey == null).ToList();

// Compare to our offer:
var ourOffer = offers.FirstOrDefault(o => o.VendorKey == _vendorKey);
var margin = (competitors.Min(...) - ourOffer.Price) / ourOffer.Price;
```

---

## SECTION 6: BUYBOX DEFINITION & USAGE (DEFINITIVE)

### What IsInBox = true Means

- ? First seller in enumeration order from SnappShop crawl
- ? Marketplace's featured/recommended offer (as of crawl time)
- ? NOT necessarily cheapest
- ? NOT necessarily best-rated
- ? NOT necessarily best seller

### How It's Set

```csharp
// In SnappShopProvider or persistence logic:
int index = 1;
foreach (var seller in allSellers)
{
    var offer = new SupplierOffer { ... };
    offer.IsInBox = (index == 1);  // First only
    offer.CanGetBox = (index == 1);
    index++;
}
```

### How It's Used

```csharp
// Primary use in Calculator:
var buybox = offers.FirstOrDefault(o => o.IsInBox);
var buyboxPrice = buybox?.PriceWithDiscount ?? buybox?.Price;

// Secondary use:
var alternatives = offers.Where(o => !o.IsInBox).ToList();
var cheapestAlternative = alternatives.Min(o => o.EffectivePrice);
```

---

## SECTION 7: VARIANT IDENTITY RULES (FINAL)

### When to Create a New VWareProductVariant

```csharp
// Variant identity = (Product, Brand, Category, Color, Warranty Months)
// If ANY of these differ, it's a NEW variant

// DIFFERENT variants:
// ? iPhone 15 Black 12m  ?  iPhone 15 Black 24m  (warranty differs)
// ? iPhone 15 Black 12m  ?  iPhone 15 Silver 12m (color differs)
// ? iPhone 15 12m        ?  iPhone 14 12m        (product differs)

// SAME variants (one seller per offer row):
// ? iPhone 15 Black 12m ó TaPlaa @ 1,000,000
// ? iPhone 15 Black 12m ó Mobile Shop @ 1,050,000
// ? iPhone 15 Black 12m ó Divar @ 980,000
```

### Consequence

- One `VWareProductVariant` ? MANY `SupplierOffers` (one per seller)
- Enables one-to-many relationship correctly
- Supports multi-shop querying (by filtering Shop enum)

---

## SECTION 8: SCHEMA VALIDATION CHECKLIST

### Before Deploying SupplierOffers Queries

- [ ] Every SupplierOffer has `VWareProductVariantId` (not null)
- [ ] Every SupplierOffer has `Shop = SnappShop` (0)
- [ ] Only ONE SupplierOffer per variant has `IsInBox = true` per crawl run
- [ ] Every SupplierOffer has `CrawlerRunId` (not null)
- [ ] Crawlers.IsActive = true exists for queried CrawlerRunId
- [ ] No query reads Products table
- [ ] No query joins SupplierOffers to Products
- [ ] VendorKey is null for marketplace competitors, set for our offers
- [ ] All prices are non-null decimals

### Running Validation Query

```sql
-- Audit: Ensure one IsInBox per variant per run
SELECT 
    CrawlerRunId, 
    VWareProductVariantId, 
    COUNT(*) FILTER (WHERE IsInBox = 1) as BuyboxCount
FROM SupplierOffers
WHERE Shop = 0
GROUP BY CrawlerRunId, VWareProductVariantId
HAVING COUNT(*) FILTER (WHERE IsInBox = 1) > 1
-- Result should be EMPTY (0 rows)
```

---

## SECTION 9: MIGRATION CHECKLIST (If Moving from Products)

If currently reading from Products table and need to migrate to SupplierOffers:

- [ ] Identify all Calculator code reading Products
- [ ] Create new methods reading SupplierOffers
- [ ] Add WHERE Shop = SnappShop filter
- [ ] Update IsInBox logic (from position to boolean)
- [ ] Remove Products table reads
- [ ] Test with historical crawl runs
- [ ] Validate margin/pricing calculations match previous results
- [ ] Deploy with feature flag if possible
- [ ] Monitor pricing decisions post-migration
- [ ] After validation, remove Products table reads entirely

---

## FINAL DECISION: SINGLE SOURCE OF TRUTH

| Aspect | Table | Confidence |
|--------|-------|-----------|
| **Competitor Prices** | SupplierOffers | 100% FINAL |
| **Buybox Detection** | SupplierOffers.IsInBox | 100% FINAL |
| **Shipping Comparison** | SupplierOffers.(ColorRaw, WarrantyRaw) | 100% FINAL |
| **Variant Identity** | VWareProductVariants | 100% FINAL |
| **Product Metadata** | SnappShopProducts (reference) | 100% FINAL |

---

**SUMMARY IN ONE SENTENCE:**

**SupplierOffers is the single source of truth for SnappShop competitor pricing. Read from it. Trust it. Build pricing logic on it. Never read Products table.**

---

**Document Status:** ? FINAL | ? DECISIVE | ? IMPLEMENTATION-READY

**No Hypotheticals. No Future Features. Pricing-Bot Ready.**
