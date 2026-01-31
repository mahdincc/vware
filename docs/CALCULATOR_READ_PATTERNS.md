# CALCULATOR READ PATTERNS � DEFINITIVE IMPLEMENTATION GUIDE

**These are the ONLY patterns Calculator should use to query competitor data.**

> **Implementation Note (2026-01-31):** The actual Calculator uses `SupplierOfferReader.GetOffersForLinkAsync()` to read from `SupplierOffers`. The new schema path matches by shop + link only (no color filter), with warranty bypass when all values are NULL. The patterns below are reference patterns for direct DB queries. See `CALCULATOR_DATA_CONTRACT.md` for the current dual-read architecture.

---

## Pattern 1: Get All Competitor Offers for a Variant

### Use Case: Price comparison, margin analysis, buybox identification

```csharp
// In Calculator.Price or similar service:
public async Task<List<CompetitorOffer>> GetSnappShopCompetitorOffersAsync(
    Guid variantId, 
    ApplicationDbContext db)
{
    var offers = await db.SupplierOffers
        .AsNoTracking()
        .Where(o => o.VWareProductVariantId == variantId
                 && o.Shop == Shop.SnappShop)
        .OrderByDescending(o => o.IsInBox)      // Buybox first
        .ThenBy(o => o.Price)                    // Then by price
        .Select(o => new CompetitorOffer
        {
            Seller = o.Seller,
            Link = o.Link,
            Price = o.Price,
            PriceWithDiscount = o.PriceWithDiscount,
            EffectivePrice = o.PriceWithDiscount ?? o.Price,
            IsInBox = o.IsInBox,
            ColorRaw = o.ColorRaw,
            WarrantyRaw = o.WarrantyRaw,
            CrawlTime = o.InsertDateTime
        })
        .ToListAsync();

    return offers;
}
```

**Key points:**
- Filter by `VWareProductVariantId` (links to canonical variant)
- Filter by `Shop == SnappShop`
- NO WHERE on date/time (use latest active Crawlers)
- NO JOIN to Products table
- NO parsing of warranty or color

---

## Pattern 2: Get Buybox Price Only

### Use Case: Quick target price lookup

```csharp
public async Task<decimal?> GetSnappShopBuyboxPriceAsync(
    Guid variantId, 
    ApplicationDbContext db)
{
    var buyboxPrice = await db.SupplierOffers
        .AsNoTracking()
        .Where(o => o.VWareProductVariantId == variantId
                 && o.Shop == Shop.SnappShop
                 && o.IsInBox == true)
        .Select(o => o.PriceWithDiscount ?? o.Price)
        .FirstOrDefaultAsync();

    return buyboxPrice;
}
```

**Result:** Single decimal value (effective price of buybox offer).

---

## Pattern 3: Get Cheapest Competitor Price

### Use Case: Floor price for margin calculation

```csharp
public async Task<decimal?> GetSnappShopCheapestPriceAsync(
    Guid variantId, 
    ApplicationDbContext db)
{
    var cheapest = await db.SupplierOffers
        .AsNoTracking()
        .Where(o => o.VWareProductVariantId == variantId
                 && o.Shop == Shop.SnappShop)
        .Select(o => o.PriceWithDiscount ?? o.Price)
        .MinAsync();

    return cheapest == decimal.Zero ? null : (decimal?)cheapest;
}
```

**Result:** Lowest effective price across all sellers.

---

## Pattern 4: Get Offers with Audit Trail

### Use Case: Debugging, validating pricing decisions

```csharp
public async Task<List<CompetitorOfferWithAudit>> GetSnappShopOffersWithAuditAsync(
    Guid variantId, 
    ApplicationDbContext db)
{
    var offers = await db.SupplierOffers
        .AsNoTracking()
        .Include(o => o.VWareProductVariant)
        .Where(o => o.VWareProductVariantId == variantId
                 && o.Shop == Shop.SnappShop)
        .Select(o => new CompetitorOfferWithAudit
        {
            Seller = o.Seller,
            Price = o.Price,
            EffectivePrice = o.PriceWithDiscount ?? o.Price,
            IsInBox = o.IsInBox,
            CrawlerRunId = o.CrawlerRunId,
            CrawledAt = o.InsertDateTime
        })
        .OrderBy(o => o.CrawledAt)
        .ToListAsync();

    return offers;
}
```

