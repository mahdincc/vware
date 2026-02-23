"""
Validate QC fixes against actual QC data.

For each QC issue in the data, check if the new scoring would:
1. Reject the bad match (correct behavior)
2. Still accept the bad match (fix didn't work)
"""

import sys
import pandas as pd
from pathlib import Path
from collections import Counter, defaultdict

# Add parent to path for imports
sys.path.insert(0, str(Path(__file__).parent))

from link_matcher.core.tokenizer import Tokenizer
from link_matcher.core.scorer import ProductScorer, ScoringConfig


def load_qc_data(csv_path: str) -> pd.DataFrame:
    """Load the QCed CSV data."""
    return pd.read_csv(csv_path)


def get_qc_issues(df: pd.DataFrame) -> list:
    """Extract all QC issues from the data."""
    qc_cols = [col for col in df.columns if col.endswith(' QC')]
    issues = []

    for idx, row in df.iterrows():
        for qc_col in qc_cols:
            qc_value = row[qc_col]
            if pd.isna(qc_value) or qc_value == '' or qc_value == 'ok' or qc_value == 'Correct':
                continue

            # Get corresponding link column
            link_col = qc_col.replace(' QC', ' Link')
            link = row.get(link_col, '')

            if pd.isna(link) or not link:
                continue

            # Get product info
            product_name = row.get('Product Name', '') or row.get('2-Normallized Name', '') or ''
            brand = row.get('Brand', '') or row.get('4-Brand', '') or ''
            category = row.get('Category', '') or row.get('3-Category', '') or ''

            issues.append({
                'row_idx': idx,
                'product_name': product_name,
                'brand': brand,
                'category': category,
                'competitor': qc_col.replace(' QC', ''),
                'matched_link': link,
                'qc_note': str(qc_value).lower(),
                'snappshop_id': row.get('Snappshop ID', ''),
            })

    return issues


def categorize_qc_note(note: str) -> str:
    """Categorize a QC note into an issue type."""
    note = note.lower()

    if 'already exists' in note:
        return 'already_exists'
    elif 'wrong model' in note or note.startswith('https://'):
        return 'wrong_model'
    elif 'wrong ram' in note:
        return 'wrong_ram'
    elif 'wrong config' in note or 'wrong hard' in note:
        return 'wrong_config'
    elif 'wrong category' in note:
        return 'wrong_category'
    elif 'wrong network' in note or 'wifi' in note or '4g' in note or '5g' in note:
        return 'wrong_network'
    elif 'not available' in note:
        return 'not_available'
    elif 'second hand' in note or 'used' in note or 'stock' in note:
        return 'secondhand'
    elif 'wrong' in note:
        return 'wrong_other'
    else:
        return 'other'


def test_scoring(tokenizer: Tokenizer, scorer: ProductScorer, issue: dict) -> dict:
    """Test if the new scoring would reject the bad match."""
    product_name = issue['product_name']
    matched_link = issue['matched_link']
    brand = issue['brand']
    category = issue['category']

    # Tokenize row (product)
    row_tokens = tokenizer.tokenize_text(product_name)
    row_tokens.brand = row_tokens.brand or brand
    row_tokens.category = category.lower() if category else None

    # Tokenize candidate (matched link)
    candidate_tokens = tokenizer.tokenize_url(matched_link)

    # Score
    score_result = scorer.score(row_tokens, candidate_tokens)

    return {
        'would_reject': not score_result.passed_gates or score_result.score < 35,
        'score': score_result.score,
        'passed_gates': score_result.passed_gates,
        'gate_failures': score_result.gate_failures,
        'reasons': score_result.reasons,
        'row_distinctive': row_tokens.distinctive_tokens,
        'cand_distinctive': candidate_tokens.distinctive_tokens,
        'row_model_num': row_tokens.model_number,
        'cand_model_num': candidate_tokens.model_number,
    }


