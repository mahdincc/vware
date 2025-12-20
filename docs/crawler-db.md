# Crawler Database Contract

## Overview (ERD-style)
- `CrawlerRuns` (1) -> (`CrawlerPages`, `CrawlerNormalizedItems`) (many)
- `CrawlerPages` (1) -> `CrawlerNormalizedItems` (many, optional via `CrawlerPageId`)
- `SupplierOfferPrices` holds the latest canonical price per supplier URL + color + warranty

## Table definitions (crawler pipeline scope)

### CrawlerRuns
- Key: `Id` (Guid)
- Core fields: `Source`, `Shop`, `Status`, `StartedAtUtc`, `CompletedAtUtc`
- Counters: `TotalPages`, `SuccessCount`, `FailureCount`
- Metadata: `RunKey` (optional), `OptionsJson`
- `OptionsJson` stores run metadata:
  - `environment`, `runId`, `correlationId`, `isSmokeRun`, plus crawl settings (source/max/variants)

### CrawlerPages
- Key: `Id` (Guid)
- FKs: `CrawlerRunId`
- Fields: `SourceShop`, `SourceUrl`, `CapturedAtUtc`, `HttpStatusCode`, `ContentType`, `RawHtml`, `RawHash`,
  `ErrorType`, `ErrorMessage`, `ParseWarningsJson`, `FixturePath`

### CrawlerNormalizedItems
- Key: `Id` (Guid)
- FKs: `CrawlerRunId`, optional `CrawlerPageId`
- Fields: `SourceShop`, `SourceUrl`, `ExternalId`, `Title`, `Brand`, `Seller`, `VariantKey`,
  `VariantAttributesJson`, `Price`, `PriceWithDiscount`, `StockStatus`, `Quantity`, `Currency`,
  `CapturedAtUtc`, `RawHash`, `NormalizedHash`, `ParseWarningsJson`

### SupplierOfferPrices
- Key: `Id` (Guid)
- Natural key: `SupplierName`, `SupplierUrl`, `ColorKey`, `WarrantyMonths`
- Fields: `Price`, `Currency`, `LastCrawledAtUtc`, `Status`, `StatusDetail`, `EvidenceHash`

## Write paths
- VWare.Crawler.Service
  - `CrawlerRepository.StartRunAsync` -> `CrawlerRuns` (per shop run)
  - `CrawlerRepository.UpsertPageAsync` -> `CrawlerPages`
  - `CrawlerRepository.UpsertItemAsync` -> `CrawlerNormalizedItems`
  - `SupplierOfferPricePersister.UpsertAsync` -> `SupplierOfferPrices` (canonical rows)
- VWare.Calculator.Service
  - Persists `SupplierOffers`, `VWareProducts`, `VWareProductVariants`, and related canonical tables

## Read paths for Calculator.Service
- Preferred: `SupplierOfferPrices`
  - Use this for the latest supplier prices by URL + color + warranty
  - Filter by `LastCrawledAtUtc` and `Status`
- Alternative: `CrawlerNormalizedItems`
  - Join to `CrawlerRuns` for run-level filtering (Source/Shop/Environment/RunId)
  - Use `CapturedAtUtc` for “latest per URL + variant” selection

### Example selection strategy
1) Choose run scope
   - Filter `CrawlerRuns` by `Source` and optional `OptionsJson` filters (`environment`, `runId`)
2) For each `(SourceShop, SourceUrl, VariantKey)` take the latest `CapturedAtUtc` row
3) Enforce `Price > 0` and `Currency IS NOT NULL`

## Run identity and filtering
- `CrawlerRuns.Id` is the DB-native run identifier (per shop).
- `OptionsJson.runId` matches the run id printed in crawler logs and QA rows.
- `OptionsJson.environment` aligns with `IHostEnvironment.EnvironmentName`.
- Use JSON filtering in SQL (`JSON_VALUE(OptionsJson, '$.runId')`).

## Retention strategy (recommended)
- Keep `CrawlerRuns` for 90 days.
- Keep `CrawlerPages` and `CrawlerNormalizedItems` for 14-30 days (large volume).
- Keep `SupplierOfferPrices` as the canonical latest state (no time-based pruning).

Example purge (SQL Server):
- Delete pages/items older than retention window by joining to `CrawlerRuns.StartedAtUtc`.

## QA operations
- QA Google Sheet is append-only; filter by `RunId` for per-run views.
- When sheet clearing is not available, always slice by `RunId` and `RecordedAt` columns.
