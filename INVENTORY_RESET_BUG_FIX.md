# VWare Pricing System - Critical Bug: Inventory Reset Missing

> **SUPERSEDED (2026-02-01):** This bug has been fully resolved. The inventory reset is now implemented with **Smart Inventory Reset** - first run does full reset, subsequent runs only reset products that lost prices. See `CLAUDE_TASK.md` for implementation details and `docs/CALCULATOR_DATA_CONTRACT.md` for current behavior. The `ResetSnappShopInventoryAsync()` is now called from `Core.RunCalculatorAsync()` with smart logic via `SmartInventoryResetter`.

## Problem Statement
The VWare pricing bot is causing financial losses because **products that should be out of stock remain available for purchase with outdated prices**. The root cause is that the system updates only products found in the Google Sheet with "OK" status, but **never resets inventory for products that are no longer in the active list**.

---

## 🔴 CRITICAL BUG IDENTIFIED

### Location
`Client/VWare.Calculator.Service/Infrastructure/Core.cs`

### The Problem
The function `ResetSnappShopInventoryAsync()` exists (line ~2416) but is **NEVER CALLED** anywhere in the pricing pipeline.

### Current (Broken) Flow
```
1. Load Google Sheet data
2. Filter rows where Status = "OK" 
3. For each filtered row:
   - Get supplier prices from database
   - Calculate floor price
   - Update SnappShop with new price and stock
4. ❌ Products NOT in filtered list keep their OLD inventory and prices!
```

### Correct Flow (Required)
```
1. Load Google Sheet data
2. ✅ RESET all product inventory to 0 (call ResetSnappShopInventoryAsync)
3. Filter rows where Status = "OK"
4. For each filtered row:
   - Get supplier prices from database
   - Calculate floor price  
   - Update SnappShop with new price and stock (sets stock back to configured value)
```

---

## Impact Analysis

### Scenario: Product Removed from Active List
1. Product "Galaxy S24" was in Google Sheet with Status="OK", Stock=5, Price=50,000,000
2. User changes Status to "disabled" or removes the row
3. Calculator runs but skips this product (not in filtered list)
4. **Result**: Product remains available on SnappShop with Stock=5, Price=50,000,000
5. **Loss**: If supplier price increased, you sell at old (lower) price

### Scenario: Supplier Price Not Found
1. Product "Redmi A5 Gold 128GB" is in sheet with Status="OK"
2. Crawler fails to get price for this color/model combination
3. Calculator skips this product (no supplier price)
4. **Result**: Product remains available with OLD price from last successful run
5. **Loss**: If market price changed, you sell at outdated price

---

## Technical Details

### Existing Reset Function (Line ~2416)
```csharp
private async Task<(bool Success, int StockResetCount, int DisabledCount)> ResetSnappShopInventoryAsync(bool alsoDisable)
{
    var (stockOk, stockCount) = await ChangeAllProductStockAsync();  // Sets stock to 0
    
    bool success = stockOk;
    int disabledCount = 0;

    if (alsoDisable)
    {
        var (disableOk, disabled) = await DisableAllProductAsync();
        success = success && disableOk;
        disabledCount = disabled;
    }

    return (success, stockCount, disabledCount);
}
```

### ChangeAllProductStockAsync Function (Line ~2527)
```csharp
private async Task<(bool Success, int AffectedCount)> ChangeAllProductStockAsync(int stock = 0)
{
    // Reads all products from SnappShopProducts table
    // Calls SnappShop API to set stock = 0 for all products
    // Uses batch updates (50 products per API call)
}
```

### Where Reset Should Be Called
In `RunCalculatorAsync()` (line ~1145), add reset call BEFORE the foreach loop:

```csharp
// Line ~1230 - BEFORE: foreach (var data in filteredValues)

// ADD THIS:
if (!_settings.IsQaMode && _settings.Calculator.SnappShop.ResetInventoryBeforeUpdate)
{
    _logger.Warning("{Method}: Resetting all product inventory to 0 before update...", GetThis());
    var (resetOk, resetCount, _) = await ResetSnappShopInventoryAsync(alsoDisable: false);
    if (resetOk)
    {
        _logger.Warning("{Method}: Reset inventory for {Count} products", GetThis(), resetCount);
    }
    else
    {
        _logger.Error("{Method}: Failed to reset inventory!", GetThis());
        // Optionally: return false to abort the run
    }
}

foreach (var data in filteredValues)
{
    // ... existing code
}
```

### Add New Setting
In `appsettings.json` under `Calculator.SnappShop`:
```json
{
  "Calculator": {
    "SnappShop": {
      "ResetInventoryBeforeUpdate": true,  // NEW SETTING
      "Stock": 5,
      // ... other settings
    }
  }
}
```

In `SettingsModel.cs`, add:
```csharp
public class SnappShopSettings
{
    public bool ResetInventoryBeforeUpdate { get; set; } = true;
    // ... existing properties
}
```

---

## Fix Implementation Steps

### Step 1: Add Setting (Optional but Recommended)
File: `Client/VWare.Calculator.Service/appsettings.json`
```json
"SnappShop": {
    "ResetInventoryBeforeUpdate": true,
    // ... existing settings
}
```

File: `Domains/Models/Calculator/SettingsModel.cs` (find SnappShopSettings class)
```csharp
public bool ResetInventoryBeforeUpdate { get; set; } = true;
```

### Step 2: Add Reset Call in RunCalculatorAsync
File: `Client/VWare.Calculator.Service/Infrastructure/Core.cs`

