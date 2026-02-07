"""
Phase 0 Test Script - Cross-Supplier Correlation Validation

Tests the cross-supplier correlation system using Technolife as target.
Compares results with and without cross-supplier data to measure improvement.
"""

import csv
import os
import sys
from typing import Dict, List, Set, Tuple
from dataclasses import dataclass
from urllib.parse import unquote
import re

# Add link_matcher to path
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from link_matcher.core.cross_supplier import CrossSupplierIndex, build_cross_supplier_index
from link_matcher.core.correlation_scorer import CorrelationScorer, ScoringConfig
from link_matcher.core.hybrid_matcher import HybridMatcher, DirectMatchResult


# Paths
DATA_DIR = r"D:\Games\V Ware\codex\VWare\Data"
CSV_PATH = os.path.join(DATA_DIR, "Result_Template_MERGED.csv")
INDEX_PATH = os.path.join(DATA_DIR, "technolife_index.json")

# Technolife config
SUPPLIER_KEY = 'technolife'
LINK_COL = '37-Technolife Link'
COLOR_COL = '38-Technolife Color'


@dataclass
class TestResult:
    """Result of testing one row"""
    snappshop_id: str
    expected_url: str
    direct_url: str
    direct_score: float
    cross_url: str
    cross_score: float
    hybrid_url: str
    hybrid_score: float
    hybrid_confidence: str
    hybrid_method: str
    direct_correct: bool
    cross_correct: bool
    hybrid_correct: bool


def load_sitemap(index_path: str) -> List[str]:
    """Load URLs from supplier index JSON file"""
    import json
    urls = []
    with open(index_path, 'r', encoding='utf-8') as f:
        data = json.load(f)
        for product in data.get('Products', []):
            url = product.get('Url', '')
            if url:
                urls.append(url)
    print(f"Loaded {len(urls)} URLs from index")
    return urls


def load_csv_rows(csv_path: str) -> List[Dict]:
    """Load CSV rows"""
    with open(csv_path, 'r', encoding='utf-8-sig') as f:
        reader = csv.DictReader(f)
        rows = list(reader)
    print(f"Loaded {len(rows)} rows from CSV")
    return rows


def extract_tokens_from_url(url: str) -> Set[str]:
    """Extract tokens from URL for direct matching"""
    url = unquote(url).lower()

    # Remove prefix
    if 'technolife.com/product-' in url:
        slug = url.split('technolife.com/product-')[1]
    elif 'technolife.ir/product-' in url:
        slug = url.split('technolife.ir/product-')[1]
    else:
        slug = url

    # Extract tokens
    tokens = set(re.findall(r'[a-z][a-z0-9.+]*', slug))

    # Remove noise
    noise = {'gb', 'tb', 'ram', 'dual', 'sim', 'mobile', 'phone', 'product',
             'com', 'ir', 'www', 'https', 'http', 'html', 'edition', 'version'}
    tokens -= noise

    return tokens


def simple_direct_matcher(row: Dict, sitemap_urls: List[str]) -> DirectMatchResult:
    """Simple direct matcher using product name tokens"""
    result = DirectMatchResult()

    # Get product info from row
    name = row.get('1-Name En', '').lower()
    name_fa = row.get('2-Name', '').lower()
    brand = row.get('4-Brand', '').lower()
    category = row.get('3-Category', '').lower()

    # Extract tokens from product name
    name_tokens = set(re.findall(r'[a-z][a-z0-9.+]+', name))
    name_tokens.update(re.findall(r'[a-z][a-z0-9.+]+', name_fa))
    if brand:
        name_tokens.add(brand)

    # Remove noise
    noise = {'gb', 'tb', 'ram', 'dual', 'sim', 'mobile', 'phone', 'with', 'and',
             'edition', 'version', 'original', 'global', 'stock', 'active'}
    name_tokens -= noise

    if not name_tokens:
        return result

    best_url = None
    best_score = 0

    for url in sitemap_urls:
        url_tokens = extract_tokens_from_url(url)

        if not url_tokens:
            continue

        # Calculate overlap
        common = name_tokens & url_tokens
        if not common:
            continue

        # Score based on overlap ratio
        score = (len(common) / max(len(name_tokens), len(url_tokens))) * 100

        # Bonus for brand match
        if brand and brand in url.lower():
            score += 10

        # Bonus for model number match
        model_nums = re.findall(r'\b(\d{2,3})\b', name)
        for num in model_nums:
            if num in url:
                score += 5

        if score > best_score:
            best_score = score
            best_url = url

    if best_url and best_score >= 30:
        result.match = best_url
        result.score = best_score
        result.reasons = [f"tokens_matched:{int(best_score)}"]

    return result