**Result:** Full offer list with crawl metadata for reproducibility.

---

## Pattern 5: Compare Our Price vs Competitors

### Use Case: Calculate margin, competitive positioning

```csharp
public async Task<PricingAnalysis> AnalyzeSnappShopCompetitionAsync(
    Guid variantId,
    decimal ourCost,
    decimal targetMarginPercent,
    ApplicationDbContext db)
{
    // Get competitor offers
    var competitors = await db.SupplierOffers
        .AsNoTracking()
        .Where(o => o.VWareProductVariantId == variantId
                 && o.Shop == Shop.SnappShop
                 && o.VendorKey == null)  // Only marketplace competitors
        .ToListAsync();

    if (!competitors.Any())
        return new PricingAnalysis { HasCompetitors = false };

    var buybox = competitors.FirstOrDefault(o => o.IsInBox);
    var cheapest = competitors.Min(o => o.PriceWithDiscount ?? o.Price);
    var average = competitors.Average(o => (decimal)(o.PriceWithDiscount ?? o.Price));

    var analysis = new PricingAnalysis
    {
        HasCompetitors = true,
        BuyboxPrice = buybox?.PriceWithDiscount ?? buybox?.Price,
        CheapestPrice = cheapest,
        AveragePrice = average,
        CompetitorCount = competitors.Count,
        BuyboxSeller = buybox?.Seller,
        
        // Pricing recommendation
        TargetPrice = cheapest * (1 + targetMarginPercent / 100),
        Margin = (cheapest - ourCost) / cheapest * 100
    };

    return analysis;
}
```

**Result:** Data-driven pricing decision based on competitor landscape.

---

## Pattern 6: Distinguish Our Offers from Competitors

### Use Case: Dashboard, competitor matrix

```csharp
public async Task<(List<SupplierOffer> Ours, List<SupplierOffer> Competitors)> 
    GetSnappShopOffersAsync(
    Guid variantId,
    string ourVendorKey,
    ApplicationDbContext db)
{
    var all = await db.SupplierOffers
        .AsNoTracking()
        .Where(o => o.VWareProductVariantId == variantId
                 && o.Shop == Shop.SnappShop)
        .ToListAsync();

    var ours = all.Where(o => o.VendorKey == ourVendorKey).ToList();
    var competitors = all.Where(o => o.VendorKey == null).ToList();

    return (ours, competitors);
}
```

**Result:** Separate lists for internal logic vs. competitor tracking.

---

## Pattern 7: Get Latest Crawl Data Only

### Use Case: Ensure freshness (optional, if you need explicit date filtering)

```csharp
public async Task<List<SupplierOffer>> GetLatestSnappShopOffersAsync(
    Guid variantId,
    int hoursMaxAge = 24,
    ApplicationDbContext db)
{
    var cutoff = DateTime.UtcNow.AddHours(-hoursMaxAge);

    var offers = await db.SupplierOffers
        .AsNoTracking()
        .Where(o => o.VWareProductVariantId == variantId
                 && o.Shop == Shop.SnappShop
                 && o.InsertDateTime >= cutoff)
        .ToListAsync();

    return offers;
}
```

**Note:** Usually not needed if Crawlers.IsActive logic is enforced. Use only for explicit recency checks.

---

## ANTI-PATTERNS: DO NOT DO THIS

### ? Anti-Pattern 1: Reading from Products Table

```csharp
// WRONG:
var products = db.Products
    .Where(p => p.Link.Contains("snappshop.ir"))
    .ToList();
```

**Why:** Products is legacy. SupplierOffers is the source of truth.

---

### ? Anti-Pattern 2: Parsing Warranty at Query Time

```csharp
// WRONG:
var offers = db.SupplierOffers
    .AsEnumerable()  // Bringing to memory
    .Where(o => int.Parse(Regex.Match(o.WarrantyRaw, @"\d+").Value) == 12)
    .ToList();
```

