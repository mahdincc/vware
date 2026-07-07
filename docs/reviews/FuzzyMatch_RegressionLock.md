# Fuzzy Match Regression Lock Tests

**Date:** 2026-01-04
**Author:** Claude Code (Automated)
**Status:** Implemented

---

## Purpose

These tests prevent accidental weakening of the fuzzy matching pipeline. They serve as "locks" that fail immediately if someone:
- Lowers production thresholds
- Disables model comparison
- Introduces nondeterministic selection behavior

---

## What Is Locked

### A) Threshold Lock (3 tests)

| Setting | Locked Value | Purpose |
|---------|--------------|---------|
| `TapsiSyncSettings.MinScoreForMatch` | `95` | Secondary threshold requiring >95% Jaccard similarity |
| `RobotSheetSyncOptions.MatchThreshold` | `0.65` | Primary threshold for candidate filtering |

**Why locked:** These thresholds prevent false-positive matches. Lowering them risks matching products incorrectly (e.g., "iPhone 15" to "iPhone 16").

**Tests:**
- `threshold_defaults_MinScoreForMatch_equals_95`
- `threshold_defaults_MatchThreshold_equals_065`
- `threshold_defaults_are_not_weakened`

---

### B) Model Comparison Lock (3 tests)

**What:** Ensures the `GetStructuredMismatchReason` method compares model strings and rejects mismatches.

**Location:** `TapsiProductsSyncService.cs` lines 676-679

```csharp
if (BothNonEmpty(robot.Model, tapsi.Model) &&
    !string.Equals(robot.Model, tapsi.Model, StringComparison.OrdinalIgnoreCase))
{
    return $"model mismatch (robot={robot.Model}, tapsi={tapsi.Model})";
}
```

**Why locked:** Model comparison prevents matching different product generations (e.g., Galaxy S23 vs S24, iPhone 15 vs 16) even when other tokens match.

**Tests:**
- `model_comparison_is_enabled_and_enforced` - Rejects model mismatch
- `model_comparison_allows_exact_model_match` - Accepts exact match
- `model_comparison_rejects_different_iphone_generations` - Real-world example

---

### C) Determinism Lock (2 tests)

**What:** Ensures repeated matching with the same input always selects the same winner.

**Why locked:** Nondeterministic selection could cause:
- Different results on each run
- Flaky tests
- Unpredictable production behavior

**Tests:**
- `fuzzy_match_selection_is_deterministic` - 50 iterations with 5 candidates
- `fuzzy_match_tiebreak_is_deterministic` - 25 iterations with identical-score candidates

---

## Test File Location

```
Client/Viravin.TapsiShop.Service.Tests/MatchingRegressionLockTests.cs
```

---

## How to Update Safely If Business Rules Change

### Scenario 1: Intentionally Lower MinScoreForMatch

1. **Get explicit approval** from product owner for the new threshold
2. **Document the reason** for the change (e.g., "Business requires matching with 80% similarity for new product category")
3. **Update both:**
   - `TapsiSyncSettings.cs`: Change default value
   - `MatchingRegressionLockTests.cs`: Update `threshold_defaults_MinScoreForMatch_equals_95` assertion
4. **Run all tests** to verify no regressions
5. **Add a comment** in the test explaining the new threshold

### Scenario 2: Disable Model Comparison for Specific Cases

1. **Do NOT remove** the model comparison code
2. **Add a configuration flag** if needed (e.g., `SkipModelComparisonForCategory`)
3. **Add a new test** verifying the flag's default is `false`
4. **Update regression lock test** to verify the flag exists and defaults correctly

### Scenario 3: Change Selection Algorithm

1. **Ensure new algorithm is deterministic** (stable sort, consistent tie-break)
2. **Run determinism tests** to verify consistency
3. **If tie-break behavior changes**, update `fuzzy_match_tiebreak_is_deterministic` expected behavior

---

## Running the Tests

```bash
# Run only regression lock tests
dotnet test Client/Viravin.TapsiShop.Service.Tests --filter "FullyQualifiedName~MatchingRegressionLockTests"

# Run all tests including regression locks
dotnet test Client/Viravin.TapsiShop.Service.Tests
```

---

## Test Summary

| Test Category | Count | Purpose |
|--------------|-------|---------|
| Threshold Lock | 3 | Verify threshold defaults |
| Model Comparison Lock | 3 | Verify model comparison is active |
| Determinism Lock | 2 | Verify consistent selection |
| **Total** | **8** | |

---

## Historical Context

These tests were added after a previous incident where failing fuzzy match tests were "fixed" by:
- Setting `MinScoreForMatch = 0` (bypassed threshold)
- Adding `[Fact(Skip = "...")]` (hid failures)
- Removing model comparison code (weakened safety)

All these workarounds were reverted. These regression lock tests ensure such workarounds are caught immediately.
