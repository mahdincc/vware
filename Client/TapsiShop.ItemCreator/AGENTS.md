# Repository Guidelines

## Project Structure & Module Organization
- Open `Viravin.sln` (repo root) to load `Client/TapsiShop.ItemCreator` plus the shared services. The CLI entry point is `Client/TapsiShop.ItemCreator/Program.cs`, which wires `Models/*` DTOs into the service layer and bootstraps dependency injection.
- Core orchestration lives under `Services/` (`TapsiItemCreatorService`, `TapsiTapsiApiClient`, `LinkSourceItemProvider`), while request/response contracts sit inside `Models/`. Keep new domain types in `Models` so serialization stays unified.
- Python helpers (`fetch_product_info.py`, `tapsi_shop_login.py`, `fetch_search_results.py`) share the same folder and feed JSON payloads into the .NET process. Configuration lives in `appsettings*.json`; keep credentials in user-secrets or environment variables and reference them via those files.

## Build, Test, and Development Commands
- `dotnet restore Viravin.sln` – fetches every package for all projects so CLI and tests compile consistently.
- `dotnet build Viravin.sln --configuration Release` – validates production readiness; run before pushing.
- `dotnet run --project Client/TapsiShop.ItemCreator/TapsiShop.ItemCreator.csproj -- --public-link "<https://tapsi.shop/product/...>"` (or `--search-url ...`) – exercises the end-to-end creator locally.
- `python fetch_product_info.py --product-url "<https://tapsi.shop/product/...>"` – quick sanity check for scraper issues without touching .NET.

## Coding Style & Naming Conventions
- C# files use 4-space indentation, `file-scoped` namespaces, `nullable enable`, and `var` for obvious types. Classes/records/interfaces stay `PascalCase`, members `camelCase`, enums `PascalCase` with `UpperCamel` members.
- Keep async methods suffixed with `Async`, favor `ILogger<T>` for logging, and centralize shared constants inside `static class Constants`.
- Python scripts follow 4-space indentation, snake_case functions, and prefer `pathlib`/`requests` as seen in existing helpers.

## Testing Guidelines
- Tests live in `Client/Viravin.TapsiShop.Service.Tests` (net9.0, xUnit, Moq). Mirror the production namespace layout and name files `<Subject>Tests.cs`.
- Run `dotnet test Viravin.sln --configuration Release` (or scope with `--filter FullyQualifiedName~TapsiItemCreator`) before any PR.
- Focus coverage on price calculation, retry/backoff logic, and scraper transforms; target at least 80% line coverage for those classes and add regression tests for every bug fix.

## Commit & Pull Request Guidelines
- Recent history (`updates`, `improvements`) shows short, lower-case summaries. Continue using a single imperative sentence ≤72 chars plus optional body for context (e.g., `add retry policy to tapsi client`).
- Each PR should describe motivation, list commands executed (`dotnet test`, etc.), link to task IDs, and attach screenshots or sample CLI output when touching scraping flows.
- Keep changes scoped: config edits, C# services, and Python scripts should land in separate commits when practical to simplify reviews and rollbacks.

## Security & Configuration Tips
- Do not commit vendor cookies (`vendor_session_cookies.json`) or production credentials; store them under ignored locations and load via environment variables referenced in `appsettings.Development.json`.
- When touching crawler retry/backoff logic, log only non-sensitive identifiers (HSIN, store_id) and avoid printing auth headers or session tokens in `ILogger` output.

