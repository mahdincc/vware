# Crawler DB Checklist

## Connection strings and precedence
- Crawler service (VWare.Crawler.Service) uses:
  - CLI override: `--connectionString`
  - `Client/VWare.Crawler.Service/appsettings.json` -> `ConnectionStrings:DefaultConnection`
  - Environment: `VWARE_CRAWLER_ConnectionStrings__DefaultConnection` (preferred)
  - Environment: `ConnectionStrings__DefaultConnection` (standard .NET fallback)
  - Environment: `VWARE_CRAWLER_CONNECTION_STRING` or `VWARE_CONNECTION_STRING` (design-time factory fallback)
- Calculator service (VWare.Calculator.Service) uses:
  - `Client/VWare.Calculator.Service/appsettings.json` -> `ConnectionStrings:DefaultConnection`
  - Environment: `ConnectionStrings__DefaultConnection`

## Required SQL Server permissions
- For migrations/initialization:
  - Create database (or pre-create `VWareCrawlerDB`)
  - `db_owner` on `VWareCrawlerDB` (or `db_ddladmin` + `db_datareader` + `db_datawriter`)
- For runtime writes:
  - `db_datareader`
  - `db_datawriter`

## Required tables and indexes (crawler write path)
- `CrawlerRuns`
  - PK: `Id`
  - Indexes: `UX_CrawlerRuns_RunKey`, `IX_CrawlerRuns_Shop_StartedAtUtc`
- `CrawlerPages`
  - PK: `Id`
  - Indexes: `IX_CrawlerPages_CrawlerRunId`, `IX_CrawlerPages_SourceShop_SourceUrl`, `IX_CrawlerPages_RawHash`
- `CrawlerNormalizedItems`
  - PK: `Id`
  - Indexes: `UX_CrawlerNormalizedItems_SourceShop_Url_VariantKey`, `IX_CrawlerNormalizedItems_CrawlerRunId`,
    `IX_CrawlerNormalizedItems_CrawlerPageId`, `IX_CrawlerNormalizedItems_SourceShop_ExternalId`, `IX_CrawlerNormalizedItems_NormalizedHash`
- `SupplierOfferPrices`
  - PK: `Id`
  - Index: `UX_SupplierOfferPrices_CanonicalKey`

## Required tables for calculator consumption
- **Primary read path (new schema):** `SupplierOffers` via `SupplierOfferReader`
  - No color filtering (trust VendorKey mapping from Google Sheet)
  - Warranty bypass when all WarrantyRaw values are NULL
  - Enabled by `FeatureFlags.ReadFromNewSchema = true`
- **Fallback read path (old schema):** `SupplierOfferPrices` with color + warranty matching
- Canonical tables created by existing migrations:
  - `SupplierOffers`, `VWareProducts`, `VWareProductVariants`, `SnappShopProducts`, `MarketplaceListings`, `MarketplaceListingVariantMaps`, `PurchasePriceSnapshots`, `SupplierPriceEvents`, `CrawlAttempts`

## Migration commands (solution root)
- List migrations:
  - `dotnet ef migrations list --project Domains/Persistence --startup-project Client/VWare.Crawler.Service`
- Apply migrations to VWareCrawlerDB:
  - `dotnet ef database update --project Domains/Persistence --startup-project Client/VWare.Crawler.Service`

## Smoke validation steps
1) Run:
   - `dotnet run -c Release --project Client/VWare.Crawler.Service/VWare.Crawler.Service.csproj -- --source Live --smoke --max 50`
2) Verify DB rows:
   - `SELECT TOP 10 * FROM CrawlerRuns ORDER BY StartedAtUtc DESC;`
   - `SELECT TOP 10 * FROM CrawlerPages ORDER BY CapturedAtUtc DESC;`
   - `SELECT TOP 10 * FROM CrawlerNormalizedItems ORDER BY CapturedAtUtc DESC;`

## Notes
- `CrawlerRuns.OptionsJson` stores per-run metadata (Environment, RunId, CorrelationId, IsSmokeRun) for filtering.
- QA sheets are append-only; operational filtering should use RunId (see `docs/crawler-db.md`).
