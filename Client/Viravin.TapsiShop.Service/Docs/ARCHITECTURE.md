# Viravin.TapsiShop.Service Architecture

## Overview

Viravin.TapsiShop.Service is a .NET console application (with Windows Service support) that manages the pricing and inventory lifecycle for the Viravin vendor store on the TapsiShop marketplace. It connects three data domains:

1. **TapsiShop API** (`vendorgw.tapsi.shop`) - the marketplace vendor gateway
2. **Google Sheets** (Robot - Data Model) - product metadata, status, and SKU mapping
3. **VWare DB** (SQL Server) - supplier pricing and product master data

---

## Run Modes

The service supports multiple exclusive run modes selected via CLI flags:

| Flag | Mode | Description |
|------|------|-------------|
| `--tapsi-auto-update` | Auto-Update | Runs the full price/stock update in a loop every 5 minutes. Primary production mode. |
| _(interactive)_ | Calculate | One-shot price update with interactive menu (update count, update price, etc.). |
| `--sync-tapsi-products` | Sync | Syncs Tapsi catalog products to the Google Robot Sheet using fuzzy matching. |
| `--reconcile` | Reconcile | Compares computed prices against live Tapsi prices and generates a diff report. |
| `--webhook-listener` | Webhook | Starts an HTTP listener for TapsiShop order notification webhooks. |
| `--mode=tapsishopqa` | QA | Dry-run pricing computation without live API calls (guarded by `TapsiApiGuard`). |

### Run Mode Data Flow

```
                 ┌──────────────────────────────────────────┐
                 │           Viravin.TapsiShop.Service       │
                 │                                           │
  ┌──────────┐   │  ┌─────────┐    ┌──────────┐   ┌──────┐ │   ┌────────────┐
  │ VWare DB │◄──┼──│ Supplier│───►│ Pricing  │──►│Worker│─┼──►│ TapsiShop  │
  │ (SQL)    │   │  │ Price   │    │ Engine   │   │      │ │   │ API (PUT)  │
  └──────────┘   │  │ Provider│    └──────────┘   └──────┘ │   └────────────┘
                 │  └─────────┘                      │      │
  ┌──────────┐   │                                   │      │   ┌────────────┐
  │ Google   │◄──┼───────────────────────────────────┘      │   │ TapsiShop  │
  │ Sheets   │   │  (reads sheet rows, writes QA sink)      │   │ API (GET)  │
  └──────────┘   │                                           │   └────────────┘
                 └──────────────────────────────────────────┘        ▲
                                                                     │
                            ┌──────────────────────┐                │
                            │ TapsiCatalogReader   │────────────────┘
                            │ (pages all products) │
                            └──────────────────────┘
```

---

## Key Components

### Core

| Component | File | Purpose |
|-----------|------|---------|
| `TapsiTokenManager` | `Core/TapsiTokenManager.cs` | Thread-safe (SemaphoreSlim) JWT token lifecycle. Refreshes when token is within 1 day of expiry. Persists via `ITapsiTokenStore`. |
| `TapsiPricingEngine` | `Core/TapsiPricingEngine.cs` | Net-of-fees algebraic price solver: `P = (C*(1+M) + F) / (1 - R)`. Round-down-first, falls back to round-up. Enforces min/max margin constraints. |
| `CategoryProfileResolver` | `Core/CategoryProfileResolver.cs` | Maps product categories to pricing profiles (commission rate, infrastructure fee, target margin). |
| `ClearTapsiStock` | `Core/ClearTapsiStock.cs` | Resets all Tapsi product stock to a target value. |
| `TapsiApiGuard` | `Core/TapsiApiGuard.cs` | Static guard that blocks live API calls in QA mode. |

### Services

| Component | File | Purpose |
|-----------|------|---------|
| `TapsiShopApiClient` | `Services/TapsiShopApiClient.cs` | HTTP client for Hub API. Retry with exponential backoff + jitter. Auto-refreshes token on 401. |
| `TapsiProductsSyncService` | `Services/TapsiProductsSyncService.cs` | Fuzzy-matches Tapsi products to Robot Sheet rows using Jaccard similarity, structured feature comparison, and Persian text normalization. |
| `TapsiWebhookListener` | `Services/TapsiWebhookListener.cs` | Lightweight HTTP listener for order webhooks. Validates `TapsiShop.Hub.Webhook-Authorization`, deduplicates by request ID. |
| `TapsiPriceVerificationService` | `Services/TapsiPriceVerificationService.cs` | Post-update verification: compares computed vs live prices. Generates reconciliation reports. |

### Infrastructure

