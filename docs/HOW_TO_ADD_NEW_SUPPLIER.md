# How to Add a New Supplier to VWare Crawler

Step-by-step guide for onboarding a new supplier into the crawl pipeline.

---

## Prerequisites

- Access to the Robot Data Model (RDM) Google Sheet
- Access to the VWare codebase (`VWare.Crawler.Service`)
- The supplier's website URL and product page structure understood
- `client_secrets.json` configured for Google Sheets API access

---

## Step 1: Register Supplier in Robot Data Model Google Sheet

The RDM sheet (`SpreadId: 1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0`, tab: `Robot - Data Model`) is the single source of truth for all products and their supplier URLs.

1. Identify two unused columns in the sheet for the new supplier:
   - **Link column** — the product URL on the supplier's website
   - **Color column** — the color variant identifier

2. Add column headers matching the pattern: `{SupplierName}Link` and `{SupplierName}Color`

3. Update the column index mapping in `appsettings.json` under `Settings.GoogleSheet.ColumnIndex`:
   ```json
   "{SupplierName}Link": <column-index>,
   "{SupplierName}Color": <column-index>
   ```
   See `appsettings.json:27-81` for existing examples (e.g., `"Mobile140Link": 21`).

4. Populate the link and color columns for each product row that this supplier carries.

**Reference:** `ShopMappingResolver.cs:103-111` — maps column indices to shop identities during plan building.

---

## Step 2: Add Shop Enum Value

Add the new supplier to the `Shop` enum in the Domains project:

**File:** `Domains/Enums/Shop.cs`

```csharp
public enum Shop
{
    // ... existing values ...
    NewSupplierName
}
```

---

## Step 3: Add Shop Configuration in `appsettings.json`

Add a configuration block under `Settings.Calculator`:

**File:** `appsettings.json:140-159` (see existing shop configs for reference)

```json
"NewSupplierName": {
  "IsActive": true,
  "Method": "HtmlAgilityPack",
  "ShowChrome": false,
  "NumberCrawlAttempts": 5,
  "TaskDelay": 0.5,
  "BatchSizeForRunTasks": 10
}
```

**Configuration options:**
| Field | Description |
|-------|-------------|
| `IsActive` | Whether this supplier is included in crawl runs |
| `Method` | Crawl method: `HtmlAgilityPack`, `Api`, or `Playwright` |
| `ShowChrome` | Show browser window for Playwright-based crawls (debug only) |
| `NumberCrawlAttempts` | Max retry attempts per URL |
| `TaskDelay` | Delay in seconds between requests (rate limiting) |
| `BatchSizeForRunTasks` | Concurrent crawl tasks for this supplier |

---

## Step 4: Create IMethodExecutor Implementation

The `IMethodExecutor` interface defines how a page is fetched. For most suppliers, the existing `LiveMethodExecutor` handles HTTP fetching. If the supplier requires special handling (e.g., JavaScript rendering, API calls), create a custom executor.

**Reference:** `CrawlerGenerator/` directory contains templates for generating shop-specific code.

For standard HTML crawling, no custom executor is needed — `LiveMethodExecutor` handles it.

---

## Step 5: Implement Parsing Logic

Create a parser that extracts product data from the supplier's HTML/API response.

**File pattern:** `Shops/Parsers/{SupplierName}Parser.cs`

```csharp
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Shops.Parsers
{
    public sealed class NewSupplierNameParser : IShopPageParser
    {
        public Shop Shop => Shop.NewSupplierName;

        public CrawlParseResult Parse(CrawlFetchResult fetchResult)
        {
            // 1. Parse HTML using HtmlAgilityPack or JSON API response
            // 2. Extract: Title, Price, Brand, Color, Warranty, Stock status
            // 3. Handle variant attributes (color, warranty months)
            // 4. Return CrawlParseResult with products list

            var products = new List<ParsedProduct>();

            // ... extraction logic ...

            return new CrawlParseResult
            {
                FetchResult = fetchResult,
                IsSuccess = products.Count > 0,
                Products = products,
                Warnings = new List<string>()
            };
        }
    }
}
```

