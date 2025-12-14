# DB Contract for VWare Marketplaces

- **Canonical products & variants**: `VWareProducts` and `VWareProductVariants` hold the normalized, vendor-keyed product metadata (title, brand, category, color, warranty) and are the jumping-off point for price resolution. Variants are keyed by `VariantKey` and each one points to its canonical parent product.
- **Marketplace listings**: `MarketplaceListings` stores one row per `(Marketplace, ExternalId, VendorKey)` tuple (e.g., SnappShop product id or Tapsi HSIN + SKU). `MarketplaceListingVariantMap` links each listing to a canonical variant without relying on other marketplaces.
- **Supplier offers & snapshots**: Raw crawled data land in `SupplierOffers` so every supplier/link combination is preserved. After filtering/outlier logic, the calculator writes the chosen price into `PurchasePriceSnapshots`, referencing the winning `SupplierOffer` and tagging the run. Services (Tapsi/Snapp) consume the latest snapshot for the mapped variant to derive their sell prices.

Together these tables let SnappShop and TapsiShop look up the same purchase price via `MarketplaceListing -> MarketplaceListingVariantMap -> VWareProductVariant -> PurchasePriceSnapshots`, without re-crawling or depending on each other’s marketplace identifiers.
