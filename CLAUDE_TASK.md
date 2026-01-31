# VWare Calculator - Critical Color Matching Fix

## Understanding the Business Logic

### The User's Workflow (Google Sheet):
```
| SnappShop ID | SnappShop Color | Supplier Link              | Supplier Color |
|--------------|-----------------|----------------------------|----------------|
| zzm4Yl       | سبز نئون        | lipak.com/samsung-s25-fe   | نارنجی         |
```

**The user has APPROVED this mapping.** The SnappShop product `zzm4Yl` (green) should get its price from the Lipak link (orange). The colors are DIFFERENT but the mapping is VALID.

### Current Problem:
The Calculator tries to match `SnappShop.Color == SupplierOffer.ColorRaw` which FAILS for approved cross-color mappings.

### Correct Logic:
If a SnappShop ID has a supplier price via `VendorKey` mapping, use that price **regardless of color**.

---

## Your Mission

### Phase 1: Investigate Current Matching Logic

Read these files:
- `Client/VWare.Calculator.Service/Infrastructure/Price.cs` - `GetPriceListFromNewSchemaAsync`
- `Client/VWare.Calculator.Service/Infrastructure/SupplierOfferReader.cs`
- `Client/VWare.Calculator.Service/Infrastructure/Core.cs` - main flow

Find where color matching happens and understand the flow:
```
Google Sheet Row → VendorKey → VWareProducts → VWareProductVariants → SupplierOffers
                                                      ↓
SnappShopProducts (Color) → [WRONG: tries to match color] → FAILS
```

Run this SQL to see the issue:
```sql
-- Products with supplier prices but color mismatch
SELECT 
    ss.ProductId as SnappShopId,
    ss.Color as SnappShopColor,
    so.ColorRaw as SupplierColor,
    so.Price,
    CASE WHEN ss.Color = so.ColorRaw THEN 'MATCH' ELSE 'MISMATCH (but valid!)' END as ColorStatus
FROM SnappShopProducts ss
JOIN VWareProducts p ON p.VendorKey = ss.ProductId
JOIN VWareProductVariants v ON v.ProductId = p.Id
JOIN SupplierOffers so ON so.VWareProductVariantId = v.Id
WHERE so.Status = 'OK' AND so.Price > 0
ORDER BY so.Price DESC;
```

### Phase 2: Fix the Matching Logic

The fix should:
1. **Remove color matching from the new schema path** - trust the VendorKey mapping
2. Match by `VendorKey` (SnappShop ProductId = VWareProducts.VendorKey)
3. Get the best price from ALL SupplierOffers for that VendorKey's variants

**Expected behavior:**
- SnappShop product `zzm4Yl` → Find VWareProducts where `VendorKey = 'zzm4Yl'`
- Get ALL variants for that product
- Get ALL OK SupplierOffers for those variants
- Return the BEST (lowest) price

### Phase 3: Verify the Fix

After implementing:

1. **Build:**
```bash
cd Client/VWare.Calculator.Service
dotnet build
```

2. **Run QA mode:**
```bash
dotnet run -- --qa-mode
```

**Expected results:**
- SUCCESS count should be ~38 (all SnappShop products with supplier prices)
- Previously was 32 (with color matching)

3. **Verify with SQL:**
```sql
-- This should equal the SUCCESS count
SELECT COUNT(DISTINCT ss.ProductId)
FROM SnappShopProducts ss
WHERE EXISTS (
    SELECT 1 
    FROM VWareProducts p 
    JOIN VWareProductVariants v ON v.ProductId = p.Id
    JOIN SupplierOffers so ON so.VWareProductVariantId = v.Id
    WHERE p.VendorKey = ss.ProductId
    AND so.Status = 'OK' AND so.Price > 0
);
```

### Phase 4: Run LIVE Mode

After QA passes:
```bash
dotnet run
```

Check for:
- No 429 rate limit errors
- SUCCESS count matches QA
- SnappShop prices updated

### Phase 5: Iterate Until Complete

**Goal:** Every SnappShop product with at least one supplier price should be updated.

After each run:
```sql
-- Products that SHOULD have been updated
SELECT COUNT(DISTINCT ss.ProductId) as ShouldUpdate
FROM SnappShopProducts ss
WHERE EXISTS (
    SELECT 1 FROM VWareProducts p 
    JOIN VWareProductVariants v ON v.ProductId = p.Id
    JOIN SupplierOffers so ON so.VWareProductVariantId = v.Id
    WHERE p.VendorKey = ss.ProductId AND so.Status = 'OK' AND so.Price > 0
);

-- Compare with Calculator SUCCESS count in logs
```

If SUCCESS < ShouldUpdate, investigate why and fix.

---

## Key Data Relationships

```
Google Sheet:
┌─────────────────────────────────────────────────────────────┐
│ VendorKey | SnappShopId | SupplierLink | SupplierColor     │
│ zzm4Yl    | zzm4Yl      | lipak.com/.. | نارنجی            │
└─────────────────────────────────────────────────────────────┘
                    ↓
Database:
┌─────────────────┐     ┌──────────────────────┐     ┌─────────────────┐
│ VWareProducts   │────▶│ VWareProductVariants │────▶│ SupplierOffers  │
│ VendorKey=zzm4Yl│     │ ColorKey=نارنجی      │     │ Price=84999000  │
└─────────────────┘     └──────────────────────┘     │ Status=OK       │
                                                      └─────────────────┘
                    ↓
┌─────────────────────────┐
│ SnappShopProducts       │
│ ProductId=zzm4Yl        │  ← Match by VendorKey, NOT by color!
│ Color=سبز نئون          │
└─────────────────────────┘
```

---

## Expected Outcomes

| Metric | Before Fix | After Fix |
|--------|------------|-----------|
| Color matching | Required | Not required |
| SUCCESS count | 32 | ~38 |
| Products updated | Partial | All with prices |

---

## Rollback

If issues occur:
```json
// VWare.Calculator.Service/appsettings.json
{ "FeatureFlags": { "ReadFromNewSchema": false } }
```

---

## Files to Modify

1. `Infrastructure/Price.cs` - `GetPriceListFromNewSchemaAsync()` - remove/bypass color matching
2. `Infrastructure/SupplierOfferReader.cs` - query by VendorKey without color filter
3. Possibly `Infrastructure/Core.cs` if color matching happens there

## Success Criteria

- [ ] Calculator QA: ~38 SUCCESS (was 32)
- [ ] Calculator LIVE: ~38 SUCCESS
- [ ] All SnappShop products with supplier prices updated in SnappShop
- [ ] No build errors
