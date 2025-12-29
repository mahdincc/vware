# Calculator Data Contract

## Overview

The VWare.Calculator.Service reads supplier prices from `dbo.SupplierOfferPrices`, applies pricing rules, and outputs calculated sell prices.

---

## Input Sources

### 1. Google Sheet (SnappShop Data Model)

| Field | Column Index | Description |
|-------|--------------|-------------|
| Status | SnappShopStatusIndex | "ok" to process |
| SnappShopLink | SnappShopLinkIndex | Product URL for lookup |
| SnappShopColor | SnappShopColorIndex | Primary color for matching |
| SnappShopWarranty | SnappShopWarrantyIndex | Warranty months |
| Supplier Links | ShopMappings | Per-supplier link columns |
| Supplier Colors | ShopMappings | Per-supplier color columns |

### 2. Database Tables

| Table | Usage |
|-------|-------|
| `SupplierOfferPrices` | Supplier prices from Crawler |
| `SnappShopProducts` | Current marketplace listings |
| `Products` | BuyBox competitor data |

---

## Price Loading: GetPriceListFromCrawlerDBAsync

**File:** `Infrastructure/Price.cs:485-705`

**Query Filter:**
```csharp
.Where(x => x.SupplierName == supplierName &&
            x.SupplierUrl == normalizedLink &&
            x.Status == "OK" &&
            x.Price.HasValue &&
            x.Price > 0)
```

**Key Point:** Only `Status='OK'` rows with positive prices are used.

### Data Flow

```
SupplierOfferPrices.Price (DB decimal column)
    ↓
purchasePrice = (long)selectedOffer.Price.Value
    ↓
PriceModel.BuyPrice = purchasePrice
    ↓
Core.cs reads kv.Value.BuyPrice
    ↓
Engine.CalculateSnappShopPrice()
```

**Note:** `BuyPrice` is a **PriceModel property**, not a database column. The code correctly reads `Price` from DB and maps it to `BuyPrice` in memory.

---

## Skip Reasons (Core.cs:1370-1417)

| Counter | Condition | Meaning |
|---------|-----------|---------|
| `skipNoPriceList` | `priceList == null` | No supplier data row |
| `skipEmptyLink` | Empty SnappShop link | Sheet row has no link |
| `skipNoSupplierPrices` | No `BuyPrice > 0` | No usable supplier price |
| `skipNoEngine` | `enginePric == null` | Calculation failed |
| `skipNoProductBox` | No BuyBox competitor | Can't price against market |
| `skipFloorPriceHigh` | Floor > BuyBox | Would violate margin |
| `skipZeroPrice` | `mainPrice <= 0` | Calculated price is zero |
| `skipNoSnappProduct` | Product not in DB | Can't update SnappShop |

---

## Pricing Formula

```
FinalPrice = (PurchasePrice × (1 + MarkupPercent) + FixedCost) / (1 - CommissionPercent)
```

**Constraints:**
- `FinalMargin >= MinimumMarginPercent`
- `FinalPrice >= FloorPrice`
- `FinalPrice <= BuyBox` (to win box)

---

## QA Output Mapping

| QA Column | Source | Meaning |
|-----------|--------|---------|
| SupplierName | Best supplier | Selected supplier shop |
| SupplierPrice | PriceModel.BuyPrice | Purchase price from supplier |
| FinalPrice | Engine result | Calculated sell price |
| WinBuyBox | Comparison | Can win against competitors |
| ErrorFlag | Skip reason | Why item was skipped |

### ErrorFlag Codes

| Code | Meaning |
|------|---------|
| `NO_PRICE_CANDIDATE` | No supplier with usable price |
| `NO_STATUS_OK_PRICE` | Supplier data exists but Status != 'OK' |
| `NO_PRODUCT_MAPPING` | Product not found in SnappShopProducts |
| `CALC_EXCEPTION:<msg>` | Calculation error |
| `SUPPLIER_STATUS:<status>` | Non-OK supplier status detail |

---

## Consistency Requirements

1. **QA = Real Mode**: QA output must exactly match what real mode would push
2. **Clear Error Flags**: If skipped, ErrorFlag explains why
3. **No Stale Values**: If calculation fails, clear previous QA values
4. **DB Truth**: All decisions traceable to current DB state

---

## Known Behaviors

### Status Filter Strictness
Calculator only uses `Status='OK'` rows. If Crawler wrote `NOT_FOUND` or `DUPLICATE_SKIPPED`, those prices are invisible to Calculator.

### Color Matching
Both Crawler and Calculator normalize colors. Mismatches at either stage cause skips.

### BuyBox Dependency
In `OnlyBoxMode`, items without BuyBox competitors skip entirely (can't price to win).

---

## Diagnostic Logging (Added)

**Summary logged at end of each run:**
```
=== CALCULATOR RUN SUMMARY ===
Total items processed: N
Skip reasons:
  - NoPriceList: X
  - EmptyLink: X
  - NoSupplierPrices: X
  - NoEngine: X
  - NoProductBox: X
  - FloorPriceHigh: X
  - ZeroPrice: X
  - NoSnappProduct: X
SUCCESS count: X
=== END SUMMARY ===
```

This helps identify where items are dropping out of the pipeline.
