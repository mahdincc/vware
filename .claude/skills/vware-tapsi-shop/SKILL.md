---
name: vware-tapsi-shop
description: Develop Viravin TapsiShop Service for pricing and inventory management on TapsiShop marketplace. Use when working with TapsiShop API, price calculations, catalog management, token authentication, or TapsiShop QA exports.
allowed-tools: Read, Grep, Glob, Bash(dotnet:*)
---

# Viravin TapsiShop Service

## Overview
The TapsiShop Service manages pricing and inventory for products on the TapsiShop marketplace, similar to SnappShop but with TapsiShop-specific API integration.

## Key Directories
- `Client/Viravin.TapsiShop.Service/` - Main service
- `Client/Viravin.TapsiShop.Service/Core/` - Business logic
- `Client/Viravin.TapsiShop.Service/Core/Qa/` - QA export functionality
- `Client/Viravin.TapsiShop.Service/Core/Models/` - Domain models
- `Client/Viravin.TapsiShop.Service/Core/Locking/` - Run locking
- `Client/Viravin.TapsiShop.Service/Options/` - Configuration options
- `tests/Viravin.TapsiShop.Service.Tests/` - Unit tests

## Core Components

### Pricing Engine
```csharp
ITapsiPricingEngine       // Main pricing orchestrator
TapsiPriceCalculator      // Price calculation logic
TapsiPricingInputMapper   // Maps input data to pricing model
ICategoryProfileResolver  // Resolves category-specific pricing rules
```

### Catalog Management
```csharp
ITapsiCatalogReader       // Reads product catalog
TapsiCatalogReaderFactory // Creates appropriate reader
TapsiCatalogItem          // Product catalog item
```

### Supplier Integration
```csharp
ITapsiSupplierPriceProvider  // Gets supplier prices
SupplierPriceSelection       // Selected supplier price
```

### API Integration
```csharp
TapsiApiGuard            // API rate limiting and protection
TapsiTokenStore          // Token storage interface
FileTapsiTokenStore      // File-based token storage
TapsiTokenManager        // Token refresh management
TapsiApiResponse         // API response wrapper
TapsiUpdateResponseParser // Parse update responses
```

## Domain Models
- `TapsiPricingInput` - Input for price calculation
- `TapsiPricingResult` - Calculated price result
- `TapsiCatalogItem` - Product in catalog
- `TapsiRunReport` - Run execution report
- `TapsiReconciliationReport` - Price reconciliation

## QA Components
- `ITapsiQaSink` - QA export interface
- `TapsiGoogleSheetsQaSink` - Export to GoogleSheets
- `TapsiFallbackCsvWriter` - CSV fallback when Sheets fails
- `TapsiQaRow` - QA export row model
- `NoOpTapsiQaSink` - No-op sink for disabled QA

## Configuration

### appsettings.json Structure
```json
{
  "TapsiShop": {
    "ApiBaseUrl": "https://api.tapsi.shop/...",
    "TokenRefreshIntervalMinutes": 30,
    "MaxRetries": 3,
    "BatchSize": 50
  },
  "TapsiShopQa": {
    "Enabled": true,
    "SpreadsheetId": "...",
    "SheetName": "TapsiShopQA"
  }
}
```

### Options Classes
- `TapsiShopQaOptions` - QA export configuration
- Category pricing profiles similar to SnappShop

## Common Tasks

### Run TapsiShop Service
```bash
cd Client/Viravin.TapsiShop.Service
dotnet run
```

### Run TapsiShop Tests
```bash
dotnet test tests/Viravin.TapsiShop.Service.Tests
```

### Run QA Mode
```bash
cd Client/Viravin.TapsiShop.Service
dotnet run -- --qa
```

## Key Patterns

### Token Management
```csharp
// Tokens stored in file for persistence across restarts
public class FileTapsiTokenStore : TapsiTokenStore
{
    // Stores access token and refresh token
    // Auto-refreshes before expiration
}
```

### Price Normalization
```csharp
// TapsiPriceNormalizer handles Rial/Toman conversion
// Rounds to standard increments
```

### Run Locking
```csharp
// Prevents concurrent runs
public class FileRunLock : IRunLock
{
    // Uses file-based locking
}
```

### API Guard
```csharp
// TapsiApiGuard protects against:
// - Rate limiting
// - Token expiration
// - API errors
```

## QA Export (TapsiShopQA Sheet)

### Schema (TapsiShopQaSchema.cs)
```csharp
// Key columns for QA validation
ProductId, ProductName, SupplierPrice,
CalculatedPrice, ActualPrice, PriceDiff,
Status, LastUpdated, Error
```

### Export Flow
1. Calculate prices for all products
2. Compare with actual TapsiShop prices
3. Export differences to GoogleSheets
4. Flag discrepancies for review

## Debugging
- Check logs in `logs/` directory
- Review `TapsiRunReport` for execution details
- Use `TapsiReconciliationReport` for price mismatches
- Enable detailed logging in appsettings.json
