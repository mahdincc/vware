# DB Contract for VWare Marketplaces

**Migration Status:** New schema is **active in production** (2026-01-31). Calculator reads from `SupplierOffers` (new). Crawler dual-writes to both old and new schemas.

- **Canonical products & variants**: `VWareProducts` and `VWareProductVariants` hold the normalized, vendor-keyed product metadata (title, brand, category, color, warranty) and are the jumping-off point for price resolution. Variants are keyed by `VariantKey` and each one points to its canonical parent product.
- **Marketplace listings**: `MarketplaceListings` stores one row per `(Marketplace, ExternalId, VendorKey)` tuple (e.g., SnappShop product id or Tapsi HSIN + SKU). `MarketplaceListingVariantMap` links each listing to a canonical variant without relying on other marketplaces.
- **Supplier offers & snapshots**: Raw crawled data land in `SupplierOffers` so every supplier/link combination is preserved. Calculator matches by VendorKey (shop + link) only, with no color filtering and warranty bypass for NULL values. After filtering/outlier logic, the calculator writes the chosen price into `PurchasePriceSnapshots`, referencing the winning `SupplierOffer` and tagging the run. Services (Tapsi/Snapp) consume the latest snapshot for the mapped variant to derive their sell prices.
- **Legacy table**: `SupplierOfferPrices` (old schema) is still written by Crawler via dual-write but is no longer the primary read source for Calculator. Will be archived in Phase 5.
- **Calculator success tracking**: `CalculatorSuccessTracking` stores one row per successfully-priced SnappShop product (`SnappShopProductId`, `LastSuccessAtUtc`, `LastPrice`, `LastSupplierKey`, `CalculatorRunId`). Used by Smart Inventory Reset to determine which products lost their prices between runs. Has unique index on `SnappShopProductId` and index on `LastSuccessAtUtc`.

Together these tables let SnappShop and TapsiShop look up the same purchase price via `MarketplaceListing -> MarketplaceListingVariantMap -> VWareProductVariant -> PurchasePriceSnapshots`, without re-crawling or depending on each other's marketplace identifiers.


## Migration Verification Snippets

Run the following SQL (against `VWareDB`) when investigating migration drift:

```sql
-- Pending migrations per database
SELECT [MigrationId]
FROM [dbo].[__EFMigrationsHistory]
ORDER BY [Applied];

-- Ensure BuyBox exists before/after migrations
SELECT COL_LENGTH('dbo.SnappShopProducts', 'BuyBox') AS BuyBoxColumnLength;

-- Confirm canonical tables got created
SELECT [t].[name]
FROM sys.tables AS t
WHERE t.name IN (
    'VWareProducts',
    'VWareProductVariants',
    'MarketplaceListings',
    'MarketplaceListingVariantMap',
    'SupplierOffers',
    'PurchasePriceSnapshots',
    'CalculatorSuccessTracking'
);
```

## EF Tooling (Design-time Factory)

The new factory resolves `ConnectionStrings__DefaultConnection` (or `VWARE_CONNECTION_STRING`) before reading `Client/VWare.Calculator.Service/appsettings.json`, so EF Core CLI can connect without booting `VWare.Calculator.Service`. Run the tooling directly against the persistence project:

```powershell
set ConnectionStrings__DefaultConnection="Server=localhost;Database=VWareDB;Trusted_Connection=True;TrustServerCertificate=True;"
dotnet ef migrations list --project Domains/Persistence --context ApplicationDbContext
dotnet ef database update --project Domains/Persistence --context ApplicationDbContext
```
