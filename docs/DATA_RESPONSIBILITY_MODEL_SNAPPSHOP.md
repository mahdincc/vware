# Data Responsibility Model for SnappShop Competitor Pricing
**VWareCrawlerDB — Definitive Schema Contract**

---

## SECTION 1: TABLE RESPONSIBILITIES (FINAL)

### SupplierOffers
**Single Source of Truth for ALL competitor pricing decisions.**

**Responsibility:**
- Store ONE row per (SnappShop seller offer) per crawl run
- Contains all fields required for pricing calculations
- Latest active offers are queryable by (VWareProductVariantId, Shop=SnappShop)

**Owned Fields:**
- `VWareProductVariantId` (FK) — internal variant identity
- `Shop` (enum: SnappShop)
- `Seller` (seller name for UI display)
- `Link` (product page URL)
- `Price` (regular price, decimal)
- `PriceWithDiscount` (discounted price if applicable, nullable decimal)
- `ColorRaw` (raw color string from SnappShop)
- `WarrantyRaw` (raw warranty string from SnappShop)
- `IsInBox` (boolean: TRUE = buybox, FALSE = alternative)
- `CanGetBox` (boolean: eligible for buybox)
- `CrawlerRunId` (FK to Crawlers table for audit trail)
- `InsertDateTime` (crawl timestamp, UTC)
- `VendorKey` (multi-tenant identifier for OUR suppliers)

**Do NOT use for:**
- Product metadata (title, category, brand)
- SnappShop external identifiers

**Rationale:**
- Denormalized for fast pricing queries (no JOIN required)
- One row per offer matches pricing logic exactly
- Historical retention enables price trend analysis
- Keyed by CrawlerRunId for reproducibility

---

### SnappShopProducts
**ONLY for SnappShop product/variant identity & static metadata.**

**Responsibility:**
- Store ONE row per SnappShop product page crawled
- Contains product-level and variant-level metadata (color, warranty info)
- Reference point for warranty resolver and variant caching

**Owned Fields:**
- `UniqId` (unique key: normalized SnappShop product identity)
- `ProductId` (snp-xxxxx numeric ID extracted from URL)
- `Title`, `TitleEn` (product name)
- `Sku` (if available)
- `Link` (canonical product page URL)
- `CategoryId`, `CategoryTitle` (SnappShop category)
- `WarrantyId`, `WarrantyTitle` (warranty metadata from API)
- `Color` (if variant is color-specific)
- `ParentProductId` (configurable product parent)
- `ProductNumber` (internal sequential number)
- `IsActive` (soft-delete flag)

**Do NOT use for:**
- Competitor pricing (use SupplierOffers)
- Seller information
- Stock/availability of competitors

**Rationale:**
- Normalized to avoid duplication across crawl runs
- Cached locally for warranty lookups (SnappShopWarrantyResolver)
- Stable product identity across multiple crawls

---

### VWareProductVariants
**ONLY for internal product variant identity & canonicalization.**

**Responsibility:**
- Store ONE row per internal variant (color + warranty combo)
- Stable primary key for joining to SupplierOffers
- Enable deduplication across multiple crawls

**Owned Fields:**
- `Id` (PK: Guid)
- `ProductId` (FK to VWareProducts)
- `ColorKey` (normalized color identifier)
- `WarrantyMonths` (parsed warranty duration)
- `VariantKey` (composite stable key)
- `IsActive` (soft-delete flag)

**Do NOT use for:**
- Competitor pricing (use SupplierOffers)
- SnappShop external identifiers
- Seller names or links

**Rationale:**
- Pure canonical identity layer
- Enables one-to-many relationship (variant ? multiple sellers)
- Reusable across all shops (Divar, Gooshi, TapsiShop, etc.)

---

### Products (LEGACY)
**Write-only. Do NOT read for pricing decisions.**

**Responsibility:**
- Audit/archive of raw crawl output per seller
- Backward compatibility only
- One row per offer per crawl (raw snapshot)

**Owned Fields:**
- Mirror of ProductShopViewModel at insertion time
- Link, Name, Seller, Color, Price, PriceWithDiscount, DeliveryType, etc.
- CrawlerId (crawl run audit trail)

**Do NOT use for:**
- Pricing logic (use SupplierOffers instead)
- New feature development
- Variant lookups (use VWareProductVariants instead)

**Rationale:**
- Preserves historical raw data
- Zero schema changes to avoid migration burden
- Calculator reads should migrate to SupplierOffers

---

### Crawlers
**Crawl execution audit trail.**

**Responsibility:**
- ONE row per crawl run
- Track execution timing and status
- Enable "as-of" queries (which offers were active at time T)

**Owned Fields:**
- `Id` (run ID)
- `Title` (timestamp + description)
- `IsActive` (only one active at a time)
- `InsertDateTime` (run start time)

**Usage:**
- SupplierOffers.CrawlerRunId ? Crawlers.Id (FK)
- Products.CrawlerId ? Crawlers.Id (FK)

---

## SECTION 2: DATA OWNERSHIP & WRITE/READ RULES