**Why:** Warranty months are already parsed in `VWareProductVariants.WarrantyMonths`. Use variant lookups.

---

### ? Anti-Pattern 3: Assuming Position = Ranking

```csharp
// WRONG:
var firstSeller = db.SupplierOffers
    .Where(o => o.VWareProductVariantId == variantId
             && o.Shop == Shop.SnappShop)
    .FirstOrDefault();  // Order not guaranteed!
var isRanked1st = /* assume position means rank */;
```

**Why:** Use `IsInBox` boolean flag, not position. Position is insertion order.

---

### ? Anti-Pattern 4: Joining to Products

```csharp
// WRONG:
var offers = db.SupplierOffers
    .Include(o => o.VWareProductVariant.Product)  // Products table indirectly
    .Where(...)
    .ToList();
```

**Why:** No need for Product table in pricing queries. VWareProductVariant is sufficient.

---

### ? Anti-Pattern 5: Writing SupplierOffers Directly

```csharp
// WRONG:
db.SupplierOffers.Add(new SupplierOffer { ... });
await db.SaveChangesAsync();
```

**Why:** Only Core.SaveDataToDbAsync() should write SupplierOffers. Use the crawler pipeline.

---

## TESTING: Verify Your Queries

### Test 1: Variant Lookup Returns Offers

```csharp
[Fact]
public async Task GetCompetitorOffers_ReturnsSnappShopOnly()
{
    // Arrange
    var variantId = Guid.NewGuid();
    var offer = new SupplierOffer
    {
        VWareProductVariantId = variantId,
        Shop = Shop.SnappShop,
        Seller = "TaPlaa",
        Price = 1000000,
        IsInBox = true
    };
    db.SupplierOffers.Add(offer);
    await db.SaveChangesAsync();

    // Act
    var result = await GetSnappShopCompetitorOffersAsync(variantId, db);

    // Assert
    Assert.Single(result);
    Assert.Equal("TaPlaa", result.First().Seller);
    Assert.True(result.First().IsInBox);
}
```

---

### Test 2: Buybox Is Always First

```csharp
[Fact]
public async Task GetCompetitorOffers_BuyboxFirst()
{
    // Arrange: Multiple offers for same variant
    var variantId = Guid.NewGuid();
    db.SupplierOffers.AddRange(
        new SupplierOffer { VWareProductVariantId = variantId, Shop = Shop.SnappShop, 
                           Seller = "S1", Price = 1000000, IsInBox = false },
        new SupplierOffer { VWareProductVariantId = variantId, Shop = Shop.SnappShop,
                           Seller = "S2", Price = 900000, IsInBox = true }  // Buybox is cheaper
    );
    await db.SaveChangesAsync();

    // Act
    var result = await GetSnappShopCompetitorOffersAsync(variantId, db);

    // Assert
    Assert.Equal("S2", result.First().Seller);  // Buybox first regardless of price
    Assert.Equal("S1", result.Last().Seller);
}
```

---

### Test 3: Products Table Ignored

```csharp
[Fact]
public async Task GetCompetitorOffers_DoesNotReadProductsTable()
{
    // Arrange: Create offer in SupplierOffers AND Product tables
    var variantId = Guid.NewGuid();
    db.SupplierOffers.Add(new SupplierOffer { ... VWareProductVariantId = variantId ... });
    db.Products.Add(new Product { ... });
    await db.SaveChangesAsync();

    // Act
    var result = await GetSnappShopCompetitorOffersAsync(variantId, db);

    // Assert: Only SupplierOffers is read, Products is ignored
    Assert.NotEmpty(result);  // From SupplierOffers
    Assert.DoesNotContain(result, r => r.Id == productEntity.Id);  // Not from Products
}
```

---

## Summary: What Your Calculator Must Do

1. **Read from:** `SupplierOffers` only
2. **Filter by:** `VWareProductVariantId` + `Shop = SnappShop`
3. **Extract signals:** `IsInBox` (buybox), `Price`/`PriceWithDiscount` (competitor price)
4. **Join to:** `VWareProductVariants` only (for variant metadata)
5. **Ignore:** `Products` table entirely

**That's the complete contract. Follow it. Trust it. Build on it.**
