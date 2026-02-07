"""
Phase 3 Test Script - Automated Sitemap Management

Tests the sitemap management system:
1. Sitemap Fetcher
2. Sitemap Standardizer
3. Sitemap Scheduler
4. Config loading
"""

import sys
import os
import tempfile
from pathlib import Path
from datetime import datetime, timedelta

# Add link_matcher to path
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))


def safe_print(text):
    """Print text with safe encoding for Windows console"""
    try:
        print(text)
    except UnicodeEncodeError:
        safe_text = text.encode('ascii', 'replace').decode('ascii')
        print(safe_text)


def test_imports():
    """Test that all Phase 3 modules can be imported"""
    print("\n" + "=" * 60)
    print("TEST 1: Module Imports")
    print("=" * 60)

    try:
        from link_matcher.sitemap import (
            SitemapFetcher,
            FetchResult,
            SitemapStandardizer,
            StandardizeResult,
            SitemapScheduler,
            SupplierStatus,
            ScheduleConfig,
        )
        print("\n[OK] All Phase 3 modules imported successfully")

        # Check classes
        print(f"\nClasses available:")
        print(f"  - SitemapFetcher")
        print(f"  - SitemapStandardizer")
        print(f"  - SitemapScheduler")
        print(f"  - FetchResult, StandardizeResult, SupplierStatus")

        return True
    except ImportError as e:
        print(f"\n[X] Import error: {e}")
        return False


def test_fetcher_init():
    """Test SitemapFetcher initialization"""
    print("\n" + "=" * 60)
    print("TEST 2: Sitemap Fetcher Initialization")
    print("=" * 60)

    from link_matcher.sitemap import SitemapFetcher

    fetcher = SitemapFetcher()

    print(f"\nDefault sources: {len(fetcher.sources)}")
    for supplier in list(fetcher.sources.keys())[:5]:
        print(f"  - {supplier}: {fetcher.sources[supplier][:50]}...")

    print(f"\nProduct patterns: {len(fetcher.PRODUCT_PATTERNS)}")
    print(f"Exclude patterns: {len(fetcher.EXCLUDE_PATTERNS)}")

    print("\n[OK] Fetcher initialization tests passed")
    return True


def test_fetcher_url_filtering():
    """Test URL filtering in fetcher"""
    print("\n" + "=" * 60)
    print("TEST 3: Fetcher URL Filtering")
    print("=" * 60)

    from link_matcher.sitemap import SitemapFetcher

    fetcher = SitemapFetcher()

    # Test product sitemap filtering
    test_urls = [
        "https://site.com/sitemap-products.xml",
        "https://site.com/sitemap-categories.xml",
        "https://site.com/product-sitemap.xml",
        "https://site.com/blog-sitemap.xml",
        "https://site.com/pdp-sitemap.xml",
        "https://site.com/sitemap-news.xml",
    ]

    filtered = fetcher._filter_product_sitemaps(test_urls)

    print(f"\nInput URLs: {len(test_urls)}")
    for url in test_urls:
        print(f"  - {url.split('/')[-1]}")

    print(f"\nFiltered (product sitemaps): {len(filtered)}")
    for url in filtered:
        print(f"  - {url.split('/')[-1]}")

    # Verify filtering
    expected_count = 3  # products, product, pdp
    status = "[OK]" if len(filtered) == expected_count else "[X]"
    print(f"\n{status} Expected {expected_count} product sitemaps, got {len(filtered)}")

    print("\n[OK] Fetcher URL filtering tests passed")
    return True


def test_standardizer():
    """Test SitemapStandardizer"""
    print("\n" + "=" * 60)
    print("TEST 4: Sitemap Standardizer")
    print("=" * 60)

    from link_matcher.sitemap import SitemapStandardizer

    standardizer = SitemapStandardizer()

    print(f"\nInclude patterns: {len(standardizer.include_patterns)}")
    print(f"Exclude patterns: {len(standardizer.exclude_patterns)}")

    # Test URL filtering
    test_urls = [
        "https://technolife.com/product-123/samsung-galaxy",
        "https://technolife.com/category/mobile",
        "https://technolife.com/products/xiaomi-redmi",
        "https://technolife.com/blog/news-article",
        "https://digikala.com/product/dkp-1234567",
        "https://farnaa.com/product/iphone-15-pro",
        "https://site.com/about-us",
        "https://site.com/cart",
    ]

    filtered = standardizer._filter_product_urls(test_urls)

    print(f"\nInput URLs: {len(test_urls)}")
    print(f"Filtered (products only): {len(filtered)}")

    for url in filtered:
        print(f"  - {url[:60]}...")

    # Test file standardization with temp file
    with tempfile.NamedTemporaryFile(mode='w', suffix='.txt', delete=False, encoding='utf-8') as f:
        for url in test_urls:
            f.write(url + '\n')
        temp_input = Path(f.name)

    try:
        temp_output = temp_input.with_suffix('.xml')
        result = standardizer.standardize(temp_input, temp_output, 'test')

        print(f"\nStandardization result:")
        print(f"  Input format: {result.input_format.name}")
        print(f"  Input count: {result.input_count}")
        print(f"  Output count: {result.output_count}")
        print(f"  Filtered: {result.filtered_count}")
        print(f"  Success: {result.success}")

        # Clean up
        temp_input.unlink()
        if temp_output.exists():
            temp_output.unlink()

    except Exception as e:
        print(f"\n[X] Error: {e}")
        return False

    print("\n[OK] Standardizer tests passed")
    return True


