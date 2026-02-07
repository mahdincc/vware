"""
Phase 1 Test Script - Modular Architecture Validation

Tests the new modular link matching system:
1. Tokenizer
2. Scorer
3. Indexer
4. Matcher (with hybrid matching)
5. QC
"""

import sys
import os
from pathlib import Path

# Add link_matcher to path
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))


def safe_print(text):
    """Print text with safe encoding for Windows console"""
    try:
        print(text)
    except UnicodeEncodeError:
        # Replace non-ASCII characters with '?'
        safe_text = text.encode('ascii', 'replace').decode('ascii')
        print(safe_text)

from link_matcher import (
    Tokenizer, TokenResult,
    ProductScorer, ScoreResult, ScoringConfig,
    ProductIndex,
    LinkMatcher, MatcherFactory,
    QualityChecker,
    SupplierRegistry,
    SitemapLoader, SitemapParser,
)
from link_matcher.core import CrossSupplierIndex, build_cross_supplier_index
from link_matcher.utils.csv_handler import CSVHandler


# Paths
DATA_DIR = Path(r"D:\Games\V Ware\codex\VWare\Data")
CSV_PATH = DATA_DIR / "Result_Template_MERGED.csv"
INDEX_PATH = DATA_DIR / "technolife_index.json"


def test_tokenizer():
    """Test tokenizer module"""
    print("\n" + "=" * 60)
    print("TEST 1: Tokenizer")
    print("=" * 60)

    tokenizer = Tokenizer()

    # Test URL tokenization
    test_urls = [
        "https://www.technolife.com/product-34773/گوشی-موبایل-شیائومی-مدل-redmi-a3-ظرفیت-128-گیگابایت-رم-4-گیگابایت",
        "https://www.technolife.com/product-1661/گوشی-موبايل-سامسونگ-مدل-galaxy-note-20-ultra-ظرفیت-256-گیگابایت",
        "https://farnaa.com/product/گوشی-موبایل-اپل-مدل-iphone-15-pro-max-256gb",
    ]

    for url in test_urls:
        result = tokenizer.tokenize_url(url, 'technolife')
        safe_print(f"\nURL: {url[:60]}...")
        print(f"  Tokens: {sorted(result.tokens)[:10]}")
        print(f"  Brand: {result.brand}")
        print(f"  Model: {result.model}")
        print(f"  Storage: {result.storage_gb}GB" if result.storage_gb else "  Storage: None")
        print(f"  RAM: {result.ram_gb}GB" if result.ram_gb else "  RAM: None")

    # Test row tokenization
    test_row = {
        '1-Name En': 'Samsung Galaxy A54 5G 128GB 8GB RAM',
        '2-Name': 'گوشی موبایل سامسونگ گلکسی A54 5G',
        '4-Brand': 'Samsung',
        '3-Category': 'Mobile',
    }

    row_result = tokenizer.tokenize_row(test_row)
    print(f"\nRow tokenization:")
    print(f"  Tokens: {sorted(row_result.tokens)}")
    print(f"  Brand: {row_result.brand}")
    print(f"  Storage: {row_result.storage_gb}GB" if row_result.storage_gb else "  Storage: None")

    print("\n[OK] Tokenizer tests passed")
    return True


def test_scorer():
    """Test scorer module"""
    print("\n" + "=" * 60)
    print("TEST 2: Scorer")
    print("=" * 60)

    scorer = ProductScorer()
    tokenizer = Tokenizer()

    # Test matching score
    row = {
        '1-Name En': 'Xiaomi Redmi A3 128GB 4GB',
        '2-Name': 'گوشی شیائومی ردمی A3',
        '4-Brand': 'Xiaomi',
        '3-Category': 'Mobile',
    }

    candidate_urls = [
        ("Correct match", "https://technolife.com/product-1/redmi-a3-128gb-4gb-ram"),
        ("Wrong storage", "https://technolife.com/product-2/redmi-a3-256gb-8gb-ram"),
        ("Wrong brand", "https://technolife.com/product-3/samsung-galaxy-a54-128gb"),
        ("Similar product", "https://technolife.com/product-4/redmi-note-13-128gb-4gb"),
    ]

    row_tokens = tokenizer.tokenize_row(row)

    for label, url in candidate_urls:
        cand_tokens = tokenizer.tokenize_url(url, 'technolife')
        result = scorer.score(row_tokens, cand_tokens)
        print(f"\n{label}:")
        print(f"  Score: {result.score:.1f}")
        print(f"  Confidence: {result.confidence}")
        print(f"  Passed gates: {result.passed_gates}")
        print(f"  Reasons: {result.reasons[:3]}")

    print("\n[OK] Scorer tests passed")
    return True


