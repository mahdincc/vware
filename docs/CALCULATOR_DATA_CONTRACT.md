# Calculator Data Contract

## Overview

The VWare.Calculator.Service reads supplier prices, applies pricing rules, and outputs calculated sell prices to SnappShop.

**Current mode:** Reads from **new schema** (`SupplierOffers`) via `SupplierOfferReader`. Old schema path (`SupplierOfferPrices`) is retained as fallback.

---

## Input Sources

### 1. Google Sheet (SnappShop Data Model)

| Field | Column Index | Description |
|-------|--------------|-------------|
| Status | SnappShopStatusIndex | "ok" to process |
| SnappShopLink | SnappShopLinkIndex | Product URL for lookup |
| SnappShopColor | SnappShopColorIndex | Primary color (not used for matching in new schema) |
| SnappShopWarranty | SnappShopWarrantyIndex | Warranty months |
| Supplier Links | ShopMappings | Per-supplier link columns |
| Supplier Colors | ShopMappings | Per-supplier color columns |

### 2. Database Tables

| Table | Usage | Schema |
|-------|-------|--------|
| `SupplierOffers` | Supplier prices from Crawler | **New** (primary) |
| `SupplierOfferPrices` | Supplier prices from Crawler | Old (fallback) |
| `SnappShopProducts` | Current marketplace listings | Shared |
| `Products` | BuyBox competitor data | Shared |
| `CalculatorSuccessTracking` | Tracks successfully priced products | New (2026-02-01) |

---

## Dual-Read Architecture

Calculator has two read paths controlled by feature flag `ReadFromNewSchema`:

### New Schema Path (active): `GetPriceListFromNewSchemaAsync`

**File:** `Infrastructure/Price.cs`

**Read via:** `SupplierOfferReader.GetOffersForLinkAsync(shop, normalizedLink)`

**Matching logic:**
- Match by VendorKey (shop + link) only
- **No color filtering** - trust Google Sheet cross-color mappings
- Warranty filtering: bypass when all offers have NULL WarrantyRaw
- Select lowest-price OK offer

```csharp
// New schema: no color filter, match by VendorKey only
var offers = await _offerReader.GetOffersForLinkAsync(shop, normalizedLink);
var filteredOffers = offers; // No color filtering
// Warranty filter (bypassed when all NULL)
```

### Old Schema Path (fallback): `GetPriceListFromCrawlerDBAsync`

**File:** `Infrastructure/Price.cs`

**Query Filter:**
```csharp
.Where(x => x.SupplierName == supplierName &&
            x.SupplierUrl == normalizedLink &&
            x.Status == "OK" &&
            x.Price.HasValue &&
            x.Price > 0)
```

Uses color matching and warranty matching (original behavior).

---

## Data Flow

```
Google Sheet (supplier link + color + warranty)
    |
    v
SupplierOfferReader.GetOffersForLinkAsync(shop, link)
    |
    v
SupplierOffers table (Status='OK', Price>0)
    |
    v
No color filter (trust VendorKey mapping)
    |
    v
Warranty filter (bypass if all NULL)
    |
    v
purchasePrice = lowestPriceOffer.Price
    |
    v
PriceModel.BuyPrice = purchasePrice
    |
    v
Engine.CalculateSnappShopPrice()
```

---

## Skip Reasons (Core.cs)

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
FinalPrice = (PurchasePrice * (1 + MarkupPercent) + FixedCost) / (1 - CommissionPercent)
```

**Constraints:**
- `FinalMargin >= MinimumMarginPercent`
- `FinalPrice >= FloorPrice`
- `FinalPrice <= BuyBox` (to win box)

---

## Key Implementation Files

| File | Purpose |
|------|---------|
| `Infrastructure/Price.cs` | Dual-path price loading, supplier selection |
| `Infrastructure/SupplierOfferReader.cs` | New schema DB queries |
| `Infrastructure/SupplierOfferDto.cs` | DTO for SupplierOffers data |
| `Infrastructure/Core.cs` | Main pipeline orchestration |
| `Infrastructure/SuccessTracker.cs` | DB-backed success tracking (upsert/remove) |
| `Infrastructure/CrawlerLauncher.cs` | Auto-trigger Crawler when prices stale |
| `Infrastructure/SmartInventoryResetter.cs` | Incremental reset logic |
| `Configuration/CalculatorFeatureFlags.cs` | Feature flag for schema selection |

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

### Color Matching (New Schema)
New schema path does **not** filter by color. Cross-color mappings in the Google Sheet are trusted. A SnappShop product with color "blue-dark" can get its price from a supplier offer with color "navy" if they share the same VendorKey link.

### Color Matching (Old Schema)
Old schema path still normalizes and matches colors. Mismatches cause skips.

### Warranty Handling (New Schema)
When all `SupplierOffers` for a link have `WarrantyRaw = NULL`, warranty filtering is bypassed entirely. This is the current state after the Crawler populates WarrantyRaw as NULL.

### BuyBox Dependency
In `OnlyBoxMode`, items without BuyBox competitors skip entirely (can't price to win).

### Inventory Reset (Smart Mode - 2026-02-01)

**Smart Inventory Reset** replaces the old "reset everything" approach:

| Run Type | Behavior | Duration |
|----------|----------|----------|
| First run (empty tracking) | Full reset of all ~5428 products (109 batches of 50, 3s delay) | ~7 min |
| Subsequent runs | Only reset products that lost prices since last run | <1 sec (typically 0 products) |

Controlled by `SmartInventoryReset:Enabled` in appsettings.json. When disabled, falls back to original full reset behavior.

**Success Tracking:** Each successfully priced product is recorded in `CalculatorSuccessTracking` table. After calculations, the system compares current success set with previous run to identify products that lost their prices, and resets only those specific products via `ResetSpecificProductsStockAsync`.

---

## Diagnostic Logging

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

## Auto-Trigger Crawler

Before calculating, Calculator checks if supplier prices are fresh (within 30 minutes) using `CrawlerLauncher.ArePricesFreshAsync()`. If stale, Calculator automatically launches the Crawler service and polls for fresh data.

- Controlled by `CrawlerAutoTrigger:Enabled` in appsettings.json
- Timeout: 35 minutes, poll interval: 30 seconds
- If Crawler fails or times out, Calculator aborts the run
- File: `Infrastructure/CrawlerLauncher.cs`

---

*Last updated: 2026-02-01*