def normalize_url(url: str) -> str:
    """Normalize URL for comparison"""
    url = unquote(url).lower().strip()
    url = url.rstrip('/')

    # Remove query string
    if '?' in url:
        url = url.split('?')[0]

    # Remove common variations
    url = url.replace('https://www.', 'https://')
    url = url.replace('http://www.', 'http://')

    # Normalize Technolife domains (.ir and .com are same shop)
    url = url.replace('technolife.ir/', 'technolife.com/')

    return url


def urls_match(url1: str, url2: str) -> bool:
    """Check if two URLs match (fuzzy)"""
    if not url1 or not url2:
        return False

    n1 = normalize_url(url1)
    n2 = normalize_url(url2)

    if n1 == n2:
        return True

    # Extract product ID (e.g., /product-34773/ -> 34773)
    def get_product_id(url):
        match = re.search(r'/product-(\d+)/', url)
        if match:
            return match.group(1)
        return None

    pid1 = get_product_id(n1)
    pid2 = get_product_id(n2)

    # If both have product IDs, they must match
    if pid1 and pid2:
        return pid1 == pid2

    # Extract slugs and compare
    def get_slug(url):
        if '/product-' in url:
            return url.split('/product-')[-1].split('?')[0]
        return url.split('/')[-1]

    s1 = get_slug(n1)
    s2 = get_slug(n2)

    if s1 == s2:
        return True

    # Token overlap
    t1 = set(re.findall(r'[a-z0-9]+', s1.lower()))
    t2 = set(re.findall(r'[a-z0-9]+', s2.lower()))

    if t1 and t2:
        overlap = len(t1 & t2) / max(len(t1), len(t2))
        return overlap >= 0.85

    return False


