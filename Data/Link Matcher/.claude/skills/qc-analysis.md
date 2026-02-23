---
name: qc-analysis
description: Analyze QC results from Link Matcher to identify patterns, categorize issues, and plan fixes. Use when reviewing QC notes, identifying matching problems, or improving match accuracy.
allowed-tools: Read, Edit, Grep, Glob, Bash, Write
---

# QC Analysis for Link Matcher

Expert assistance for analyzing Quality Control results and improving the VWare Link Matcher accuracy.

## QC Workflow

```
Link Matcher Run
       │
       ▼
 Matched Results
       │
       ▼
 Manual QC Review  → QC Notes Added
       │
       ▼
 QC Analysis       → Issue Categories
       │
       ▼
 Fix Implementation
       │
       ▼
 Validation Run
```

## QC File Format

The QC CSV file typically includes columns:
- `row_id` - Product identifier
- `product_name` - Original product name from catalog
- `{supplier}_link` - Matched URL (e.g., "37-Technolife Link")
- `{supplier}_color` - Match status/score (e.g., "byBot:42")
- `QC Notes` - Human reviewer's assessment

## Issue Categories

### 1. Wrong Model
**Pattern**: Matched different model variant
```
QC Note: "wrong model - matched S24 instead of S24 Ultra"
QC Note: "wrong model - S23 FE not S23"
```

**Root Cause**: Missing distinctive token penalty
**Fix**: Add to `DISTINCTIVE_TOKENS`, strengthen penalty

### 2. Already Exists
**Pattern**: Product already has a manual link
```
QC Note: "already exists"
QC Note: "duplicate - manual link present"
```

**Root Cause**: Not checking existing links before matching
**Fix**: Load existing URLs as exclusions

### 3. Wrong RAM
**Pattern**: RAM specification mismatch
```
QC Note: "wrong RAM - matched 8GB instead of 12GB"
QC Note: "RAM mismatch"
```

**Root Cause**: RAM extraction or comparison failure
**Fix**: Improve RAM pattern matching, add RAM gate

### 4. Wrong Storage
**Pattern**: Storage specification mismatch
```
QC Note: "wrong storage - 128GB not 256GB"
QC Note: "storage مغایر"
```

**Root Cause**: Storage extraction failure
**Fix**: Add Persian storage patterns, strengthen storage gate

### 5. Wrong Config
**Pattern**: Configuration variant mismatch
```
QC Note: "wrong config - Global not UAE"
QC Note: "Vietnam version"
```

**Root Cause**: Region/variant tokens not considered
**Fix**: Add region tokens to distinctive set

### 6. Wrong Category
**Pattern**: Cross-category match
```
QC Note: "matched tablet instead of phone"
QC Note: "earbuds matched to watch"
```

**Root Cause**: Category gate not working
**Fix**: Improve category detection, verify gate logic

### 7. Second-hand Product
**Pattern**: Matched used/refurbished item
```
QC Note: "کارکرده است"
QC Note: "matched refurbished"
```

**Root Cause**: Second-hand detection failed
**Fix**: Add indicators to `SECONDHAND_INDICATORS`

### 8. Network Type Mismatch
**Pattern**: WiFi vs Cellular mismatch
```
QC Note: "WiFi matched instead of Cellular"
QC Note: "LTE version مغایر"
```

**Root Cause**: Network gate not implemented
**Fix**: Add network type extraction and gate

### 9. Color Mismatch
**Pattern**: Wrong color variant
```
QC Note: "matched black instead of green"
```

**Root Cause**: Color not considered in matching
**Fix**: Add color extraction if critical

## Analysis Script

```python
import pandas as pd
from collections import Counter

def analyze_qc_notes(csv_path):
    """Analyze QC notes to categorize issues."""
    df = pd.read_csv(csv_path)

    # Get rows with QC notes
    issues = df[df['QC Notes'].notna()].copy()

    # Categorize by pattern
    categories = {
        'wrong_model': [],
        'already_exists': [],
        'wrong_ram': [],
        'wrong_storage': [],
        'wrong_config': [],
        'wrong_category': [],
        'secondhand': [],
        'network_type': [],
        'other': []
    }

    for idx, row in issues.iterrows():
        note = str(row['QC Notes']).lower()

        if 'wrong model' in note or 'model' in note:
            categories['wrong_model'].append(row)
        elif 'already exist' in note or 'duplicate' in note:
            categories['already_exists'].append(row)
        elif 'ram' in note:
            categories['wrong_ram'].append(row)
        elif 'storage' in note or 'گیگ' in note:
            categories['wrong_storage'].append(row)
        elif 'config' in note or 'version' in note:
            categories['wrong_config'].append(row)
        elif 'tablet' in note or 'category' in note:
            categories['wrong_category'].append(row)
        elif 'کارکرده' in note or 'secondhand' in note:
            categories['secondhand'].append(row)
        elif 'wifi' in note or 'cellular' in note or 'lte' in note:
            categories['network_type'].append(row)
        else:
            categories['other'].append(row)

    # Summary
    print("QC Issue Summary")
    print("=" * 40)
    total = len(issues)
    for cat, items in categories.items():
        count = len(items)
        pct = (count / total * 100) if total > 0 else 0
        print(f"{cat:20s}: {count:4d} ({pct:5.1f}%)")
    print("=" * 40)
    print(f"{'Total':20s}: {total:4d}")

    return categories

# Usage
categories = analyze_qc_notes('QCed_link_matcher_result.csv')
```

