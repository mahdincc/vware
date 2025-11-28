# TapsiShop.ItemCreator

This helper orchestrates the Tapsi Shop item creation pipeline. The .NET CLI now supports running against a public product link or search results using the accompanying Python scripts (`fetch_product_info.py` and `fetch_search_results.py`), so no manual scraping or API lookups are needed.

## Python helpers

1. `fetch_product_info.py` – logs into `https://vendor.tapsi.shop`, caches cookies, and scrapes a single product.
2. `fetch_search_results.py` – uses the same cached session to scrape every product on the first page of a given `https://tapsi.shop/search?...` URL.

## CLI usage

- `dotnet run -- --public-link "<https://tapsi.shop/product/...>"`
  - Runs `fetch_product_info.py` (located at `D:\Games\V Ware\codex\VWare\Client\TapsiShop.ItemCreator\fetch_product_info.py`).
  - Output is JSON and parsed via `System.Text.Json`.
  - Returns a single `TapsiCreateSourceItem`.

- `dotnet run -- --search-url "<https://tapsi.shop/search?...>"`
  - Runs `fetch_search_results.py` (same folder as above).
  - Script outputs a JSON array of `{ hsin, store_id, name, final_price_toman, image_url }`.
  - Each item is converted into a `TapsiCreateSourceItem` before being handed to `TapsiItemCreatorService`.

Only one mode (`--public-link`, `--search-url`, or the legacy `--link` / `--links-file`) can be active per run. The CLI logs helpful diagnostics such as `Launching fetch_search_results.py...`, `Fetched X products from search results...`, and `Parsed item: HSIN=..., FinalPrice=...`.
