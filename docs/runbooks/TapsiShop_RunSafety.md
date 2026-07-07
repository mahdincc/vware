# TapsiShop Run Safety Runbook

**Date:** 2026-01-04
**Author:** Claude Code (Automated)
**Status:** Implemented and Tested

---

## Overview

This runbook documents two production hardening features for the TapsiShop service:

1. **Run-Level Concurrency Guard (RunLock)** - Prevents multiple service instances from running simultaneously
2. **Fallback Local CSV Report** - Ensures QA data is preserved when Google Sheets fails in LIVE mode

---

## Part 1: RunLock (Concurrency Guard)

### Purpose

Prevents data corruption and duplicate API calls that could occur if multiple instances of the TapsiShop service run concurrently.

### How It Works

1. **Acquisition**: At the start of `Worker.StartAsync`, a filesystem lock is acquired:
   - Creates an exclusive file lock on `Cache/Locks/Viravin.TapsiShop.Service.lock`
   - If lock cannot be acquired, throws `InvalidOperationException` and exits
   - Lock info (PID, machine name, timestamp) is written to the lock file for diagnostics

2. **Release**: Lock is released in a `finally` block, ensuring release even if the run fails

3. **File Options**: Lock uses `FileOptions.DeleteOnClose` for automatic cleanup

### Configuration

```json
// appsettings.json
{
  "RunLock": {
    "Enabled": true,
    "LockFilePath": "Cache/Locks/Viravin.TapsiShop.Service.lock",
    "FailFastOnConflict": true
  }
}
```

### Log Messages

**Successful acquisition:**
```
Tapsi Worker: Run lock acquired. LockFile=Cache/Locks/Viravin.TapsiShop.Service.lock
```

**Failed acquisition (another instance running):**
```
Tapsi Worker: Failed to acquire run lock. Another instance may be running. LockFile=Cache/Locks/Viravin.TapsiShop.Service.lock
```

**Release:**
```
Tapsi Worker: Run lock released.
```

### Troubleshooting

| Symptom | Cause | Resolution |
|---------|-------|------------|
| "Cannot start TapsiShop Worker" error | Another instance is running | Wait for other instance to finish, or terminate it |
| Stale lock file exists | Previous instance crashed without cleanup | Delete the lock file manually (DeleteOnClose should prevent this) |
| Lock not acquired (no error) | RunLock disabled | Check `RunLock:Enabled` in config |

### Manual Lock Inspection

```powershell
# Check if lock file exists
Get-Item "Cache\Locks\Viravin.TapsiShop.Service.lock" -ErrorAction SilentlyContinue

# View lock info (if file exists but is stale)
Get-Content "Cache\Locks\Viravin.TapsiShop.Service.lock"
```

---

## Part 2: Fallback CSV Writer

### Purpose

Prevents data loss when Google Sheets QA sink fails during LIVE mode runs. Instead of losing the QA rows, they are written to a local CSV file for later manual import.

### How It Works

1. **Trigger**: When `SaveAsync` returns failure or throws exception in LIVE mode
2. **Action**: `TapsiFallbackCsvWriter.WriteFallbackCsv()` writes rows to CSV
3. **Location**: `Cache/QA-Fallback/TapsiShopQA-{timestamp}-{runId}.csv`
4. **Format**: UTF-8 with BOM, matching Google Sheets column order (A-Z)

### QA Mode vs LIVE Mode Behavior

| Scenario | QA Mode | LIVE Mode |
|----------|---------|-----------|
| Google Sheets fails | Throws exception (fail-fast) | Writes fallback CSV and continues |
| Unexpected error | Throws exception | Writes fallback CSV and continues |

### CSV Column Order (A-Z)

```
RunId, TimestampUtc, TimestampLocal, SKU, HSIN, SupplierName,
SupplierPriceToman, SupplierPriceRial, CrawledAt, TargetOriginalPrice,
TargetSpecialPrice, TargetStock, GuardVerdict, GuardReason,
DiffDetected, RemoteOriginalPrice, RemoteSpecialPrice, RemoteStock,
ReferenceCode, ApiResult, ApiMessage, RetryCount, TokenRefreshed,
CategoryKey, AchievedMarginPercent, ErrorFlag
```

### Log Messages

**Fallback written:**
```
QaSink: Wrote fallback CSV to Cache/QA-Fallback/TapsiShopQA-20260104-123456-abcd1234.csv for batch 3
```