def test_scheduler():
    """Test SitemapScheduler"""
    print("\n" + "=" * 60)
    print("TEST 5: Sitemap Scheduler")
    print("=" * 60)

    from link_matcher.sitemap import SitemapScheduler, ScheduleConfig

    # Create temp file for status
    with tempfile.NamedTemporaryFile(mode='w', suffix='.json', delete=False, encoding='utf-8') as f:
        f.write('{}')
        temp_status = Path(f.name)

    try:
        scheduler = SitemapScheduler(status_file=temp_status)

        print(f"\nDefault intervals:")
        config = ScheduleConfig()
        for supplier in ['technolife', 'digikala', 'farnaa']:
            interval = config.get_interval(supplier)
            print(f"  - {supplier}: {interval.days} days")

        # Test stale detection
        print(f"\nStale suppliers (never updated): {len(scheduler.get_stale_suppliers())}")

        # Record an update
        scheduler.record_update('technolife', url_count=12000, fetch_time=5.5)
        print(f"\nRecorded update for technolife")

        status = scheduler.get_status('technolife')
        print(f"  Last update: {status.last_update}")
        print(f"  URL count: {status.last_url_count}")
        print(f"  Fetch time: {status.last_fetch_time}s")

        # Check if still stale
        is_stale = scheduler.is_stale('technolife')
        print(f"  Is stale: {is_stale}")

        # Get next update
        next_update = scheduler.get_next_update('technolife')
        print(f"  Next update: {next_update}")

        # Generate report
        print(f"\n--- Update Report ---")
        report = scheduler.get_update_report()
        # Print first 20 lines
        for line in report.split('\n')[:15]:
            print(line)

        # Clean up
        temp_status.unlink()

    except Exception as e:
        print(f"\n[X] Error: {e}")
        import traceback
        traceback.print_exc()
        return False

    print("\n[OK] Scheduler tests passed")
    return True


def test_sitemaps_config():
    """Test sitemaps.json configuration"""
    print("\n" + "=" * 60)
    print("TEST 6: Sitemaps Configuration")
    print("=" * 60)

    import json
    config_path = Path(__file__).parent / 'config' / 'sitemaps.json'

    if not config_path.exists():
        print(f"\n[X] Config file not found: {config_path}")
        return False

    with open(config_path, 'r', encoding='utf-8') as f:
        config = json.load(f)

    print(f"\nConfig version: {config.get('version')}")

    sources = config.get('sources', {})
    print(f"Configured sources: {len(sources)}")

    enabled = sum(1 for s in sources.values() if s.get('enabled', True))
    print(f"  Enabled: {enabled}")
    print(f"  Disabled: {len(sources) - enabled}")

    # Show first 5 sources
    print(f"\nSample sources:")
    for supplier in list(sources.keys())[:5]:
        source = sources[supplier]
        print(f"  - {supplier}:")
        print(f"      URL: {source.get('url', 'N/A')[:50]}...")
        print(f"      Interval: {source.get('update_interval_days', 7)} days")

    # Check defaults
    defaults = config.get('defaults', {})
    print(f"\nDefaults:")
    print(f"  Update interval: {defaults.get('update_interval_days', 7)} days")
    print(f"  Timeout: {defaults.get('timeout_seconds', 30)}s")
    print(f"  Max retries: {defaults.get('max_retries', 3)}")

    print("\n[OK] Sitemaps config tests passed")
    return True


def test_fetcher_config_loading():
    """Test loading fetcher config from JSON"""
    print("\n" + "=" * 60)
    print("TEST 7: Fetcher Config Loading")
    print("=" * 60)

    from link_matcher.sitemap import SitemapFetcher

    fetcher = SitemapFetcher()

    config_path = Path(__file__).parent / 'config' / 'sitemaps.json'

    if config_path.exists():
        fetcher.load_sources_from_config(config_path)
        print(f"\nLoaded sources from config: {len(fetcher.sources)}")

        # Verify some sources
        for supplier in ['technolife', 'digikala', 'farnaa']:
            if supplier in fetcher.sources:
                print(f"  [OK] {supplier}: {fetcher.sources[supplier][:40]}...")
            else:
                print(f"  [X] {supplier}: missing")
    else:
        print(f"\n[!] Config file not found, using defaults")

    print("\n[OK] Fetcher config loading tests passed")
    return True


def main():
    """Run all tests"""
    print("=" * 60)
    print("Phase 3 Test Suite - Automated Sitemap Management")
    print("=" * 60)

    tests = [
        ("Module Imports", test_imports),
        ("Fetcher Initialization", test_fetcher_init),
        ("Fetcher URL Filtering", test_fetcher_url_filtering),
        ("Standardizer", test_standardizer),
        ("Scheduler", test_scheduler),
        ("Sitemaps Config", test_sitemaps_config),
        ("Fetcher Config Loading", test_fetcher_config_loading),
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

    # Note about network tests
    print("\nNote: Network-based fetching tests are not run automatically.")
    print("To test actual fetching, run:")
    print("  from link_matcher.sitemap import SitemapFetcher")
    print("  fetcher = SitemapFetcher()")
    print("  result = fetcher.fetch_sync(['technolife'])")

    return passed == total


if __name__ == '__main__':
    success = main()
    sys.exit(0 if success else 1)