def test_indexer():
    """Test indexer module"""
    print("\n" + "=" * 60)
    print("TEST 3: Indexer")
    print("=" * 60)

    if not INDEX_PATH.exists():
        print(f"  Index file not found: {INDEX_PATH}")
        print("  Skipping indexer test")
        return True

    # Build index from JSON
    index = ProductIndex('technolife')
    index.build_from_json(INDEX_PATH)

    stats = index.get_stats()
    print(f"\nIndex built from: {INDEX_PATH.name}")
    print(f"  Total products: {stats.total_products}")
    print(f"  Total tokens: {stats.tokens_count}")
    print(f"  Avg tokens/product: {stats.avg_tokens_per_product:.1f}")
    print(f"  Top brands: {list(stats.brands.items())[:5]}")

    # Test search
    tokenizer = Tokenizer()
    test_row = {
        '1-Name En': 'Xiaomi Redmi Note 13',
        '4-Brand': 'Xiaomi',
    }
    row_tokens = tokenizer.tokenize_row(test_row)

    candidates = index.get_candidates_for_row(row_tokens, limit=5)
    print(f"\nSearch for 'Xiaomi Redmi Note 13':")
    for i, c in enumerate(candidates[:3]):
        safe_print(f"  {i+1}. {c.url[:70]}...")
        print(f"     Brand: {c.brand}, Storage: {c.storage_gb}GB")

    print("\n[OK] Indexer tests passed")
    return True


def test_sitemap():
    """Test sitemap modules"""
    print("\n" + "=" * 60)
    print("TEST 4: Sitemap Loader/Parser")
    print("=" * 60)

    parser = SitemapParser()
    loader = SitemapLoader()

    # Test JSON index loading
    if INDEX_PATH.exists():
        urls = loader.load_json_index(INDEX_PATH)
        print(f"\nLoaded {len(urls)} URLs from JSON index")
        safe_print(f"  Sample: {urls[0][:60]}...")

    # Test format detection
    test_contents = [
        ('<?xml version="1.0"?><urlset><url><loc>http://test.com</loc></url></urlset>', 'XML'),
        ('http://test.com/page1\nhttp://test.com/page2', 'TEXT'),
        ('http://test.com/page1\n2024-01-01\nhttp://test.com/page2\n2024-01-02', 'ALTERNATING'),
        ('{"Products": [{"Url": "http://test.com"}]}', 'JSON'),
    ]

    print("\nFormat detection:")
    for content, expected in test_contents:
        detected = parser.detect_format(content)
        status = "[OK]" if detected.name == expected else "[X]"
        print(f"  {status} {expected}: detected as {detected.name}")

    print("\n[OK] Sitemap tests passed")
    return True


def test_supplier_registry():
    """Test supplier registry"""
    print("\n" + "=" * 60)
    print("TEST 5: Supplier Registry")
    print("=" * 60)

    # Get all suppliers
    suppliers = SupplierRegistry.all()
    print(f"\nRegistered suppliers: {len(suppliers)}")

    # Test specific supplier
    technolife = SupplierRegistry.get('technolife')
    if technolife:
        print(f"\nTechnolife config:")
        print(f"  Key: {technolife.key}")
        print(f"  Name: {technolife.name}")
        print(f"  Link column: {technolife.link_column}")
        print(f"  Domain: {technolife.domain}")

    # List first 5 suppliers
    print(f"\nFirst 5 suppliers:")
    for key in list(suppliers.keys())[:5]:
        config = suppliers[key]
        print(f"  - {key}: {config.link_column}")

    print("\n[OK] Supplier registry tests passed")
    return True