## Issue-Specific Analysis

### Analyze Wrong Model Issues
```python
def analyze_wrong_model(df, supplier):
    """Find patterns in wrong model matches."""
    link_col = f'{supplier} Link'  # Adjust column name

    model_issues = df[df['QC Notes'].str.contains('wrong model', case=False, na=False)]

    for idx, row in model_issues.iterrows():
        product = row['product_name']
        matched = row[link_col]
        note = row['QC Notes']

        print(f"Product: {product}")
        print(f"Matched: {matched}")
        print(f"Note: {note}")
        print("-" * 60)
```

### Supplier-Wise Analysis
```python
def analyze_by_supplier(df):
    """Count issues per supplier."""
    suppliers = ['mobile140', 'farnaa', 'technolife', 'lipak',
                 'gooshishop', 'zitro', 'kalatik', 'avaneed']

    for supplier in suppliers:
        color_col = f'{supplier} Color'  # Adjust naming
        if color_col not in df.columns:
            continue

        # Count bot matches
        bot_matches = df[df[color_col].str.contains('byBot', na=False)]
        total_bot = len(bot_matches)

        # Count QC issues for this supplier
        issues = bot_matches[bot_matches['QC Notes'].notna()]
        issue_count = len(issues)

        accuracy = ((total_bot - issue_count) / total_bot * 100) if total_bot > 0 else 0
        print(f"{supplier:15s}: {total_bot:4d} matches, {issue_count:3d} issues, {accuracy:.1f}% accuracy")
```

## Fix Validation

### Create Test Cases from QC
```python
def create_test_cases(categories):
    """Generate test cases from QC issues."""
    test_cases = []

    for issue in categories['wrong_model'][:10]:
        test_cases.append({
            'product_name': issue['product_name'],
            'bad_match': issue['matched_url'],
            'expected': 'REJECT',
            'reason': issue['QC Notes']
        })

    return test_cases
```

### Run Validation
```python
def validate_fixes(test_cases, matcher):
    """Validate that fixes work on test cases."""
    passed = 0
    failed = 0

    for case in test_cases:
        result = matcher.would_match(case['product_name'], case['bad_match'])

        if case['expected'] == 'REJECT' and result < 36:
            passed += 1
            print(f"PASS: {case['product_name']}")
        else:
            failed += 1
            print(f"FAIL: {case['product_name']} - score {result}")

    print(f"\nPassed: {passed}/{len(test_cases)}")
```

## QC Metrics Dashboard

```python
def generate_qc_report(qc_csv_path, output_path='qc_report.md'):
    """Generate markdown QC report."""
    df = pd.read_csv(qc_csv_path)
    categories = analyze_qc_notes(df)

    report = f"""# Link Matcher QC Report

## Summary

- **Total Products**: {len(df)}
- **Total Issues**: {sum(len(v) for v in categories.values())}
- **Issue Rate**: {sum(len(v) for v in categories.values()) / len(df) * 100:.1f}%

## Issue Breakdown

| Category | Count | Percentage |
|----------|-------|------------|
"""

    total = sum(len(v) for v in categories.values())
    for cat, items in sorted(categories.items(), key=lambda x: -len(x[1])):
        pct = len(items) / total * 100 if total > 0 else 0
        report += f"| {cat} | {len(items)} | {pct:.1f}% |\n"

    with open(output_path, 'w') as f:
        f.write(report)

    print(f"Report saved to {output_path}")
```

## Continuous Improvement Cycle

1. **Run Link Matcher** → Generate matches
2. **Manual QC** → Add QC notes to issues
3. **Analyze QC** → Categorize and prioritize
4. **Implement Fixes** → Update tokenizer/scorer
5. **Run Tests** → Validate fixes work
6. **Re-run Matcher** → Check improvement
7. **Repeat** → Continuous improvement

## Best Practices

1. **Document Issues**: Always add specific QC notes, not just "wrong"
2. **Sample Reviews**: Review samples across all suppliers
3. **Track Metrics**: Monitor issue rate over time
4. **Root Cause**: Fix root cause, not symptoms
5. **Regression Tests**: Add failing cases as permanent tests
6. **Batch Fixes**: Group similar issues for efficient fixing