| Component | File | Purpose |
|-----------|------|---------|
| `ServiceRegistration` | `ServiceRegistration.cs` | Shared DI registration extension methods. Eliminates duplication across run modes. |
| `Worker` | `Worker.cs` | Main orchestrator for price/stock updates. Reads sheet, computes prices, batches API calls, logs results. |
| `FileRunLock` | `Core/Locking/FileRunLock.cs` | File-based concurrency lock to prevent overlapping runs. |
| `FileTapsiTokenStore` | `Core/FileTapsiTokenStore.cs` | Persists refreshed tokens to a local JSON file for restart resilience. |

---

## Pricing Formula

The unified net-of-fees solver computes the customer-facing price given:

- **C** = Supplier cost (from VWare DB)
- **M** = Target margin percent (from category profile)
- **F** = Fixed cost (RIAL, from config)
- **R** = Total fee rate (commission + infrastructure, from category profile)

```
P_raw = (C * (1 + M) + F) / (1 - R)
```

Rounding strategy:
1. Round down to nearest step (e.g., 10,000 RIAL).
2. Verify achieved margin meets target.
3. If not, round up instead.
4. Reject if achieved margin < `MinMarginPercent` or net profit < 0.
5. Warn if achieved margin > `MaxMarginPercent`.

---

## Authentication

Two distinct auth patterns are used:

### Hub API (Viravin.TapsiShop.Service)

- Header: `TapsiShop.Hub.Authorization: {vendor-token}`
- Token refresh: `POST /Web/Hub/vendors/v1/refresh-token`
- Managed by `TapsiTokenManager` with file-based persistence.

### Seller Panel API (TapsiShop.ItemCreator)

- Header: `authorization: Bearer {JWT}`
- Login flow: Cookie-based session via Python helper scripts.
- JWT obtained from the Seller Panel OAuth flow at `ids.tapsi.shop`.

### Webhook Authorization

- Header: `TapsiShop.Hub.Webhook-Authorization: {token}`
- Validated server-side by `TapsiWebhookListener`.

---

## Configuration Sections

Key `appsettings.json` sections:

| Section | Purpose |
|---------|---------|
| `Settings` | Core settings: sheet columns, stock values, authorization tokens |
| `TapsiPricing` | Pricing engine: fixed cost, rounding step, enabled flag, token name |
| `TapsiApi` | API behavior: max retries, delays, report settings, diff tolerance |
| `TapsiShop` | Shop connection: base URL |
| `TapsiCategoryPricing` | Default pricing profile: commission, infrastructure fee, margins |
| `TapsiCategoryMappings` | Category key → profile name mapping |
| `TapsiTokenStore` | Token persistence: file path |
| `GoogleSheet` | Spreadsheet ID, credential path |
| `TapsiWebhook` | Webhook listener: enabled, prefix, auth token, TTL |
| `RunLock` | Concurrency lock: file path, enabled flag |
| `SupplierPriceColumns` | Column indices for supplier price sourcing |

---

## Project Structure

```
Viravin.TapsiShop.Service/
├── Cache/                    # CacheService for in-memory caching
├── Core/
│   ├── Locking/              # FileRunLock, IRunLock
│   ├── Models/               # TapsiPricingInput, TapsiPricingResult
│   ├── Qa/                   # TapsiShopQaRunner, ITapsiQaSink
│   ├── TapsiPricingEngine.cs # Net-of-fees pricing solver
│   ├── TapsiTokenManager.cs  # Token lifecycle management
│   └── TapsiApiGuard.cs      # QA mode safety guard
├── Docs/
│   ├── ARCHITECTURE.md       # This file
│   └── TapsiShop-API-Notes.md # API endpoint reference
├── Domain/                   # Domain constants and helpers
├── Helper/                   # GoogleSheetsHelper
├── Models/
│   └── TapsiShop/
│       ├── TapsiProductsResponse.cs  # Product list response DTOs
│       ├── TapsiWebhookModels.cs     # Webhook payload DTOs
│       └── TapsiCourierModels.cs     # Courier + vendor info DTOs
├── Options/                  # All IOptions<T> configuration classes
├── Services/
│   ├── Interfaces/           # Service contracts
│   ├── TapsiShopApiClient.cs # HTTP client with retry logic
│   ├── TapsiProductsSyncService.cs # Fuzzy product matching
│   └── TapsiWebhookListener.cs    # Order webhook handler
├── ServiceRegistration.cs    # Shared DI extension methods
├── Worker.cs                 # Main price/stock update orchestrator
└── Program.cs                # Entry point with run mode routing
```

---

## Related Project: TapsiShop.ItemCreator

A separate CLI tool for creating/cloning products into the vendor store via the Seller Panel API. See `TapsiShop.ItemCreator/README.md` for usage.

Key differences from Viravin.TapsiShop.Service:
- Uses Seller Panel endpoints (`/Web/Catalog/vendors/wants-sell-too`)
- Cookie + Bearer JWT auth (via Python login helpers)
- Configurable markup percentage (default 30%, set via `TapsiShop:MarkupPercent`)
- No database dependency; operates on links, search URLs, or category URLs
