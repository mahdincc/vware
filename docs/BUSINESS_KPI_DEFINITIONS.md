# VWare Business KPI Definitions

> Master document defining all measurable KPIs across the VWare platform.
> Each KPI has a unique identifier, measurable metric, target threshold, data source, and ownership.

---

## 1. Crawler KPIs

These KPIs measure the health and completeness of every crawl run executed by `VWare.Crawler.Service`.

| ID | KPI Name | Metric | Target | Data Source | Owner |
|----|----------|--------|--------|-------------|-------|
| C1 | SnappShop ID Matching | % of RDM rows where SnappShopId resolves to a valid variant with Link + Color + Warranty | 100% | `CrawlRunKpiSnapshot.MatchRate` | Crawler Service |
| C2 | Zero Technical Errors | % of supplier URLs crawled without HTTP / parsing / timeout errors | > 99% | `CrawlRunKpiSnapshot.ErrorRate` | Crawler Service |
| C3 | Full Data Capture | % of crawled items persisted to VWareCrawlDB (both `CrawlerPages` and `CrawlerNormalizedItems` schemas) | 100% | `CrawlRunKpiSnapshot.PersistenceRate` | Crawler Service |
| C4 | QA Sheet Accuracy | % of crawled attempts written to CrawlerQA Google Sheet with all required fields | 100% | `CrawlRunKpiSnapshot.QaAccuracy` | Crawler Service |
| C5 | New Supplier Onboarding Guide | Step-by-step documentation exists for adding a new supplier to the crawl pipeline | Yes/No | `docs/HOW_TO_ADD_NEW_SUPPLIER.md` | Engineering |

### C1 - SnappShop ID Matching (Detail)

**What it measures:** For every row in the Robot Data Model (RDM) Google Sheet that has a non-empty `SnappShopId`, the system must successfully resolve that ID to a product variant with a valid `Link`, `Color`, and `Warranty`.

**How it is computed:**
```
MatchRate = MatchedVariants / EligibleRows
```

- `EligibleRows` = RDM rows where `SnappShopId` is non-empty (set during plan building in `RobotSheetInputSource.BuildPlanAsync()`).
- `MatchedVariants` = rows where the variant was successfully resolved via `ShopMappingResolver` and `ShopRuntimeProfileResolver`.
- `UnmatchedVariants` = `EligibleRows - MatchedVariants`.

**Thresholds:**
- Green: >= 95%
- Yellow: 85% - 94%
- Red: < 85%

**Configuration:** `appsettings.json` > `KpiThresholds.MinMatchRate` (default: 0.95)

---

### C2 - Zero Technical Errors (Detail)

**What it measures:** The percentage of supplier URLs that were crawled without encountering HTTP errors, parsing failures, timeouts, or LLM errors.

**How it is computed:**
```
ErrorRate = FailedCrawls / TotalUrlsAttempted
SuccessRate = 1 - ErrorRate
```

- `TotalUrlsAttempted` = total crawl attempts executed.
- `SuccessfulCrawls` = attempts where `FetchResult.IsSuccess && ParseResult.IsSuccess`.
- `FailedCrawls` = `TotalUrlsAttempted - SuccessfulCrawls`.
- `ErrorBreakdownJson` = JSON object breaking failures down by type: `{HTTP: n, Parse: n, Timeout: n, LLM: n}`.

**Thresholds:**
- Green: ErrorRate <= 1%
- Yellow: 1% - 5%
- Red: > 5%

**Configuration:** `appsettings.json` > `KpiThresholds.MaxErrorRate` (default: 0.01)

---

### C3 - Full Data Capture (Detail)

**What it measures:** Every successfully crawled item must be persisted to both `CrawlerPages` and `CrawlerNormalizedItems` tables in VWareCrawlDB.

**How it is computed:**
```
PersistenceRate = ItemsPersisted / ItemsCrawled
```

- `ItemsCrawled` = total items extracted from HTML/API responses.
- `ItemsPersisted` = items confirmed written to DB via `CrawlerRepository.UpsertPageAsync()` and `UpsertItemAsync()`.

**Thresholds:**
- Green: >= 99%
- Yellow: 95% - 98%
- Red: < 95%

**Configuration:** `appsettings.json` > `KpiThresholds.MinPersistenceRate` (default: 0.99)

---

### C4 - QA Sheet Accuracy (Detail)

**What it measures:** Every crawl attempt (success or failure) must be recorded as a row in the CrawlerQA Google Sheet with all required fields populated.

**How it is computed:**
```
QaAccuracy = QaRowsWritten / QaRowsExpected
```

- `QaRowsExpected` = total crawl attempts in the run.
- `QaRowsWritten` = rows confirmed written via `GoogleSheetsCrawlerQaExporter`.

**Thresholds:**
- Green: >= 99%
- Yellow: 95% - 98%
- Red: < 95%

**Configuration:** `appsettings.json` > `KpiThresholds.MinQaAccuracy` (default: 0.99)

---

### C5 - New Supplier Onboarding Guide (Detail)

**What it measures:** A complete, up-to-date guide exists at `docs/HOW_TO_ADD_NEW_SUPPLIER.md` covering all steps required to add a new supplier to the crawl pipeline.

**Metric:** Binary Yes/No. Verified by documentation review.

---

## 2. Calculator KPIs

These KPIs measure the accuracy and coverage of the pricing calculator pipeline in `VWare.Calculator.Service`.