def main():
    """Run validation against QC data."""
    csv_path = r"D:\Games\V Ware\codex\VWare\Data\Link Matcher\QCed_link_matcher_result_2026_23_02.csv"

    print("=" * 70)
    print("Link Matcher QC Fixes Validation")
    print("=" * 70)

    # Load data
    print("\nLoading QC data...")
    df = load_qc_data(csv_path)
    print(f"Total rows: {len(df)}")

    # Extract issues
    print("\nExtracting QC issues...")
    issues = get_qc_issues(df)
    print(f"Total issues found: {len(issues)}")

    # Categorize issues
    issue_categories = Counter(categorize_qc_note(i['qc_note']) for i in issues)
    print("\nIssue breakdown:")
    for cat, count in issue_categories.most_common():
        print(f"  {cat:20} {count:4}")

    # Initialize tokenizer and scorer
    tokenizer = Tokenizer()
    scorer = ProductScorer(ScoringConfig())

    # Test each issue
    print("\n" + "=" * 70)
    print("Testing fixes against QC issues...")
    print("=" * 70)

    results_by_category = defaultdict(lambda: {'fixed': 0, 'not_fixed': 0, 'examples': []})

    for i, issue in enumerate(issues):
        if i % 100 == 0:
            print(f"  Processing {i}/{len(issues)}...")

        category = categorize_qc_note(issue['qc_note'])
        result = test_scoring(tokenizer, scorer, issue)

        if result['would_reject']:
            results_by_category[category]['fixed'] += 1
        else:
            results_by_category[category]['not_fixed'] += 1
            # Store examples of not-fixed issues
            if len(results_by_category[category]['examples']) < 3:
                results_by_category[category]['examples'].append({
                    'product': issue['product_name'][:50],
                    'link': issue['matched_link'][:60],
                    'qc_note': issue['qc_note'][:40],
                    'score': result['score'],
                    'gates': result['gate_failures'],
                    'row_distinctive': result['row_distinctive'],
                    'cand_distinctive': result['cand_distinctive'],
                })

    # Print results
    print("\n" + "=" * 70)
    print("Results by Issue Category")
    print("=" * 70)

    total_fixed = 0
    total_not_fixed = 0

    for category in sorted(results_by_category.keys(), key=lambda x: -results_by_category[x]['fixed']):
        data = results_by_category[category]
        fixed = data['fixed']
        not_fixed = data['not_fixed']
        total = fixed + not_fixed
        pct = (fixed / total * 100) if total > 0 else 0

        total_fixed += fixed
        total_not_fixed += not_fixed

        print(f"\n{category.upper()}")
        print(f"  Fixed: {fixed}/{total} ({pct:.1f}%)")

        if data['examples']:
            print(f"  Examples of unfixed issues:")
            for ex in data['examples'][:2]:
                print(f"    Product: {ex['product']}...")
                print(f"    Link: {ex['link']}...")
                print(f"    QC Note: {ex['qc_note']}")
                print(f"    Score: {ex['score']:.1f}, Gates: {ex['gates']}")
                print(f"    Row distinctive: {ex['row_distinctive']}")
                print(f"    Cand distinctive: {ex['cand_distinctive']}")
                print()

    # Summary
    print("\n" + "=" * 70)
    print("OVERALL SUMMARY")
    print("=" * 70)
    total = total_fixed + total_not_fixed
    pct = (total_fixed / total * 100) if total > 0 else 0
    print(f"\nTotal Issues: {total}")
    print(f"Would be Fixed: {total_fixed} ({pct:.1f}%)")
    print(f"Still Need Work: {total_not_fixed} ({100-pct:.1f}%)")

    # Breakdown by competitor
    print("\n" + "=" * 70)
    print("Results by Competitor")
    print("=" * 70)

    competitor_results = defaultdict(lambda: {'fixed': 0, 'not_fixed': 0})
    for issue in issues:
        category = categorize_qc_note(issue['qc_note'])
        result = test_scoring(tokenizer, scorer, issue)
        comp = issue['competitor']

        if result['would_reject']:
            competitor_results[comp]['fixed'] += 1
        else:
            competitor_results[comp]['not_fixed'] += 1

    for comp in sorted(competitor_results.keys()):
        data = competitor_results[comp]
        fixed = data['fixed']
        not_fixed = data['not_fixed']
        total = fixed + not_fixed
        pct = (fixed / total * 100) if total > 0 else 0
        print(f"  {comp:15} | Fixed: {fixed:4}/{total:4} ({pct:5.1f}%)")


if __name__ == "__main__":
    main()
