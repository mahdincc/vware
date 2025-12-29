# SnappShop Crawler ? DTO ? DB Flow Analysis

## Current Architecture Overview

The VWare system has a **multi-layered crawling architecture** for SnappShop competitor offers:

### Layer 1: Data Extraction (Crawler Service)
- **SnappShopProvider** (`Services/Crawler/Providers/SnappShopProvider.cs`)
  - Implements `IShopFactory` interface
  - Main entry: `GetDataAsync(string url)` ? returns `List<ProductShopViewModel>`
  - Supports two modes: **API mode** and **Selenium mode** (via `CrawlerOptions.Method`)
  - Currently handles product pages like `https://snappshop.ir/product/snp-XXXXXXXX`
  - Returns **one ProductShopViewModel per seller offer** (all sellers on page)

### Layer 2: DTO Contract (Shared)
- **ProductShopViewModel** (`Domains/Domains/ViewModels/ProductShopViewModel.cs`)
  - 18 properties: Link, Name, EnName, Category, Brand, Warranty, Guarantee, PartNumber, Status, Seller, SellerLink, DeliveryType, Color, Price, PriceWithDiscount, PriceDiscountPercent, PriceUnit, IsInBox
  - Represents ONE seller's offer for ONE product variant
  - Used as bridge between crawler and persistence

### Layer 3: Calculator Orchestration (Worker Service)
- **Worker** (`Client/VWare.Calculator.Service/Worker.cs`)
  - BackgroundService running on schedule
  - Calls `_core.RunSnappShopUpdateAsync()` at interval
  - Reads Google Sheets configuration for products to price
  - Orchestrates crawling + variant resolution + persistence

### Layer 4: Persistence (Calculator Service)
- **Core.SaveDataToDbAsync()** (`Client/VWare.Calculator.Service/Infrastructure/Core.cs`, lines 770√888)
  - Reads cached crawl results: `_cache.GetAll<List<ProductShopViewModel>>()`
  - For each `ProductShopViewModel`:
    1. Creates/updates `Product` entity (legacy table)
    2. Resolves/creates `VWareProductVariant` via `ResolveOrCreateVariantAsync()`
    3. Creates `SupplierOffer` entity (canonical competitor offers table)
  - Both `Product` and `SupplierOffer` linked to same `Crawler` run record

### Layer 5: Database Schema

#### Table: `Products` (Legacy)
- **Purpose**: Raw crawl output snapshot per seller
- **Key Columns**: Link, Name, Seller, Color, Price, PriceWithDiscount, DeliveryType, Warranty, IsInBox, CrawlerId
- **Lifecycle**: One row per (seller+price+timestamp)

#### Table: `SupplierOffers` (Canonical)
- **Purpose**: Cleaned, normalized competitor offers for pricing decisions
- **Key Columns**:
  - `VWareProductVariantId` (FK to VWareProductVariants)
  - `Shop` (enum: SnappShop, etc.)
  - `Seller`, `Link`, `ColorRaw`, `WarrantyRaw`
  - `Price`, `PriceWithDiscount` (decimal, not int)
  - `IsInBox`, `CanGetBox`
  - `CrawlerRunId` (FK to Crawlers run record)
- **Lifecycle**: One row per (variant+seller) per crawl run

#### Table: `VWareProductVariants` (Canonical)
- **Purpose**: Internal product variant identity
- **Key Columns**:
  - `ProductId` (FK to VWareProducts)
  - `ColorKey` (normalized color)
  - `WarrantyMonths` (parsed from warranty text)
  - `VariantKey` (composite stable identifier)

#### Table: `Crawlers` (Run tracking)
- **Purpose**: Track each crawl execution
- **Key Columns**: Title, IsActive, IsSystemic, InsertDateTime
- **Lifecycle**: One row per crawl run; only one marked IsActive at a time

---

## Current Flow (Simplified)

```
???????????????????????????????????????????????????????
? 1. CRAWL EXTRACTION                                 ?
?    SnappShopProvider.GetDataAsync(url)              ?
?    Input:  Product URL (snp-XXXXXXXX)               ?
?    Output: List<ProductShopViewModel>               ?
?            (1 DTO per seller offer)                 ?
???????????????????????????????????????????????????????
                   ? returns [offer1, offer2, offer3...]
                   ?
???????????????????????????????????????????????????????
? 2. CACHING & ORCHESTRATION                          ?
?    Worker.ExecuteAsync() ? RunSnappShopUpdateAsync()?
?    Reads Google Sheets for product URLs             ?
?    Caches results in memory                         ?
???????????????????????????????????????????????????????
                   ? cache stores [URL -> List<DTO>]
                   ?
???????????????????????????????????????????????????????
? 3. PERSISTENCE                                      ?
?    Core.SaveDataToDbAsync()                         ?
?    For each ProductShopViewModel:                   ?
?      1. Insert to Products table (legacy)           ?
?      2. Resolve/Create VWareProductVariant          ?
?      3. Insert to SupplierOffers table (canonical)  ?
???????????????????????????????????????????????????????
                   ? writes [Products, SupplierOffers]
                   ?
???????????????????????????????????????????????????????
? 4. CALCULATOR USAGE                                 ?
?    Price calculation logic uses SupplierOffers      ?
?    for:                                             ?
?    - Buybox detection (IsInBox = true)              ?
?    - Price comparison vs competitors                ?
?    - Margin calculation                             ?
???????????????????????????????????????????????????????
```

---

## Files Involved (Responsibility Matrix)