**Key extraction targets:**
- Product title
- Price (raw numeric value)
- Currency
- Stock status (in-stock / out-of-stock)
- Color variant
- Warranty period (months)
- Seller name
- External product ID (SKU)

Register the parser in `Program.cs`:
```csharp
services.AddSingleton<IShopPageParser, NewSupplierNameParser>();
```

---

## Step 6: Map Color and Warranty Columns in RDM Sheet

Ensure the RDM sheet has the supplier's color and warranty mappings configured:

1. The **color column** should contain the exact color name as it appears on the supplier's website
2. The **warranty column** (if applicable) should contain warranty duration in months

**Reference:** `ShopRuntimeProfileResolver.cs:115` — builds runtime profiles including color/warranty expectations from sheet data.

---

## Step 7: Test with Single Product Run

Run a targeted crawl for the new supplier with a single product:

```bash
dotnet run -- --source Live --shop NewSupplierName --max 1 --useDb false
```

**Verify:**
- The URL is fetched successfully (HTTP 200)
- The parser extracts the expected product data
- Price, color, and warranty fields are populated
- No parse warnings or errors in the output

For fixture-based testing:
```bash
dotnet run -- --source Fixtures --shop NewSupplierName
```

Save a sample HTML response as a fixture file in `Test/VWare.Crawler.Lab/Fixtures/NewSupplierName/` for regression testing.

---

## Step 8: Verify QA Sheet Output

Run the crawl with QA export enabled:

```bash
dotnet run -- --source Live --shop NewSupplierName --max 5 --useDb true
```

Check the CrawlerQA Google Sheet tab for the new rows. Verify:
- [ ] `SupplierName` column shows the correct shop name
- [ ] `Link` column has the crawled URL
- [ ] `Color` column matches the requested color
- [ ] `Warranty` column has the warranty months (digits only)
- [ ] `PriceRaw` column has the numeric price
- [ ] `StatusOrError` shows "SUCCESS" for successful crawls
- [ ] `Outcome` column shows "Success"
- [ ] Failed attempts have meaningful error codes

**Reference:** `GoogleSheetsCrawlerQaExporter.cs` writes QA rows with the full field set.

---

## Step 9: Enable in Production

1. Set `"IsActive": true` in `appsettings.json` for the new supplier
2. Populate all product URLs in the RDM sheet
3. Run a full crawl and verify KPI metrics:
   - **C1 (Match Rate):** All SnappShopId rows resolve correctly
   - **C2 (Error Rate):** < 1% technical errors
   - **C3 (Persistence):** All items saved to DB
   - **C4 (QA Accuracy):** All attempts recorded in QA sheet
4. Monitor the first few production runs via structured logs

---

## Troubleshooting

### Parser returns no products
- Check CSS selectors match the supplier's current HTML structure
- Verify the page isn't returning a CAPTCHA or bot-detection page
- Check `Content-Type` header — some suppliers return JSON APIs

### HTTP 403 / Blocked
- Adjust `TaskDelay` to reduce request rate
- Consider using Playwright method for JavaScript-heavy sites
- Check if the supplier requires specific headers or cookies

### Color mismatch
- Verify the RDM sheet color value exactly matches what the parser extracts
- Check `ColorMatchType` in the crawl summary logs
- Review color normalization in `DefaultNormalizer`

### Warranty not captured
- Ensure the warranty column index is correctly mapped in `appsettings.json`
- Check if the supplier's warranty text needs custom parsing (e.g., "24 ماه گارانتی" → 24)

---

## File Reference

| File | Role |
|------|------|
| `appsettings.json:27-81` | Column index mapping for RDM sheet |
| `appsettings.json:140-159` | Shop configuration examples |
| `ShopMappingResolver.cs:103-111` | Column-to-shop mapping logic |
| `ShopRuntimeProfileResolver.cs:115` | Runtime profile building |
| `GoogleSheetRobotDataModelReader.cs` | RDM schema discovery and reading |
| `Shops/Parsers/` | Existing parser implementations |
| `CrawlerGenerator/` | Code generation templates |
| `Program.cs:444-460` | DI registration for parsers and sources |