| Table | Who Writes | When | How Often | Who Reads |
|-------|-----------|------|-----------|-----------|
| **SupplierOffers** | `Core.SaveDataToDbAsync()` (Calculator.Service) | After SnappShop crawl | Per run cycle | **Calculator pricing logic** (REQUIRED) |
| **SnappShopProducts** | SnappShopAdmin ProductService OR initial crawl | On admin sync OR first crawl | Ad-hoc or batch | SnappShopWarrantyResolver, variant cache warmup |
| **VWareProductVariants** | `ResolveOrCreateVariantAsync()` (Calculator.Service) | During offer persistence | Per run cycle | **Calculator for variant lookups** |
| **Products** | `Core.SaveDataToDbAsync()` (Calculator.Service) | After crawl | Per run cycle | **DO NOT READ** (legacy only) |
| **Crawlers** | `Core.SaveDataToDbAsync()` (Calculator.Service) | At crawl start | Per run cycle | Audit queries only |

---

## SECTION 3: CALCULATOR READ-PATH (EXACT)

### For pricing a SnappShop product:

```sql
-- Query 1: Get all active competitor offers for the variant
SELECT 
    so.Id,
    so.Seller,
    so.Link,
    so.Price,
    so.PriceWithDiscount,
    so.ColorRaw,
    so.WarrantyRaw,
    so.IsInBox,
    so.CanGetBox,
    so.InsertDateTime
FROM SupplierOffers so
WHERE so.VWareProductVariantId = @variantId
  AND so.Shop = 0  -- Shop.SnappShop
  AND so.InsertDateTime >= DATEADD(HOUR, -24, GETUTCDATE())  -- Recent only
ORDER BY so.IsInBox DESC, so.Price ASC
```

