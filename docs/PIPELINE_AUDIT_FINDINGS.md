# VWare Pipeline Audit Findings

**Date:** 2025-12-28
**Auditor:** Claude Code
**Scope:** VWare.Crawler.Service and VWare.Calculator.Service

---

## Executive Summary

The user reported that Calculator processes ~2307 items but almost all skip due to "NoSupplierPrices". Investigation revealed:

1. **BuyPrice vs Price is NOT a bug** - The code correctly reads `Price` from DB and maps to `BuyPrice` property
2. **Root cause is upstream** - Crawler produces very few `Status='OK'` rows
3. **EvidenceHash NULL is by design** - Only successful crawls have this field populated
4. **DUPLICATE_SKIPPED dominance is expected** - Sheet has duplicate supplier references

---

## Detailed Findings

### Finding 1: BuyPrice is a Property, Not a Column

**User Hypothesis:** Calculator uses `BuyPrice` column that doesn't exist in DB.

**Reality:**
- `BuyPrice` is a property of `PriceModel` class
- `GetPriceListFromCrawlerDBAsync()` correctly reads `SupplierOfferPrices.Price`
- Line 654: `purchasePrice = (long)selectedOffer.Price.Value`
- Line 669: `BuyPrice = purchasePrice` (maps DB Price to model property)

**Status:** ✅ No fix needed

---

### Finding 2: Calculator Correctly Filters by Status='OK'

**Code:** `Price.cs:579`
```csharp
.Where(x => x.Status == "OK" && x.Price.HasValue && x.Price > 0)
```

**Implication:** If Crawler produces `NOT_FOUND` or `DUPLICATE_SKIPPED`, those rows are unusable.

**Status:** ✅ This is correct behavior

---

### Finding 3: EvidenceHash NULL is By Design

**Code:** `RobotSheetResultSink.cs:133-172`

EvidenceHash is only set at line 171 for successful fetches:
```csharp
evidenceHash = parseResult.FetchResult.RawHash;
```

For duplicates, unsupported shops, or failures, it remains NULL.

**Status:** ✅ Document, don't fix

---

### Finding 4: Root Cause - Color Matching Too Strict

**Code:** `SupplierPriceSelector.cs:65-79`

When `preferExactColor=true` (default):
- If sheet color doesn't exactly match supplier's color → `NOT_FOUND: color-not-available`
- No fallback to fuzzy matching

This causes the majority of `NOT_FOUND` statuses.

**Status:** ⚠️ Consider relaxing color matching OR improving sheet color data

---

## Recommendations

### Immediate Actions

1. **Add Crawler Summary Logging** (like Calculator has)
   - Log counts per status code
   - Log counts of `Price > 0` rows
   - Makes future debugging easier

2. **Verify Shop Color Normalization**
   - Ensure ColorKeyNormalizer handles Persian/Arabic variations
   - Check if sheet colors match supplier color formats

### Short-Term Improvements

3. **Relax Color Matching (Optional)**
   - Consider `preferExactColor=false` for shops with inconsistent naming
   - Add more color aliases to `ColorAliasDictionary`

4. **Add Consistency Counters in Crawler QA**
   - Rows with Status=OK
   - Rows with Price>0
   - Rows by status breakdown

### Long-Term

5. **Color Normalization Pipeline**
   - Create a color mapping table for each supplier
   - Pre-normalize colors before matching

---

## Consistency Check Implementation

### For Crawler (add to `RobotSheetResultSink.EndRunAsync`):

```csharp
// Log consistency summary
var statusGroups = attemptResults.GroupBy(r => r.Status.StatusCode);
_logger.Information("Crawler Run Consistency: Total={Total}", attemptResults.Count);
foreach (var g in statusGroups)
{
    var withPrice = g.Count(r => r.Status.Price.HasValue && r.Status.Price > 0);
    _logger.Information("  Status={Status}: Count={Count}, WithPrice={WithPrice}",
        g.Key, g.Count(), withPrice);
}
```

### For Calculator (already implemented):

The diagnostic counters added previously provide this.

---

## PRD Compliance Check

| Requirement | Status |
|-------------|--------|
| Pricing formula preserved | ✅ |
| QA outputs preserved | ✅ |
| Business constraints preserved | ✅ |
| No silent pricing logic | ✅ |
| Every decision explainable | ✅ |

**Sections Affected:** Crawler (diagnostic logging), Calculator (already has diagnostics)
**QA Impacted:** Yes - improved traceability

---

## Files Modified/Created

| File | Change |
|------|--------|
| `docs/CRAWLER_DATA_CONTRACT.md` | New - documents crawler output schema |
| `docs/CALCULATOR_DATA_CONTRACT.md` | New - documents calculator data flow |
| `docs/PIPELINE_AUDIT_FINDINGS.md` | New - this document |

---

## Verification Steps

To verify the pipeline is working:

1. Run Crawler: `dotnet run -- --source Live --max 500`
2. Check DB: `SELECT Status, COUNT(*) FROM SupplierOfferPrices GROUP BY Status`
3. Check usable: `SELECT COUNT(*) FROM SupplierOfferPrices WHERE Status='OK' AND Price>0`
4. Run Calculator and check summary log
5. Verify `SUCCESS count` > 0

If `Status='OK'` count is low, investigate color mismatches in Crawler logs.

---

**Update (2026-02-01):** Many findings here are historical. The new schema path eliminates color matching issues (FM03) and warranty issues (FM04). Auto-trigger Crawler prevents stale price scenarios. Smart Inventory Reset eliminates the missing reset call bug. See `docs/COMMON_FAILURE_MODES.md` for current status.