## TapsiShop siblings lookup
- Purpose: `TapsiShop.ItemCreator` can list TapsiShop simple-product siblings via `ITapsiShopClient.GetSimpleProductSiblingsAsync`, which returns domain models (`TapsiShopSibling` with id/sku/title/price/isCurrent/variant summary) mapped from `/Web/Catalog/simple-products/{simpleProductId}/siblings-details`.
- Response shape: root object with `data` as an array of sibling summaries (`productId`, `productName`, `productDefaultImageUrl`, `minimumPrice`, `maximumPrice`, `multiplicationEffectiveAttributes`, `vendorsCount`), plus `success` and `messages`.
- Config: bound from the `TapsiShop` section in `appsettings*.json` through `TapsiShopOptions` (BaseUrl, VendorToken, ClientName, ClientVersion, StoreId, DefaultPrice, credentials). Typed `HttpClient` wiring sets BaseAddress, bearer VendorToken (sanitized), `client-name`, `client-version`, and `Accept: application/json`.
- CLI sanity checks:
  - `dotnet run --project Client/TapsiShop.ItemCreator/TapsiShop.ItemCreator.csproj -- --list-siblings <simpleProductId>` prints a table of sibling id/sku/price/current/variant for quick end-to-end verification. Prints “No siblings found” when the API returns an empty set.
  - `dotnet run --project Client/TapsiShop.ItemCreator/TapsiShop.ItemCreator.csproj -- --from-url <productUrl> [--fixed-price <price>]` extracts the simpleProductId from the URL, fetches siblings, picks the `IsCurrent` sibling (fallback to first), applies price (fixed override > sibling price > DefaultPrice), and then runs the normal item creation pipeline.

## Public search (SearchView) integration
- Search uses the public qcommerce gateway: `TapsiShop:PublicBaseAddress`/`PublicBaseUrl` default to `https://qcommercegw.tapsi.shop` with `PublicSearchPath=/View/v3/SearchView`, sent as POST `Content-Type: application/json-patch+json` (no browser-only headers).
- `--from-search-url "<https://tapsi.shop/search/?categories=...__h&brands=...>"` parses the category ids (strips `__h` suffix), brand ids, optional title/term, and builds a SearchView body with `pageSize=54`, `pageNumber=1`, and `searchOption=3`. The qcommerce response provides simpleProductIds that flow through siblings-details and the standard preparation logic.
- Every search result simpleProductId still calls siblings-details on vendorgw, applies the fixed/default price rules, and batches into the existing wants-sell-too create-items call with the same authenticated headers as `--from-url`.
- If SearchView returns a 5xx (e.g., `GetCustomerDefaultAddressQueryHandler` nullables) or zero products, the CLI falls back to downloading the public search page HTML and regex-extracting `/product/{productId}/{simpleProductId}` links, then continues with the same siblings-details + create-items pipeline. Login/cookie handling remains unchanged.
- SearchView expects a public/guest Authorization token to behave like the browser. Grab it from Chrome DevTools: open tapsi.shop search, Network → XHR/Fetch → `View/v3/SearchView`, copy the Authorization header (`Bearer ...`). Put it under `TapsiShop:PublicSearchAuthorization` (appsettings.Development.json, user-secrets, etc.). Optional overrides: `PublicSearchClientName`/`PublicSearchClientVersion` (defaults `qcommerce.tapsi.shop` / `0.1.38`).
- Without a valid `PublicSearchAuthorization`, the backend may return 500; the CLI will try the HTML fallback, but JS-rendered pages may contain no product links, yielding “Search returned zero products.”
- How to test:
  - `dotnet run --project TapsiShop.ItemCreator.csproj -- --refresh-login` (complete Chrome login to the seller dashboard, press ENTER in the prompt).
  - `dotnet run --project TapsiShop.ItemCreator.csproj -- --from-search-url "https://tapsi.shop/search/?categories=1041360278614179840__h&brands=1044231568488398848" --fixed-price 21700000`
  - A successful run prints the parsed search products, created/already-existed counts, and the new ids in the final summary (same format as other modes).

## Authentication / cookies for create-items
- The create-items endpoint requires valid authenticated cookies written by `tapsi_shop_login.py` to `vendor_session_cookies.json`.
- To refresh cookies manually: `dotnet run --project Client/TapsiShop.ItemCreator/TapsiShop.ItemCreator.csproj -- --refresh-login` (runs the Python helper, reloads cookies, and logs count/domains). Ensure Chrome/selenium is available and credentials are supplied via env or appsettings.
- Login helper behavior: the Python process owns the console. A Chrome window opens; log into `vendor.tapsi.shop`, wait for the seller dashboard, then follow the Python prompt (press ENTER). Timeout is ~5 minutes to allow manual login. If it times out, run `python tapsi_shop_login.py` directly in the project folder to debug.
- When a 401 occurs during create-items, the client will try a one-time login helper + cookie reload. If that fails, it surfaces the error and suggests re-running with `--refresh-login` before retrying `--from-url` or other flows.