| File Path | Module | Responsibility | Status |
|-----------|--------|-----------------|--------|
| `Services/Crawler/Providers/SnappShopProvider.cs` | Crawler | Extract offers from URL; returns ProductShopViewModel list | **ACTIVE** |
| `Services/Crawler/Models/Shops/SnappShopModel.cs` | Crawler | JSON DTO for SnappShop API response | **ACTIVE** (API mode) |
| `Services/Crawler/Base/BaseProvider.cs` | Crawler | Base class for providers; Selenium init | **ACTIVE** (Selenium mode) |
| `Domains/Domains/ViewModels/ProductShopViewModel.cs` | Shared | Bridge DTO between crawler and persistence | **ACTIVE** |
| `Domains/Domains/SupplierOffer.cs` | Domains | Entity model for canonical offers table | **ACTIVE** |
| `Domains/Domains/Product.cs` | Domains | Entity model for legacy products table | **LEGACY** (still written, may not be read) |
| `Domains/Domains/VWareProductVariant.cs` | Domains | Entity model for canonical variant identity | **ACTIVE** |
| `Domains/Domains/Crawler.cs` | Domains | Entity model for crawl run tracking | **ACTIVE** |
| `Client/VWare.Calculator.Service/Worker.cs` | Calculator | BackgroundService entry point; orchestrates crawls | **ACTIVE** |
| `Client/VWare.Calculator.Service/Infrastructure/Core.cs` | Calculator | Crawl execution, variant resolution, persistence | **ACTIVE** |
| `Client/VWare.Calculator.Service/Infrastructure/CacheService.cs` | Calculator | In-memory cache for crawl results | **ACTIVE** |
| `Client/VWare.Crawler.Service/Execution/CrawlPipeline.cs` | Crawler Service | Pipeline orchestration for Crawler.Service | **ACTIVE** (separate service) |
| `Domains/Persistence/Migrations/*` | Persistence | EF Core schema definitions | **ACTIVE** |

---

## Key Findings

### 1. **Dual Persistence Strategy**
- ? `Products` table: Legacy raw snapshot (still written by `SaveDataToDbAsync()`)
- ? `SupplierOffers` table: Modern canonical competitor offers (linked to `VWareProductVariant`)
- **Status**: Both active; SupplierOffers is the source of truth for pricing

### 2. **Variant Identity**
- Resolved by `ResolveOrCreateVariantAsync()` using tuple: `(ProductId, ColorKey, WarrantyMonths)`
- `ColorKey`: Normalized from raw color (lowercase, whitespace trimmed)
- `WarrantyMonths`: Parsed from warranty text via regex
- **Status**: Deterministic, stable across runs

### 3. **Buybox Detection**
- Currently: **First seller in enumeration order** marked as `IsInBox=true`
- **Status**: Based on crawler ordering, not marketplace ranking

### 4. **Data Freshness**
- In-memory cache stores full crawl results per URL
- No explicit TTL; cached for entire run duration
- **Status**: Fresh data per run cycle

### 5. **Delivery Types**
- Stored as raw strings (e.g., "г≤с│яс", "зго?")
- **Status**: No structured flags; plain text storage

### 6. **Missing External IDs**
- SnappShop provides: `vendor_id`, `variation_id`, `vendor_product_info_id`
- Currently captured: **NONE** (only generic product URL)
- **Status**: External IDs not persisted; limits future integrations

---

## What Works Well

1. ? **Separation of concerns**: Crawler, DTO, Persistence are cleanly separated
2. ? **Multi-shop support**: Framework handles Divar, Gooshi, TapsiShop, etc.
3. ? **Variant canonicalization**: Unique variant identity enables dedup
4. ? **Run tracking**: Each crawl creates audit trail via `Crawler` record
5. ? **Caching**: In-memory cache prevents redundant re-crawls within run

---

## What Needs Improvement

1. ?? **No external ID storage**: SnappShop IDs not linked to internal variants
2. ?? **Brittleness**: Selenium mode parses by newline index (fragile)
3. ?? **Limited shipping types**: Only "г≤с│яс" and "зго?" supported (no flags, no extensibility)
4. ?? **Warranty parsing**: Regex-based; no fallback if format changes
5. ?? **No stock quantity**: SnappShop provides stock; not persisted
6. ?? **No seller rating**: SnappShop provides ratings; not persisted
7. ?? **Single discount format**: Only percentage-based; no other discount types
8. ?? **All-or-nothing persistence**: If one offer fails, entire batch may be affected

---

## Recommendation: Scope for Enhancement

Based on business requirement: *"crawl ALL competitor offers visible on a SnappShop product page, for pricing decisions"*

The system currently does crawl all sellers per product, but needs enhancements in:

1. **Completeness**: Capture external IDs + stock + ratings for deeper analysis
2. **Resilience**: Improve error handling per-offer (not all-or-nothing)
3. **Extensibility**: Shipping types and warranty parsing need structured approach
4. **Queryability**: Add indexes/views for fast price comparison queries

---

## Next Steps (When Ready to Code)

1. **Extend SupplierOffer entity** with missing fields (external IDs, stock, rating, shipping flags)
2. **Add database migration** to expand schema
3. **Enhance SnappShopProvider** to extract and return full data set
4. **Improve variant resolution** logic if color+warranty not sufficient
5. **Add tests** for edge cases (missing data, format variations)

---

**Summary**: The architecture is sound. The flow is clear. The pain points are known. Ready for targeted enhancements.