Find line ~1228 (just before `foreach (var data in filteredValues)`):
```csharp
var fetchedSnapshotUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

// INSERT NEW CODE HERE ↓↓↓
```

Add this code block:
```csharp
// === INVENTORY RESET BEFORE UPDATE ===
// Reset all product inventory to 0 before updating active products.
// This ensures products removed from the sheet or without supplier prices
// are not left available for purchase with outdated prices.
if (!_settings.IsQaMode)
{
    var shouldReset = _settings.Calculator.SnappShop.ResetInventoryBeforeUpdate;
    if (shouldReset)
    {
        _logger.Warning("{Method}: === INVENTORY RESET PHASE ===", GetThis());
        _logger.Warning("{Method}: Resetting all product inventory to 0...", GetThis());
        Console.WriteLine("Resetting all product inventory to 0...");
        
        var (resetOk, resetCount, _) = await ResetSnappShopInventoryAsync(alsoDisable: false);
        
        if (resetOk)
        {
            _logger.Warning("{Method}: Successfully reset inventory for {Count} products", GetThis(), resetCount);
            Console.WriteLine($"Reset inventory for {resetCount} products");
        }
        else
        {
            _logger.Error("{Method}: Failed to reset inventory! Aborting to prevent stale data.", GetThis());
            Console.WriteLine("ERROR: Failed to reset inventory!");
            return false;  // Abort the run to prevent inconsistent state
        }
        
        _logger.Warning("{Method}: === END INVENTORY RESET ===", GetThis());
    }
    else
    {
        _logger.Warning("{Method}: Inventory reset is DISABLED (ResetInventoryBeforeUpdate=false)", GetThis());
    }
}
else
{
    _logger.Warning("{Method}: QA MODE - Skipping inventory reset", GetThis());
    Console.WriteLine("QA MODE: Skipping inventory reset");
}
// === END INVENTORY RESET ===

foreach (var data in filteredValues)
{
```

### Step 3: Test with QA Mode First
1. Set `IsQaMode: true` in appsettings.json
2. Run the calculator
3. Check logs for "Resetting all product inventory" message
4. Verify no actual API calls are made

### Step 4: Deploy to Production
1. Set `IsQaMode: false`
2. Set `ResetInventoryBeforeUpdate: true`
3. Run the calculator
4. Verify all products are reset then updated

---

## Verification Queries

### Check Products with Stale Inventory
Run this SQL against VWareCrawlerDB to find products that might have stale data:

```sql
-- Products in SnappShop DB that are NOT in the latest calculator run
SELECT sp.Id, sp.Link, sp.Sku, sp.IsActive
FROM SnappShopProducts sp
WHERE sp.IsActive = 1
  AND NOT EXISTS (
    SELECT 1 FROM SnappShopOfferSnapshots sos
    WHERE sos.SnappShopProductId = sp.Id
      AND sos.CrawledAtUtc > DATEADD(HOUR, -1, GETUTCDATE())
  );
```

### Check Calculator Run Coverage
```sql
-- Compare total products vs updated products in last run
SELECT 
    (SELECT COUNT(*) FROM SnappShopProducts WHERE IsActive = 1) as TotalProducts,
    (SELECT COUNT(DISTINCT SnappShopProductId) 
     FROM SnappShopOfferSnapshots 
     WHERE CrawledAtUtc > DATEADD(HOUR, -1, GETUTCDATE())) as UpdatedInLastRun;
```

---

## Risk Assessment

### Without This Fix
- **High Risk**: Products remain purchasable at outdated prices
- **Financial Impact**: Losses on every order for stale products
- **Customer Impact**: Orders fulfilled at wrong prices

### With This Fix
- **Mitigation**: All products start at 0 inventory each run
- **Only active products**: Products with OK status and valid prices get stock
- **Safe Default**: If anything fails, product is unavailable (not incorrectly available)

### Potential Side Effects
- **Longer run time**: Additional API calls to reset inventory (~50 products/batch)
- **Brief unavailability**: Products unavailable for a few seconds during reset
- **Recommendation**: Run during low-traffic hours if possible

---

## Alternative Approaches

### Option A: Reset Before Update (Recommended)
- Reset all → Update active products
- **Pros**: Simple, safe, guaranteed consistency
- **Cons**: Brief unavailability window

### Option B: Track and Reset Stale Products
- Track which products were updated
- After run, reset only products NOT updated
- **Pros**: No unavailability window
- **Cons**: More complex, risk of tracking errors

### Option C: Use SnappShop Scheduled Availability
- Set product availability windows via API
- Products auto-disable outside windows
- **Pros**: No manual reset needed
- **Cons**: Requires SnappShop API support

---

## Summary

| Item | Details |
|------|---------|
| **Bug Type** | Missing function call |
| **Location** | `Core.cs` - `RunCalculatorAsync()` |
| **Fix** | Call `ResetSnappShopInventoryAsync()` before product update loop |
| **Risk** | High - causing financial losses |
| **Effort** | Low - ~20 lines of code |
| **Testing** | Use QA mode first |

---

## Quick Fix (Minimal Change)

If you want the absolute minimal fix without new settings:

In `Core.cs`, find line ~1230 (before `foreach (var data in filteredValues)`), add:

```csharp
// CRITICAL FIX: Reset inventory before update to prevent stale products
if (!_settings.IsQaMode)
{
    await ResetSnappShopInventoryAsync(alsoDisable: false);
}
```

That's it. This single line fixes the critical bug.
