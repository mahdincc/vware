# TapsiShop QA Sink Hardening Report

**Date:** 2026-01-04
**Author:** Claude Code (Automated)
**Status:** Implemented and Tested

---

## Overview

This report documents the hardening of the QA sink integration in `Viravin.TapsiShop.Service` to prevent duplicate rows, lost rows on API exceptions, and improve end-to-end traceability.

---

## Problems Addressed

### P0-1: Duplicate Rows Per SKU in Same Run (FIXED)
**Problem:** A SKU could appear in multiple batches due to pagination, merge, or retry logic. The existing implementation would append duplicate rows to the Google Sheet.

**Solution:** Added a run-scoped `HashSet<string> qaWrittenSkus` that tracks all SKUs written during the run. Before calling `SaveAsync`, rows are filtered to exclude already-written SKUs.

**Implementation:**
- `Worker.cs:293-294`: Added `qaWrittenSkus` HashSet
- `Worker.cs:527-540`: Dedupe filter before SaveAsync
- Logs dedupe stats: `rowsBefore`, `rowsAfter`, `duplicatesSkipped`

### P0-2: Lost QA Rows When UpdateProductsAsync Throws (FIXED)
**Problem:** QA rows were only written after the API call. If the API call threw an exception (timeouts, 5xx, 401, 429), no rows were written and traceability was lost.

**Solution:** Implemented always-write semantics with try/catch pattern:
1. API call is wrapped in try/catch
2. On exception: rows are marked with `ApiResult="EXCEPTION"` and `ApiMessage=<short error>`
3. QA rows are always written, even after exception
4. Exception is re-thrown only after rows are saved (in QA mode)

**Implementation:**
- `Worker.cs:503-518`: Exception handler marks rows with "EXCEPTION" status
- `Worker.cs:522-592`: Always-write logic after API call block
- `Worker.cs:594-598`: Re-throw API exception after rows are written
- `Worker.cs:1571-1582`: `TruncateExceptionMessage` helper (max 200 chars)

### P0-3: Missing Correlation ReferenceCode (ALREADY IMPLEMENTED)
**Problem:** Without a deterministic referenceCode in QA rows and request payloads, debugging was difficult.

**Status:** Already implemented correctly:
- `Worker.cs:412`: `referenceCode = $"{runId}:{pricingInput.Sku}:update"`
- `Worker.cs:419`: referenceCode set in product payload
- `Worker.cs:1439`: referenceCode copied to QA row from report row
- `TapsiProductViewModel.cs:20`: referenceCode field in product model

**Enhancement:** Added explicit `GenerateReferenceCode` helper method for consistency:
- `Worker.cs:1584-1591`: `GenerateReferenceCode(runId, sku)` static method

---

## Files Changed

| File | Changes |
|------|---------|
| `Worker.cs` | Added `qaWrittenSkus`, `qaSinkFailures` tracking; restructured batch loop with try/catch for API calls; added dedupe logic before SaveAsync; added `TruncateExceptionMessage` and `GenerateReferenceCode` helpers |
| `QaSinkHardeningTests.cs` | NEW: 12 unit tests for dedupe, exception handling, and referenceCode |

---

## Test Coverage

### New Tests (12 tests, all passing)

**P0-1 Dedupe Tests:**
- `Dedupe_SameSkuInBatch_OnlyFirstRowKept`
- `Dedupe_SameSkuAcrossBatches_OnlyFirstBatchRowWritten`
- `Dedupe_CaseInsensitive`

**P0-2 Exception Tests:**
- `FakeApiClient_ThrowsException_QaRowsStillContainExceptionStatus`
- `TruncateExceptionMessage_LongMessage_Truncated`
- `TruncateExceptionMessage_ShortMessage_NotTruncated`
- `TruncateExceptionMessage_NullMessage_UsesTypeName`

**P0-3 ReferenceCode Tests:**
- `GenerateReferenceCode_Deterministic_SameInputsSameOutput`
- `GenerateReferenceCode_DifferentSku_DifferentCode`
- `GenerateReferenceCode_DifferentRunId_DifferentCode`
- `ProductModel_SerializesReferenceCode`
- `TapsiQaRow_HasReferenceCodeField`

---

## How to Verify

### Build
```bash
cd "D:\Games\V Ware\codex\VWare"
dotnet build Client/Viravin.TapsiShop.Service -c Debug
```

### Run Tests
```bash
# Run hardening tests only
dotnet test Client/Viravin.TapsiShop.Service.Tests --filter "FullyQualifiedName~QaSinkHardening"

# Run all tests
dotnet test Client/Viravin.TapsiShop.Service.Tests
```

### Expected Log Lines

**P0-1 Dedupe (when duplicates detected):**
```
QaSink: Batch {N} dedupe: rowsBefore=5, rowsAfter=3, duplicatesSkipped=2
```

**P0-2 Exception Handling:**
```
Tapsi Worker: UpdateProductAsync threw exception for batch {N}
QaSink: Batch {N} wrote {M} rows in {X}ms  # QA rows still written
```

**P0-3 ReferenceCode:**
```
Tapsi pricing audit: ... ReferenceCode={runId}:{sku}:update
```

---

## Mode Behavior Summary

| Scenario | QA Mode | Live Mode |
|----------|---------|-----------|
| API throws exception | Write QA rows, then re-throw | Write QA rows, log error, continue |
| QA sink fails | Throw (fail-fast) | Log warning, increment `qaSinkFailures`, continue |
| Duplicate SKU in run | Skip (log dedupe stats) | Skip (log dedupe stats) |

---

## Assumptions

1. **SKU uniqueness is case-insensitive:** The dedupe set uses `StringComparer.OrdinalIgnoreCase`
2. **Exception messages may be long:** Messages are truncated to 200 characters for storage
3. **ReferenceCode format:** `{runId}:{sku}:update` (or `:disable` for disable operations)

---

## Known Limitations

1. **Pre-existing test failures:** 2 fuzzy match tests (`SyncProductsToRobotSheetAsync_fuzzy_match_*`) were already failing before this change and remain unaffected
2. **No retry on sink failure in Live mode:** If SaveAsync fails, rows are not retried (logged and counted only)

---

## Metrics

- **Build:** 0 errors, warnings only from NuGet constraints
- **Tests:** 85 passed, 2 failed (pre-existing, unrelated)
- **New tests:** 12 added, all passing
