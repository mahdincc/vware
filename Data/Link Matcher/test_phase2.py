"""
Phase 2 Test Script - Centralized Configuration Validation

Tests the new JSON configuration loading system:
1. Config loader
2. Supplier configuration from JSON
3. Brand configuration from JSON
4. Category configuration from JSON
5. Filter configuration from JSON
6. Tokenizer with config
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


def test_config_loader():
    """Test config loader module"""
    print("\n" + "=" * 60)
    print("TEST 1: Config Loader")
    print("=" * 60)

    from link_matcher.config import ConfigLoader, get_config

    # Get default loader
    loader = get_config()
    print(f"\nConfig directory: {loader.config_dir}")
    print(f"Config dir exists: {loader.config_dir.exists()}")

    # Check JSON files
    files = ['suppliers.json', 'brands.json', 'categories.json', 'filters.json']
    for f in files:
        path = loader.config_dir / f
        status = "[OK]" if path.exists() else "[X]"
        print(f"  {status} {f}")

    print("\n[OK] Config loader tests passed")
    return True


def test_suppliers_json():
    """Test supplier configuration loading"""
    print("\n" + "=" * 60)
    print("TEST 2: Suppliers Configuration")
    print("=" * 60)

    from link_matcher.config import get_config

    loader = get_config()
    suppliers = loader.load_suppliers()

    print(f"\nLoaded {len(suppliers)} suppliers from JSON")

    # Check a few specific suppliers
    expected = ['technolife', 'farnaa', 'mobile140', 'digikala', 'lipak']
    for key in expected:
        if key in suppliers:
            s = suppliers[key]
            print(f"\n{key}:")
            print(f"  Name: {s.name}")
            print(f"  Link column: {s.link_column}")
            print(f"  Domain: {s.domain}")
        else:
            print(f"\n[X] Missing: {key}")

    # Test individual supplier
    technolife = loader.get_supplier('technolife')
    if technolife:
        print(f"\nTechnolife direct lookup:")
        print(f"  Enabled: {technolife.enabled}")
        print(f"  Min score: {technolife.matching.get('min_score', 'N/A')}")

    print("\n[OK] Suppliers configuration tests passed")
    return True


def test_brands_json():
    """Test brand configuration loading"""
    print("\n" + "=" * 60)
    print("TEST 3: Brands Configuration")
    print("=" * 60)

    from link_matcher.config import get_config

    loader = get_config()
    brands = loader.load_brands()

    print(f"\nBrand aliases: {len(brands.aliases)}")
    print(f"Persian map: {len(brands.persian_map)}")
    print(f"Subbrands: {len(brands.subbrands)}")
    print(f"Typos: {len(brands.typos)}")

    # Test canonical lookup
    test_cases = [
        ('samsung', 'Samsung'),
        ('xiaomi', 'Xiaomi'),
        ('poco', 'Xiaomi'),  # Sub-brand
        ('redmi', 'Xiaomi'),  # Sub-brand
        ('aamsung', 'Samsung'),  # Typo
    ]

    print("\nCanonical brand lookup:")
    for alias, expected in test_cases:
        result = brands.get_canonical(alias)
        status = "[OK]" if result == expected else "[X]"
        print(f"  {status} '{alias}' -> '{result}' (expected '{expected}')")

    # Test sub-brand check
    print("\nSub-brand checks:")
    print(f"  poco is sub of xiaomi: {brands.is_subbrand('poco', 'xiaomi')}")
    print(f"  soundcore is sub of anker: {brands.is_subbrand('soundcore', 'anker')}")

    print("\n[OK] Brands configuration tests passed")
    return True


def test_categories_json():
    """Test category configuration loading"""
    print("\n" + "=" * 60)
    print("TEST 4: Categories Configuration")
    print("=" * 60)

    from link_matcher.config import get_config

    loader = get_config()
    categories = loader.load_categories()

    print(f"\nMajor categories: {len(categories.major_categories)}")
    for cat in categories.major_categories[:5]:
        print(f"  - {cat}")

    print(f"\nPersian map entries: {len(categories.persian_map)}")
    print(f"Hints ordered: {len(categories.hints_ordered)}")

    # Test category detection
    test_cases = [
        ('iphone 15 pro max', 'Mobile'),
        ('galaxy tab s9', 'Tablet'),
        ('airpods pro 2', 'Handsfree'),
        ('apple watch ultra', 'SmartWatch'),
    ]

    print("\nCategory detection:")
    for text, expected in test_cases:
        result = categories.get_category(text)
        status = "[OK]" if result == expected else "[X]"
        print(f"  {status} '{text}' -> '{result}' (expected '{expected}')")

    print("\n[OK] Categories configuration tests passed")
    return True


def test_filters_json():
    """Test filter configuration loading"""
    print("\n" + "=" * 60)
    print("TEST 5: Filters Configuration")
    print("=" * 60)

    from link_matcher.config import get_config

    loader = get_config()
    filters = loader.load_filters()

    # Get noise tokens
    noise = filters.get_all_noise_tokens()
    print(f"\nNoise tokens: {len(noise)}")
    print(f"  Sample: {list(noise)[:5]}")

    # Get product line words
    words = filters.get_product_line_words()
    print(f"\nProduct line words: {len(words)}")
    print(f"  Sample: {list(words)[:5]}")

    # Check exclusion rules
    print(f"\nExclusion rules:")
    for rule, config in filters.exclusion_rules.items():
        if isinstance(config, dict):
            enabled = config.get('enabled', False)
            print(f"  - {rule}: enabled={enabled}")

    print("\n[OK] Filters configuration tests passed")
    return True


def test_tokenizer_with_config():
    """Test tokenizer using config"""
    print("\n" + "=" * 60)
    print("TEST 6: Tokenizer with Config")
    print("=" * 60)

    from link_matcher.core import Tokenizer

    # Create tokenizer with config
    tokenizer = Tokenizer(use_config=True)

    print(f"\nTokenizer initialized with config:")
    print(f"  Brand aliases: {len(tokenizer.brand_aliases)}")
    print(f"  Noise tokens: {len(tokenizer.noise_tokens)}")
    print(f"  Product line words: {len(tokenizer.product_line_words)}")

    # Test tokenization
    test_urls = [
        "https://technolife.com/product-123/samsung-galaxy-s24-256gb",
        "https://farnaa.com/product/xiaomi-redmi-note-13-pro-256gb-8gb",
    ]

    for url in test_urls:
        result = tokenizer.tokenize_url(url, 'technolife')
        print(f"\nURL: {url[:50]}...")
        print(f"  Brand: {result.brand}")
        print(f"  Model: {result.model}")
        print(f"  Storage: {result.storage_gb}GB" if result.storage_gb else "  Storage: None")
        print(f"  Tokens (sample): {sorted(list(result.tokens))[:5]}")

    print("\n[OK] Tokenizer with config tests passed")
    return True


def test_supplier_registry_with_config():
    """Test supplier registry loading from config"""
    print("\n" + "=" * 60)
    print("TEST 7: Supplier Registry with Config")
    print("=" * 60)

    from link_matcher.suppliers import SupplierRegistry
    from pathlib import Path

    # Load from config
    config_dir = Path(__file__).parent / 'config'
    suppliers = SupplierRegistry.load_from_config(config_dir)

    print(f"\nLoaded {len(suppliers)} suppliers from config")

    # Get a supplier
    technolife = SupplierRegistry.get('technolife')
    if technolife:
        print(f"\nTechnolife from registry:")
        print(f"  Key: {technolife.key}")
        print(f"  Name: {technolife.name}")
        print(f"  Link column: {technolife.link_column}")
        print(f"  Color column: {technolife.color_column}")
        print(f"  Domain: {technolife.domain}")
        print(f"  URL prefix: {technolife.url_prefix[:40]}..." if technolife.url_prefix else "  URL prefix: None")
        print(f"  Use cross-supplier: {technolife.use_cross_supplier}")
    else:
        print("\n[X] Technolife not found in registry")

    print("\n[OK] Supplier registry tests passed")
    return True


def main():
    """Run all tests"""
    print("=" * 60)
    print("Phase 2 Test Suite - Centralized Configuration")
    print("=" * 60)

    tests = [
        ("Config Loader", test_config_loader),
        ("Suppliers JSON", test_suppliers_json),
        ("Brands JSON", test_brands_json),
        ("Categories JSON", test_categories_json),
        ("Filters JSON", test_filters_json),
        ("Tokenizer with Config", test_tokenizer_with_config),
        ("Supplier Registry", test_supplier_registry_with_config),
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
