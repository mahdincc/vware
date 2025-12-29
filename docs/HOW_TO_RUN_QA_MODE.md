# How to Run Calculator in QA Mode

## Overview

QA Mode allows you to run the full Calculator pricing pipeline without making any changes to the SnappShop panel. This is useful for:

- **Testing pricing logic** without affecting live prices
- **Validating configuration changes** before deploying to production
- **Debugging issues** by seeing what the Calculator would do
- **Generating reports** of pricing decisions

## How QA Mode Works

In QA Mode:
1. The full pricing pipeline runs exactly as in Live mode
2. All skip conditions, supplier matching, and pricing calculations execute normally
3. **SnappShop API calls are blocked** - no prices are updated in the panel
4. Results are logged to the console and log files
5. Run summary shows what **would have been updated**

## How to Run QA Mode

### Option 1: CLI Command (Recommended for Testing)

Run the Calculator once in QA mode from the command line:

```bash
VWare.Calculator.Service.exe --qa-mode
```

This will:
- Set RunMode to QA for this execution
- Activate the SnappShopApiGuard
- Run the full pricing pipeline
- Log results (no API calls made)

### Option 2: Configuration Setting

Set the `RunMode` in `appsettings.json`:

```json
"Settings": {
    "RunMode": "QA",
    ...
}
```

Then run the service normally. All runs will be in QA mode until you change it back to "Live".

## Expected Output

When running in QA mode, you'll see:

```
Calculator QA MODE: Starting full Calculator run in QA mode...
Calculator QA MODE: SnappShop API calls are DISABLED
Calculator QA MODE: Results will be written to Google Sheets SnappShopQA tab
SnappShopApiGuard: Mode set to QA
...
[Normal processing logs]
...
QA MODE: Skipped Panel API update for [productId]
QA MODE: Skipped Automation API batch update for [N] products
...
=== CALCULATOR RUN SUMMARY ===
Run Mode: QA (No API Updates)
Total items processed: 127
Skip reasons breakdown:
  - NoPriceList (no supplier data): 5
  - EmptyLink: 2
  - NoSupplierPrices (no buy price > 0): 15
  ...
SUCCESS count: 36
QA MODE: API calls blocked, 36 products would have been updated
=== END SUMMARY ===
```

## Guard Protection

QA Mode includes a fail-safe guard (`SnappShopApiGuard`) that:

1. **Validates** every SnappShop API call path
2. **Blocks** calls if mode is QA
3. **Throws** if code tries to bypass the guard

If you see errors like:
```
BLOCKED: SnappShop API call 'ProductUpdateAsync' is not allowed in QA mode
```

This means the guard is working correctly, preventing accidental updates.

## Files Created

The QA Mode infrastructure includes:

| File | Purpose |
|------|---------|
| `Infrastructure/Qa/RunMode.cs` | Enum defining Live/QA modes |
| `Infrastructure/Qa/SnappShopApiSink.cs` | Guard and live sink wrapper |
| `Infrastructure/Qa/GoogleSheetsQaSink.cs` | QA output to Google Sheets |
| `Infrastructure/Qa/CalculatorQaRow.cs` | Data contract for QA results |
| `Infrastructure/Qa/ErrorFlag.cs` | Error token aggregation |
| `Infrastructure/Qa/ICalculatorResultSink.cs` | Sink abstraction interface |

## Configuration Reference

### RunMode Values

| Value | Description |
|-------|-------------|
| `Live` | (Default) Updates SnappShop panel via API |
| `QA` | Runs full pipeline but blocks all API calls |

### CLI Commands

| Command | Description |
|---------|-------------|
| `--qa-mode` | Run once in QA mode (no API updates) |
| `--qa` | Legacy QA export to different sheet |
| `--sync-products` | Sync products to database |
| `--help` | Show all available commands |

## Troubleshooting

### "InvalidOperationException: QA mode"

This error means the guard correctly blocked an API call. This is expected behavior in QA mode.

### "SnappShopApiGuard: Mode set to QA"

This warning confirms QA mode is active. All API calls will be blocked.

### No products updated in Live mode

Check that:
1. `RunMode` is set to `Live` in config (or not set at all)
2. You're not using the `--qa-mode` CLI flag
3. The guard wasn't accidentally left in QA state

## Best Practices

1. **Always run QA mode first** when making pricing logic changes
2. **Check the run summary** to verify expected behavior
3. **Compare QA results** with previous runs to catch regressions
4. **Use the CLI flag** for one-off testing rather than changing config