def run_test():
    """Run Phase 0 test"""
    print("=" * 70)
    print("Phase 0 Test: Cross-Supplier Correlation Validation")
    print("=" * 70)
    print()

    # Load data
    print("Loading data...")
    rows = load_csv_rows(CSV_PATH)
    sitemap_urls = load_sitemap(INDEX_PATH)

    # Build cross-supplier index (excluding Technolife)
    print("\nBuilding cross-supplier index (excluding Technolife)...")
    cross_index = build_cross_supplier_index(CSV_PATH, exclude_supplier=SUPPLIER_KEY)
    stats = cross_index.get_stats()
    print(f"  Indexed products: {stats['indexed_products']}")
    print(f"  Total tokens: {stats['total_tokens']}")
    print(f"  Avg tokens/product: {stats['avg_tokens_per_product']:.1f}")
    print(f"  Suppliers seen: {', '.join(stats['suppliers_seen'][:5])}...")

    # Create hybrid matcher
    print("\nCreating hybrid matcher...")
    hybrid_matcher = HybridMatcher(
        cross_index=cross_index,
        supplier_key=SUPPLIER_KEY,
        scoring_config=ScoringConfig()
    )

    # Find test rows (rows with existing Technolife links that we can validate against)
    print("\nFinding test rows with existing Technolife links...")
    test_rows = []
    for row in rows:
        link = row.get(LINK_COL, '').strip()
        color = row.get(COLOR_COL, '').strip()
        snappshop_id = row.get('6-Snappshop ID', '').strip()

        # Only use rows with existing links (not byBot) as ground truth
        if link and snappshop_id and 'byBot' not in color:
            test_rows.append(row)

    print(f"  Found {len(test_rows)} rows with existing Technolife links")

    # Limit for testing
    max_test = min(500, len(test_rows))
    test_rows = test_rows[:max_test]
    print(f"  Testing with {len(test_rows)} rows")

    # Run tests
    print("\nRunning comparison tests...")
    results = []

    for i, row in enumerate(test_rows):
        if (i + 1) % 100 == 0:
            print(f"  Processed {i + 1}/{len(test_rows)}...")

        snappshop_id = row.get('6-Snappshop ID', '').strip()
        expected_url = row.get(LINK_COL, '').strip()

        # Direct matching only
        direct_result = simple_direct_matcher(row, sitemap_urls)

        # Cross-supplier only
        cross_result = hybrid_matcher.find_match_cross_only(snappshop_id, sitemap_urls)

        # Hybrid matching
        def direct_func(r):
            return simple_direct_matcher(r, sitemap_urls)

        hybrid_result = hybrid_matcher.find_match(row, sitemap_urls, direct_func)

        # Check correctness
        test_result = TestResult(
            snappshop_id=snappshop_id,
            expected_url=expected_url,
            direct_url=direct_result.match or '',
            direct_score=direct_result.score,
            cross_url=cross_result.match or '',
            cross_score=cross_result.score,
            hybrid_url=hybrid_result.match or '',
            hybrid_score=hybrid_result.score,
            hybrid_confidence=hybrid_result.confidence,
            hybrid_method=hybrid_result.method,
            direct_correct=urls_match(direct_result.match, expected_url) if direct_result.match else False,
            cross_correct=urls_match(cross_result.match, expected_url) if cross_result.match else False,
            hybrid_correct=urls_match(hybrid_result.match, expected_url) if hybrid_result.match else False,
        )
        results.append(test_result)

    # Analyze results
    print("\n" + "=" * 70)
    print("RESULTS ANALYSIS")
    print("=" * 70)

    total = len(results)

    # Direct matching stats
    direct_found = sum(1 for r in results if r.direct_url)
    direct_correct = sum(1 for r in results if r.direct_correct)
    direct_precision = (direct_correct / direct_found * 100) if direct_found else 0
    direct_recall = (direct_correct / total * 100)

    print(f"\n1. DIRECT MATCHING (baseline):")
    print(f"   Found: {direct_found}/{total} ({direct_found/total*100:.1f}%)")
    print(f"   Correct: {direct_correct}/{direct_found} (Precision: {direct_precision:.1f}%)")
    print(f"   Recall: {direct_recall:.1f}%")

    # Cross-supplier stats
    cross_found = sum(1 for r in results if r.cross_url)
    cross_correct = sum(1 for r in results if r.cross_correct)
    cross_precision = (cross_correct / cross_found * 100) if cross_found else 0
    cross_recall = (cross_correct / total * 100)

    print(f"\n2. CROSS-SUPPLIER ONLY:")
    print(f"   Found: {cross_found}/{total} ({cross_found/total*100:.1f}%)")
    print(f"   Correct: {cross_correct}/{cross_found} (Precision: {cross_precision:.1f}%)")
    print(f"   Recall: {cross_recall:.1f}%")

    # Hybrid stats
    hybrid_found = sum(1 for r in results if r.hybrid_url)
    hybrid_correct = sum(1 for r in results if r.hybrid_correct)
    hybrid_precision = (hybrid_correct / hybrid_found * 100) if hybrid_found else 0
    hybrid_recall = (hybrid_correct / total * 100)

    print(f"\n3. HYBRID MATCHING:")
    print(f"   Found: {hybrid_found}/{total} ({hybrid_found/total*100:.1f}%)")
    print(f"   Correct: {hybrid_correct}/{hybrid_found} (Precision: {hybrid_precision:.1f}%)")
    print(f"   Recall: {hybrid_recall:.1f}%")

    # Confidence breakdown
    print(f"\n   Confidence breakdown:")
    for conf in ['VERY_HIGH', 'HIGH', 'MEDIUM', 'LOW', 'NONE']:
        conf_results = [r for r in results if r.hybrid_confidence == conf]
        if conf_results:
            correct = sum(1 for r in conf_results if r.hybrid_correct)
            print(f"     {conf}: {len(conf_results)} ({correct} correct, {correct/len(conf_results)*100:.0f}%)")

    # Method breakdown
    print(f"\n   Method breakdown:")
    methods = {}
    for r in results:
        if r.hybrid_url:
            methods[r.hybrid_method] = methods.get(r.hybrid_method, {'total': 0, 'correct': 0})
            methods[r.hybrid_method]['total'] += 1
            if r.hybrid_correct:
                methods[r.hybrid_method]['correct'] += 1

    for method, stats in sorted(methods.items(), key=lambda x: -x[1]['total']):
        total_m = stats['total']
        correct_m = stats['correct']
        print(f"     {method}: {total_m} ({correct_m} correct, {correct_m/total_m*100:.0f}%)")

    # Gap filling analysis
    print(f"\n4. GAP FILLING ANALYSIS:")
    # Cases where direct failed but cross/hybrid succeeded
    direct_failed = [r for r in results if not r.direct_correct]
    gaps_filled_by_cross = sum(1 for r in direct_failed if r.cross_correct)
    gaps_filled_by_hybrid = sum(1 for r in direct_failed if r.hybrid_correct)

    print(f"   Direct matching failures: {len(direct_failed)}")
    print(f"   Gaps filled by cross-supplier: {gaps_filled_by_cross}")
    print(f"   Gaps filled by hybrid: {gaps_filled_by_hybrid}")

    # Improvement summary
    print(f"\n5. IMPROVEMENT SUMMARY:")
    recall_improvement = hybrid_recall - direct_recall
    precision_improvement = hybrid_precision - direct_precision

    print(f"   Recall improvement: {direct_recall:.1f}% -> {hybrid_recall:.1f}% (+{recall_improvement:.1f}%)")
    print(f"   Precision improvement: {direct_precision:.1f}% -> {hybrid_precision:.1f}% ({precision_improvement:+.1f}%)")
    print(f"   Additional correct matches: +{hybrid_correct - direct_correct}")

    # Save detailed results
    output_path = os.path.join(os.path.dirname(__file__), "phase0_test_results.csv")
    print(f"\nSaving detailed results to: {output_path}")

    with open(output_path, 'w', encoding='utf-8', newline='') as f:
        writer = csv.writer(f)
        writer.writerow([
            'SnappShop ID', 'Expected URL',
            'Direct URL', 'Direct Score', 'Direct Correct',
            'Cross URL', 'Cross Score', 'Cross Correct',
            'Hybrid URL', 'Hybrid Score', 'Hybrid Confidence', 'Hybrid Method', 'Hybrid Correct'
        ])

        for r in results:
            writer.writerow([
                r.snappshop_id, r.expected_url,
                r.direct_url, f"{r.direct_score:.1f}", 'Y' if r.direct_correct else 'N',
                r.cross_url, f"{r.cross_score:.1f}", 'Y' if r.cross_correct else 'N',
                r.hybrid_url, f"{r.hybrid_score:.1f}", r.hybrid_confidence, r.hybrid_method,
                'Y' if r.hybrid_correct else 'N'
            ])

    print("\n" + "=" * 70)
    print("Phase 0 Test Complete!")
    print("=" * 70)

    return results


if __name__ == '__main__':
    run_test()
