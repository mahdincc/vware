# Snappshop Crawler - Registration Instructions

Generated: 2026-01-19 23:44:30 UTC

## Files Generated

1. **Parser**: `SnappshopFixtureParser.cs`
   - Copy to: `Client/VWare.Crawler.Service/Shops/Parsers/`

2. **Tests**: `SnappshopParserTests.cs`
   - Copy to: `Test/VWare.Crawler.Lab/`

## Registration Steps

### Step 1: Add Shop Enum Value

Edit `Domains/Enums/Shop.cs` and add:

```csharp
Snappshop = XX, // Replace XX with next available number
```

### Step 2: Register Parser

Edit `Client/VWare.Crawler.Service/Program.cs` and add in the service registration section:

```csharp
// Add to Program.cs in the service registration section:
services.AddSingleton<IShopPageParser, SnappshopFixtureParser>();

// Add to Shop enum in Domains/Enums/Shop.cs (if not already present):
Snappshop = XX, // Replace XX with next available number
```

### Step 3: Create Test Fixtures

1. Record a HAR file for a product page using:
   ```
   dotnet run -- --generate-crawler --shop Snappshop --record-url "https://..." --no-headless
   ```

2. Copy the generated `.html` file to:
   ```
   Test/VWare.Crawler.Lab/Fixtures/Snappshop/
   ```

3. Update the test class to load the fixture file.

### Step 4: Run Tests

```bash
# Build and run the test
cd Test/VWare.Crawler.Lab
dotnet run
```

## Next Steps

1. Review the generated parser code and customize extraction logic
2. Test with real product pages
3. Handle edge cases (variants, out-of-stock, etc.)
4. Add comprehensive test fixtures