**Fallback after exception:**
```
QaSink: Wrote fallback CSV to Cache/QA-Fallback/TapsiShopQA-20260104-123456-abcd1234.csv for batch 3 after exception
```

### Recovering Data from Fallback CSVs

1. **Locate fallback files:**
   ```powershell
   Get-ChildItem -Path "Cache\QA-Fallback\*.csv" | Sort-Object LastWriteTime -Descending
   ```

2. **Import to Google Sheets:**
   - Open the target TapsiShopQA sheet
   - File > Import > Upload the CSV
   - Select "Append to current sheet"
   - Import data

3. **Verify and cleanup:**
   - Confirm row counts match
   - Archive or delete imported CSV files

### Monitoring

Check for fallback files periodically:

```powershell
# Count fallback files (should be 0 in normal operation)
(Get-ChildItem -Path "Cache\QA-Fallback\*.csv" -ErrorAction SilentlyContinue).Count

# List recent fallback files
Get-ChildItem -Path "Cache\QA-Fallback\*.csv" -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending |
    Select-Object Name, LastWriteTime, Length -First 10
```

---

## Files Changed

| File | Purpose |
|------|---------|
| `Core/Locking/IRunLock.cs` | RunLock interface |
| `Core/Locking/FileRunLock.cs` | Filesystem-based lock implementation |
| `Core/Qa/TapsiFallbackCsvWriter.cs` | CSV fallback writer |
| `Options/RunLockOptions.cs` | Configuration for RunLock |
| `Worker.cs` | Integration of both features |
| `Program.cs` | DI registration for RunLock |

---

## Tests

### RunLock Tests (9 tests)

- `TryAcquireAsync_FirstInstance_ReturnsTrue`
- `TryAcquireAsync_SecondInstance_ReturnsFalse`
- `Release_AfterAcquire_AllowsNewAcquisition`
- `TryAcquireAsync_WhenDisabled_ReturnsTrue`
- `TryAcquireAsync_TwiceOnSameInstance_ReturnsTrue`
- `Release_WithoutAcquire_NoOp`
- `Dispose_ReleasesLock`
- `LockFilePath_ReturnsConfiguredPath`
- `LockFile_CreatesDirectoryIfNeeded`

### Fallback CSV Tests (10 tests)

- `WriteFallbackCsv_EmptyRows_ReturnsNull`
- `WriteFallbackCsv_SingleRow_WritesCsvWithHeader`
- `WriteFallbackCsv_MultipleRows_WritesAllRows`
- `WriteFallbackCsv_ValueWithComma_EscapesCorrectly`
- `WriteFallbackCsv_ValueWithQuote_EscapesCorrectly`
- `WriteFallbackCsv_SkippedRow_WritesApiResultSkipped`
- `WriteFallbackCsv_CreatesDirectoryIfNeeded`
- `WriteFallbackCsv_FileNameContainsRunIdAndTimestamp`
- `WriteFallbackCsv_HasUtf8BomForExcel`
- `WriteFallbackCsv_ColumnOrder_MatchesGoogleSheetsSchema`

### Running Tests

```bash
# Run all new tests
dotnet test Client/Viravin.TapsiShop.Service.Tests --filter "FullyQualifiedName~RunLock|FullyQualifiedName~FallbackCsv"

# Run full test suite
dotnet test Client/Viravin.TapsiShop.Service.Tests
```

---

## Verification Checklist

### Pre-Deployment

- [ ] Build succeeds with 0 errors
- [ ] All 19 new tests pass
- [ ] `RunLock:Enabled` configured in appsettings.json (default: true)
- [ ] Lock directory path is writable

### Post-Deployment

- [ ] First run acquires lock successfully
- [ ] Second concurrent run fails with "another instance" error
- [ ] Lock is released after run completes
- [ ] Google Sheets failures trigger CSV fallback (test by temporarily misconfiguring credentials)

---

## Emergency Procedures

### Force-Clear Stale Lock

If a lock file exists from a crashed process:

```powershell
# Verify no TapsiShop process is running
Get-Process | Where-Object { $_.ProcessName -like "*TapsiShop*" }

# Delete stale lock
Remove-Item "Cache\Locks\Viravin.TapsiShop.Service.lock" -Force
```

### Disable RunLock Temporarily

```json
{
  "RunLock": {
    "Enabled": false
  }
}
```

**Warning:** Disabling RunLock removes concurrency protection. Use only for debugging.