**Result usage:**
- `IsInBox = 1` ? Buybox price (competitor's primary offer)
- `IsInBox = 0` ? Alternative offers for margin calculation
- `PriceWithDiscount ?? Price` ? Effective price for comparison
- `Seller` ? Competitor name for reporting

### VendorKey Usage in Calculator:
```csharp
// WHEN reading SupplierOffers for competitor analysis:
string competitorQuery = "..." // reads all where Shop=SnappShop

// WHEN inserting own offer to SupplierOffers:
offer.VendorKey = NormalizeVendorKeyForStorage(_settings.VendorKey);
// This distinguishes OUR offers from COMPETITORS
// Example: VendorKey="our-vendor" vs rows without VendorKey (marketplace competitors)
```

---

## SECTION 4: EXPLICIT DO / DO NOT RULES

### ? DO

**Calculator Pricing Logic MUST:**
1. ? Read ONLY from `SupplierOffers` table for competitor offers
2. ? Filter by `Shop = SnappShop` enum value
3. ? Use `IsInBox = true` to identify buybox
4. ? Prefer `PriceWithDiscount` if not null, else use `Price`
5. ? Join to `VWareProductVariants` to find offers by variant identity
6. ? Use `CrawlerRunId` to audit which crawl produced the data
7. ? Store results in `PurchasePriceSnapshots` table (pricing snapshot audit)

**Data Writers MUST:**
1. ? Write SupplierOffers with `VWareProductVariantId` FK populated
2. ? Set `Shop = SnappShop` enum for all SnappShop offers
3. ? Set `IsInBox = true` for FIRST seller only (buybox marker)
4. ? Parse warranty months and store in `VWareProductVariants.WarrantyMonths`
5. ? Normalize and store color in `VWareProductVariants.ColorKey`
6. ? Write one Crawlers record per run, set `IsActive = true`
7. ? Deactivate previous Crawlers (set `IsActive = false`)

---

### ? DO NOT

**Calculator Pricing Logic MUST NOT:**
1. ? Read from `Products` table for competitive pricing (legacy snapshot)
2. ? Read from `SnappShopProducts` for offers (wrong table, wrong purpose)
3. ? Join SupplierOffers to Products table
4. ? Assume seller count or order implies ranking (use IsInBox flag)
5. ? Parse warranty or color at query time (use normalized fields)
6. ? Filter by date without CrawlerRunId context
7. ? Write to SupplierOffers directly (use crawler pipeline)

**Data Writers MUST NOT:**
1. ? Write SupplierOffers without VWareProductVariantId FK
2. ? Write SupplierOffers without CrawlerRunId reference
3. ? Create duplicate SupplierOffers rows for same offer (same seller, variant, run)
4. ? Modify IsInBox retroactively for offers in completed runs
5. ? Store SnappShop external IDs (vendor_id, variation_id) in SupplierOffers (out of scope)
6. ? Leave multiple Crawlers with IsActive = true (violates single-source rule)

---

### ?? CRITICAL: VendorKey Strategy

**VendorKey Column Purpose:**
- Store OUR vendor/supplier identifier for multi-tenancy
- Distinguishes OUR offers from MARKETPLACE competitors

**Rules:**

```csharp
// For OUR product offers:
offer.VendorKey = _settings.VendorKey;  // e.g., "our-company"
offer.Shop = Shop.SnappShop;

// For COMPETITOR offers from SnappShop crawl:
offer.VendorKey = null;  // Null = marketplace source
offer.Shop = Shop.SnappShop;
```

**Query Pattern:**
```sql
-- Get OUR offers for pricing decisions:
SELECT * FROM SupplierOffers 
WHERE VendorKey = 'our-company' 
  AND Shop = 0

-- Get COMPETITOR offers for margin analysis:
SELECT * FROM SupplierOffers 
WHERE VendorKey IS NULL 
  AND Shop = 0
```

---

## SECTION 5: DATA FLOW SUMMARY (Visual)

```
SnappShop Crawl
    ?
ProductShopViewModel (DTO)
    ?
Core.SaveDataToDbAsync()
    ?? INSERT Products (legacy, write-only)
    ?? RESOLVE/CREATE VWareProductVariant (by color + warranty)
    ?? INSERT SupplierOffers ? THE SOURCE
         ? VWareProductVariantId (FK)
         ? Shop = SnappShop
         ? Seller, Link, Price, PriceWithDiscount
         ? IsInBox (first seller only)
         ? CrawlerRunId (audit)
    ?
Calculator Pricing Logic
    ?
QUERY: SELECT * FROM SupplierOffers 
       WHERE VWareProductVariantId = @variantId 
         AND Shop = SnappShop
    ?
Pricing Decision (buybox, margin, target price)
    ?
INSERT PurchasePriceSnapshots (pricing snapshot)
```

---

## SECTION 6: VARIANT IDENTITY RULES (DEFINITIVE)

**When to create a new VWareProductVariant:**

```csharp
// Variant identity = (product name, brand, category, color, warranty months)
// If ANY of these differ, it's a NEW variant

var variantKey = GenerateVariantKey(
    productName: "iPhone 15",
    brand: "Apple",
    category: "Mobile",
    color: "Black",           // Color is part of identity
    warrantyMonths: 12        // Warranty months is part of identity
);

// Examples of DIFFERENT variants:
// - iPhone 15 Black 12m warranty  ? iPhone 15 Black 24m warranty
// - iPhone 15 Black 12m warranty  ? iPhone 15 Silver 12m warranty
// - iPhone 15 Apple 12m           ? iPhone 14 Apple 12m
```

**Consequence:**
- One variant can have MANY sellers (rows in SupplierOffers)
- Same seller across variants creates multiple rows
- Supports one-to-many relationship correctly

---

## SECTION 7: BUYBOX LOGIC (DEFINITIVE)

**IsInBox = true means:**
- First seller in enumeration order from SnappShop crawl
- Marketplace's featured/recommended offer
- NOT necessarily the cheapest or best-rated

**Calculator Usage:**
```csharp
var offers = db.SupplierOffers
    .Where(o => o.VWareProductVariantId == variantId && o.Shop == Shop.SnappShop)
    .OrderByDescending(o => o.IsInBox)
    .ThenBy(o => o.Price)
    .ToList();

var buybox = offers.FirstOrDefault(o => o.IsInBox);
var cheapest = offers.First();
var margin = (cheapest.EffectivePrice - ourCost) / cheapest.EffectivePrice;
```

---

## SECTION 8: AUDIT TRAIL & REPRODUCIBILITY

**Every offer must be traceable:**

```sql
SELECT 
    so.Id,
    so.Seller,
    so.Price,
    so.IsInBox,
    c.Title AS CrawlRun,
    c.InsertDateTime AS CrawlTime
FROM SupplierOffers so
INNER JOIN Crawlers c ON so.CrawlerRunId = c.Id
WHERE so.VWareProductVariantId = @variantId
ORDER BY c.InsertDateTime DESC
```

**Result:** Clear audit of which offer came from which crawl run, when.

---

## SECTION 9: MIGRATION CHECKLIST (When Moving Logic)

If moving pricing logic from Products table to SupplierOffers:

- [ ] Update read queries to SELECT FROM SupplierOffers
- [ ] Add WHERE Shop = SnappShop filter
- [ ] Add WHERE CrawlerRunId in (SELECT Id FROM Crawlers WHERE IsActive = 1)
- [ ] Change IsInBox lookup (from position to boolean flag)
- [ ] Remove Products table reads
- [ ] Test with historical crawl runs
- [ ] Validate margin calculations match previous logic
- [ ] Remove Products table writes (after transition period)

---

## FINAL ANSWER: SINGLE SOURCE OF TRUTH

### For Competitor Pricing Decisions:
**SupplierOffers table.**
- All fields needed.
- Latest data queryable by VWareProductVariantId + Shop.
- No JOIN required to Products.
- No manual parsing of color/warranty.
- Audit trail via CrawlerRunId.

### For Product/Variant Identity:
**VWareProductVariants table** (linked via FK).
- Variant identity (color key, warranty months).
- Stability across crawl runs.
- Reusable for all shops.

### For SnappShop Metadata:
**SnappShopProducts table** (reference only).
- Product names, categories.
- Warranty lookup.
- NOT for pricing decisions.

### For Legacy Audit Only:
**Products table** (write-only).
- Raw snapshots.
- Do not read.

---

**Status: FINAL & DECISIVE**  
**No Hypotheticals. No Future Features. Pricing-bot Ready.**