| ID | KPI Name | Metric | Target | Data Source | Owner |
|----|----------|--------|--------|-------------|-------|
| K1 | Purchase Price Capture | % of SupplierOffers with a valid PurchasePrice sourced from CrawlDB | 100% | `SupplierOffers` table | Calculator Service |
| K2 | BuyBox Pricing Accuracy | Sales price calculated per category min-profit rules from appsettings | Validated | `appsettings.json` CategoryPricing | Calculator Service |
| K3 | Price Update Coverage | % of SnappShop IDs with at least one supplier price updated in the current cycle | 100% | `SupplierOfferPrices` table | Calculator Service |
| K4 | BuyBox Win Rate | % of products where VWare holds the BuyBox position on the marketplace | Tracked | `MarketplaceListings` table | Calculator Service |
| K5 | Marketplace Knowledge | Documentation of competitive marketplace selling concepts and strategies | Yes/No | `docs/omnichannel-knowledge-base/` | Business |

### K1 - Purchase Price Capture (Detail)

**What it measures:** Every `SupplierOffer` record should have a valid `PurchasePrice` populated from the most recent crawl data in VWareCrawlDB.

**Code reference:** `SupplierOfferReader` reads offer data from `CrawlerNormalizedItems` via the shared `ApplicationDbContext`.

**How it is computed:**
```
CaptureRate = OffersWithValidPrice / TotalOffers
```

---

### K2 - BuyBox Pricing Accuracy (Detail)

**What it measures:** The final sales price for each product must be calculated using the category-specific minimum profit margins defined in `appsettings.json` under `Settings.Calculator.SnappShop.CategoryPricing`.

**Code reference:** `BuyBoxPricingService` applies margin rules from `CategoryProfiles` and `DefaultProfile` configuration sections.

**Validation:** For each pricing decision, verify:
- `SalePrice >= PurchasePrice * (1 + MinMarginPercent/100)`
- Commission and infrastructure fees are correctly deducted.

---

### K3 - Price Update Coverage (Detail)

**What it measures:** In each pricing cycle, every active SnappShop product ID should have at least one supplier price refreshed.

**Code reference:** The `Publisher/` directory handles pushing updated prices to SnappShop via API.

**How it is computed:**
```
UpdateCoverage = IdsWithUpdatedPrice / TotalActiveIds
```

---

### K4 - BuyBox Win Rate (Detail)

**What it measures:** The percentage of products where VWare's offer is currently the BuyBox winner (lowest competitive price meeting all criteria).

**Code reference:** `BuyBoxSelector` determines competitive position by comparing VWare's price against other marketplace sellers.

**How it is computed:**
```
WinRate = ProductsWhereVWareIsBuyBox / TotalTrackedProducts
```

**Note:** This is a tracking metric. There is no fixed target — the goal is to maximize over time.

---

### K5 - Marketplace Knowledge (Detail)

**What it measures:** Written documentation covering competitive marketplace selling concepts including:
- BuyBox mechanics and how winning position is determined
- Commission structures across marketplaces
- Pricing strategy fundamentals (cost-plus, competitive, dynamic)
- Inventory and stock management best practices

**Location:** `docs/omnichannel-knowledge-base/`

---

## 3. Dashboard KPIs

These KPIs measure the quality and completeness of the VWare unified dashboard.

| ID | KPI Name | Metric | Target | Data Source | Owner |
|----|----------|--------|--------|-------------|-------|
| D1 | Unified Platform | All services (Crawler, Calculator, Publisher), charts, and helpdesk accessible from a single dashboard | Yes/No | `DASHBOARD_SPEC.md` | Frontend |
| D2 | Clean UX | No extraneous buttons, data fields, or UI elements that distract end-users from core workflows | Audit Pass | UX audit checklist | Frontend |
| D3 | Admin God Access | Admin role has full unrestricted access to all features, data, and configuration | Yes/No | Role-based access config | Frontend |

### D1 - Unified Platform (Detail)

**What it measures:** The dashboard must provide a single entry point for:
1. Crawler run status and history
2. Calculator pricing decisions and audit trail
3. Publisher/SnappShop update status
4. Business charts and analytics
5. Helpdesk/support integration
6. System health monitoring
7. User management

**Reference:** `docs/DASHBOARD_SPEC.md` defines the 7-page layout.

---

### D2 - Clean UX (Detail)

**What it measures:** The dashboard UI passes a UX audit ensuring:
- No debug buttons visible to non-admin users
- No raw JSON or technical data exposed in default views
- Navigation is intuitive with maximum 2 clicks to any feature
- Data tables are paginated and filterable
- Error states have clear user-friendly messages

**Reference:** `docs/DESIGN_SPEC.md` defines clean UX principles.

---

### D3 - Admin God Access (Detail)

**What it measures:** Users with the Admin role can:
- Access all dashboard pages without restriction
- View and edit all configuration settings
- Trigger manual crawl/calculator runs
- Access raw data and debug views
- Manage user accounts and roles
- Override automated pricing decisions

**Implementation:** Role-based access control with a dedicated "Admin" role that bypasses all feature gates.

---

## KPI Tracking Infrastructure

### Per-Run Snapshot

Every crawl run automatically computes a `CrawlRunKpiSnapshot` containing metrics for C1-C4. Snapshots are:
- Persisted to the `CrawlRunKpiSnapshots` database table
- Logged to structured logging (Serilog)
- Available for historical trend analysis

### Configuration

Thresholds are configurable via `appsettings.json`:

```json
{
  "KpiThresholds": {
    "MinMatchRate": 0.95,
    "MaxErrorRate": 0.01,
    "MinPersistenceRate": 0.99,
    "MinQaAccuracy": 0.99
  }
}
```

### Alerting

When any KPI falls below its threshold, a warning is logged:
```
[WRN] KPI C1 (MatchRate) below threshold: 0.87 < 0.95
```

Future: Integration with `PipelineMonitor` for Telegram alerts.
