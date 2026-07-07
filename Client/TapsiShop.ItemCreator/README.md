# TapsiShop.ItemCreator

CLI tool that creates (clones) products into the Viravin vendor store on TapsiShop. It resolves product details from various input sources, applies a configurable price markup, and calls the `wants-sell-too` API to register them.

## Authentication

The tool authenticates against the TapsiShop Seller Panel using Cookie-based sessions:

1. `--refresh-login` runs a Python helper to log into `vendor.tapsi.shop` and cache session cookies.
2. Subsequent runs use the cached cookies + Bearer JWT for API calls.
3. `--refresh-public-token` refreshes the guest/public token used for search APIs.

## CLI Modes

| Flag | Description |
|------|-------------|
| `--refresh-login` | Refresh vendor session cookies via Python login helper |
| `--refresh-public-token` | Refresh public guest token for search API |
| `--public-link <url>` | Create item from a public product link (via `fetch_product_info.py`) |
| `--search-url <url>` | Create items from search results (via `fetch_search_results.py`) |
| `--link <url>` | Create item from a Seller Panel product link |
| `--links-file <path>` | Create items from a file of links (one per line) |
| `--from-url <url>` | Create item from a product detail URL (extracts SimpleProductId) |
| `--from-sell-url <url>` | Create items from a vendor sell page URL (parses products query param) |
| `--from-search-url <url>` | Create items from a search API URL (calls TapsiShop search API directly) |
| `--from-category-url <url>` | Import all products from a category page |
| `--from-store-url <url>` | Import all products from a store page |
| `--list-siblings <id>` | List all siblings of a SimpleProductId |
| `--fixed-price <rial>` | Override the price for all items (in RIAL) |
| `--store-category-id <id>` | Filter store imports by category ID |

Only one input mode can be active per run. `--fixed-price` can be combined with any input mode.

## Configuration

Settings are in `appsettings.json` under the `TapsiShop` section:

| Key | Default | Description |
|-----|---------|-------------|
| `BaseUrl` | `https://vendorgw.tapsi.shop` | API gateway base URL |
| `ClientName` | `vendor.dartil.com` | Client identifier header |
| `ClientVersion` | `0.1.142` | Client version header |
| `VendorUserName` | _(required)_ | Vendor login username |
| `VendorPassword` | _(required)_ | Vendor login password |
| `DefaultPrice` | _(required)_ | Default base price in RIAL |
| `StoreId` | _(optional)_ | Vendor store ID |
| `MarkupPercent` | `30` | Markup percentage applied to base price (e.g. 30 = 1.3x multiplier) |
| `SearchPageSize` | `54` | Products per search page |
| `MaxSearchPages` | `20` | Maximum search pages to fetch |
| `StorePageSize` | `20` | Products per store page |
| `MaxStorePages` | `50` | Maximum store pages to fetch |

### Pricing

The final RIAL price for each created item is computed as:

```
PriceRial = floor(BasePriceToman * (1 + MarkupPercent/100) * 10 / 10) * 10
```

- `BasePriceToman` comes from the resolved source (config, CLI, or scraper).
- `MarkupPercent` defaults to 30 (configurable via `TapsiShop:MarkupPercent`).
- The result is rounded down to the nearest multiple of 10 RIAL.

## Python Helpers

| Script | Purpose |
|--------|---------|
| `fetch_product_info.py` | Scrapes a single product from a public TapsiShop link |
| `fetch_search_results.py` | Scrapes search results from a TapsiShop search URL |
| `tapsi_shop_public_token.py` | Refreshes the public/guest API token |

Scripts use the `TAPSI_PYTHON_PATH` environment variable (defaults to `python`).

## Deduplication

The tool tracks successfully created product IDs in a JSON file (`ICreatedItemsStore`). Products already tracked are automatically skipped on subsequent runs. Products that fail with an "already exists" error from the API are also added to the tracking store.