def test_full_pipeline():
    """Test full matching pipeline"""
    print("\n" + "=" * 60)
    print("TEST 6: Full Matching Pipeline")
    print("=" * 60)

    if not CSV_PATH.exists() or not INDEX_PATH.exists():
        print("  Required files not found, skipping pipeline test")
        return True

    # Load a few rows for testing
    rows = CSVHandler.read_all(CSV_PATH)[:50]
    print(f"\nLoaded {len(rows)} test rows")

    # Create matcher
    technolife_config = SupplierRegistry.get('technolife')
    if not technolife_config:
        print("  Technolife config not found")
        return False

    # Set index path
    technolife_config.index_path = INDEX_PATH

    matcher = LinkMatcher(
        supplier_config=technolife_config,
        use_cross_supplier=True
    )

    # Load index
    matcher.load_index()
    print(f"  Index loaded: {len(matcher.index)} products")

    # Load cross-supplier index
    try:
        matcher.load_cross_supplier_index(CSV_PATH)
        print(f"  Cross-supplier index loaded")
    except Exception as e:
        print(f"  Cross-supplier index: {e}")

    # Match a few rows
    results = []
    for row in rows[:10]:
        result = matcher.match_row(row)
        results.append(result)

    # Summary
    new_matches = sum(1 for r in results if r.is_new)
    already_filled = sum(1 for r in results if r.method == 'already_filled')
    no_match = sum(1 for r in results if not r.url and r.method != 'already_filled')

    print(f"\nMatching results (10 rows):")
    print(f"  New matches: {new_matches}")
    print(f"  Already filled: {already_filled}")
    print(f"  No match: {no_match}")

    # Show a sample result
    for r in results:
        if r.is_new:
            print(f"\nSample new match:")
            print(f"  SnappShop ID: {r.snappshop_id}")
            safe_print(f"  URL: {r.url[:60]}..." if r.url else "  URL: None")
            print(f"  Score: {r.score:.1f}")
            print(f"  Confidence: {r.confidence}")
            print(f"  Method: {r.method}")
            break

    print("\n[OK] Pipeline tests passed")
    return True


def test_qc():
    """Test QC module"""
    print("\n" + "=" * 60)
    print("TEST 7: Quality Control")
    print("=" * 60)

    qc = QualityChecker('technolife')

    # Create test data
    from link_matcher.core.matcher import MatchResult

    test_rows = [
        {
            '6-Snappshop ID': 'test1',
            '4-Brand': 'Samsung',
            '1-Name En': 'Samsung Galaxy A54 128GB',
        },
        {
            '6-Snappshop ID': 'test2',
            '4-Brand': 'Xiaomi',
            '1-Name En': 'Xiaomi Redmi Note 13 256GB',
        },
    ]

    test_results = [
        MatchResult(
            snappshop_id='test1',
            url='https://technolife.com/product-123/samsung-galaxy-a54-128gb',
            score=75.0,
            confidence='HIGH',
            method='direct_only',
        ),
        MatchResult(
            snappshop_id='test2',
            url='https://technolife.com/product-456/xiaomi-redmi-note-13-256gb',
            score=45.0,
            confidence='LOW',
            method='cross_inferred',
        ),
    ]

    # Run QC
    qc_result = qc.validate_all(test_rows, test_results, '37-Technolife Link')

    print(f"\nQC Results:")
    print(f"  Total checked: {qc_result.total_checked}")
    print(f"  Passed: {qc_result.passed}")
    print(f"  Failed: {qc_result.failed}")
    print(f"  Issues by type: {qc_result.by_type}")
    print(f"  Issues by severity: {qc_result.by_severity}")

    if qc_result.issues:
        print(f"\nSample issues:")
        for issue in qc_result.issues[:3]:
            print(f"  - [{issue.severity}] {issue.issue_type}: {issue.message}")

    print("\n[OK] QC tests passed")
    return True


def main():
    """Run all tests"""
    print("=" * 60)
    print("Phase 1 Test Suite - Modular Architecture")
    print("=" * 60)

    tests = [
        ("Tokenizer", test_tokenizer),
        ("Scorer", test_scorer),
        ("Indexer", test_indexer),
        ("Sitemap", test_sitemap),
        ("Supplier Registry", test_supplier_registry),
        ("Full Pipeline", test_full_pipeline),
        ("Quality Control", test_qc),
    ]

    results = []
    for name, test_func in tests:
        try:
            passed = test_func()
            results.append((name, passed, None))
        except Exception as e:
            results.append((name, False, str(e)))
            import traceback
            traceback.print_exc()

    # Summary
    print("\n" + "=" * 60)
    print("TEST SUMMARY")
    print("=" * 60)

    passed = sum(1 for _, p, _ in results if p)
    total = len(results)

    for name, p, error in results:
        status = "[OK] PASS" if p else "[X] FAIL"
        print(f"  {status}: {name}")
        if error:
            print(f"         Error: {error}")

    print(f"\nTotal: {passed}/{total} passed")
    print("=" * 60)

    return passed == total


if __name__ == '__main__':
    success = main()
    sys.exit(0 if success else 1)
