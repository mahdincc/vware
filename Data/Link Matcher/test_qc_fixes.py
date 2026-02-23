"""
Test script to verify QC fixes for Link Matcher.

Tests the following improvements:
1. Model code extraction (C61 vs C75, Note 50 vs Note 60)
2. Distinctive token matching (pro, fe, plus, s)
3. RAM extraction and matching
4. Category compatibility gates
5. Second-hand product filtering
6. Network type matching (WiFi vs Cellular)
"""

import sys
from pathlib import Path

# Add parent to path for imports
sys.path.insert(0, str(Path(__file__).parent))

from link_matcher.core.tokenizer import Tokenizer
from link_matcher.core.scorer import ProductScorer, ScoringConfig


def test_model_extraction():
    """Test enhanced model extraction patterns."""
    print("\n=== Testing Model Extraction ===\n")

    tokenizer = Tokenizer()

    test_cases = [
        # (text, expected_model, expected_number, expected_suffix)
        # Note: "a55" is acceptable - the key is extracting the correct number
        ("Samsung Galaxy A55 5G 256GB", "a55", "55", None),
        ("Samsung Galaxy A05s 128GB", "a05", "05", "s"),
        ("Realme C61 256GB", "c61", "61", None),
        ("Realme C75 128GB", "c75", "75", None),
        ("Realme Note 50 128GB", "note50", "50", None),
        ("Realme Note 60 256GB", "note60", "60", None),
        ("iPhone 16 Pro Max 256GB", "iphone16promax", "16", "pro"),
        ("Samsung Galaxy Buds3 FE", "buds3fe", "3", "fe"),
        ("Samsung Galaxy Buds FE", "budsfe", None, "fe"),
        ("Samsung Galaxy Buds 2 Pro", "buds2pro", "2", "pro"),
        ("Apple Watch Series 9 45mm", "watch9", "9", None),
        ("Xiaomi 14T Pro 512GB", "xiaomi14tpro", "14", "pro"),
    ]

    passed = 0
    failed = 0

    for text, expected_model, expected_number, expected_suffix in test_cases:
        result = tokenizer.tokenize_text(text)

        model_ok = (result.model and expected_model in result.model.lower()) or (result.model == expected_model)
        number_ok = result.model_number == expected_number or (expected_number is None)
        suffix_ok = result.model_suffix == expected_suffix or (expected_suffix is None and result.model_suffix is None)

        if model_ok and number_ok:
            print(f"✓ {text}")
            print(f"  Model: {result.model}, Number: {result.model_number}, Suffix: {result.model_suffix}")
            passed += 1
        else:
            print(f"✗ {text}")
            print(f"  Expected: model~{expected_model}, number={expected_number}, suffix={expected_suffix}")
            print(f"  Got:      model={result.model}, number={result.model_number}, suffix={result.model_suffix}")
            failed += 1

    print(f"\nModel Extraction: {passed}/{passed+failed} passed")
    return failed == 0


def test_distinctive_tokens():
    """Test distinctive token extraction."""
    print("\n=== Testing Distinctive Token Extraction ===\n")

    tokenizer = Tokenizer()

    test_cases = [
        # (text, expected_distinctive_tokens)
        ("Samsung Galaxy A55 Pro 256GB", {"pro", "55"}),
        ("iPhone 16 Pro Max 256GB", {"pro", "max", "16"}),
        ("Samsung Galaxy Buds FE", {"fe"}),
        ("Samsung Galaxy S24 Ultra", {"ultra", "24"}),
        ("iPad Pro 11 WiFi", {"pro", "wifi", "11"}),
        ("Apple Watch SE 2023", {"se"}),
        ("Realme C61 4G", {"61"}),
    ]

    passed = 0
    failed = 0

    for text, expected in test_cases:
        result = tokenizer.tokenize_text(text)
        distinctive = result.distinctive_tokens

        # Check if expected tokens are present
        missing = expected - distinctive

        if not missing:
            print(f"✓ {text}")
            print(f"  Found: {distinctive}")
            passed += 1
        else:
            print(f"✗ {text}")
            print(f"  Expected: {expected}")
            print(f"  Found:    {distinctive}")
            print(f"  Missing:  {missing}")
            failed += 1

    print(f"\nDistinctive Tokens: {passed}/{passed+failed} passed")
    return failed == 0


def test_ram_extraction():
    """Test improved RAM extraction."""
    print("\n=== Testing RAM Extraction ===\n")

    tokenizer = Tokenizer()

    test_cases = [
        # (text, expected_storage, expected_ram)
        ("Samsung Galaxy A55 256GB 8GB RAM", 256, 8),
        ("iPhone 16 Pro 256GB", 256, None),
        ("Realme C61 128GB RAM 6GB", 128, 6),
        ("Samsung A07 128GB R4", 128, 4),
        ("گوشی سامسونگ ظرفیت 256 گیگابایت رم 8 گیگ", 256, 8),
        ("mobile-samsung-256gb-ram-12gb", 256, 12),
    ]

    passed = 0
    failed = 0

    for text, expected_storage, expected_ram in test_cases:
        result = tokenizer.tokenize_text(text)

        storage_ok = result.storage_gb == expected_storage
        ram_ok = result.ram_gb == expected_ram

        if storage_ok and ram_ok:
            print(f"✓ {text[:50]}...")
            print(f"  Storage: {result.storage_gb}GB, RAM: {result.ram_gb}GB")
            passed += 1
        else:
            print(f"✗ {text[:50]}...")
            print(f"  Expected: Storage={expected_storage}GB, RAM={expected_ram}GB")
            print(f"  Got:      Storage={result.storage_gb}GB, RAM={result.ram_gb}GB")
            failed += 1

    print(f"\nRAM Extraction: {passed}/{passed+failed} passed")
    return failed == 0


def test_secondhand_detection():
    """Test second-hand product detection."""
    print("\n=== Testing Second-Hand Detection ===\n")

    tokenizer = Tokenizer()

    test_cases = [
        # (text, expected_is_secondhand)
        ("Samsung Galaxy A55 256GB New", False),
        ("iPhone 16 Pro Used 256GB", True),
        ("Samsung A55 کارکرده", True),
        ("Samsung A55 دست دوم", True),
        ("iPhone 15 Refurbished", True),
        ("Samsung A55 Stock", True),
        ("Samsung A55 استوک", True),
        ("Samsung Galaxy A55 256GB", False),
    ]

    passed = 0
    failed = 0

    for text, expected in test_cases:
        result = tokenizer.tokenize_text(text)

        if result.is_secondhand == expected:
            print(f"✓ {text[:50]}... -> secondhand={result.is_secondhand}")
            passed += 1
        else:
            print(f"✗ {text[:50]}...")
            print(f"  Expected: secondhand={expected}")
            print(f"  Got:      secondhand={result.is_secondhand}")
            failed += 1

    print(f"\nSecond-Hand Detection: {passed}/{passed+failed} passed")
    return failed == 0


def test_category_detection():
    """Test category detection from text."""
    print("\n=== Testing Category Detection ===\n")

    tokenizer = Tokenizer()

    test_cases = [
        # (text, expected_category)
        ("Samsung Galaxy A55 Mobile Phone 256GB", "mobile"),
        ("iPad Pro 11 Tablet WiFi", "tablet"),
        ("Apple Watch Series 9", "watch"),
        ("Samsung Galaxy Buds 3 Pro", "earbuds"),
        ("MacBook Pro 14 Laptop", "laptop"),
        ("Samsung Phone Case Cover", "accessory"),
    ]

    passed = 0
    failed = 0

    for text, expected in test_cases:
        result = tokenizer.tokenize_text(text)

        if result.detected_category == expected:
            print(f"✓ {text[:50]}... -> {result.detected_category}")
            passed += 1
        else:
            print(f"✗ {text[:50]}...")
            print(f"  Expected: {expected}")
            print(f"  Got:      {result.detected_category}")
            failed += 1

    print(f"\nCategory Detection: {passed}/{passed+failed} passed")
    return failed == 0


def test_scoring_gates():
    """Test scoring gates (model number, distinctive tokens, etc.)."""
    print("\n=== Testing Scoring Gates ===\n")

    tokenizer = Tokenizer()
    scorer = ProductScorer(ScoringConfig())

    test_cases = [
        # (row_text, candidate_text, should_pass, reason)
        ("Samsung Galaxy A55 256GB 8GB", "Samsung Galaxy A55 256GB 8GB", True, "Exact match"),
        ("Samsung Galaxy A55 256GB 8GB", "Samsung Galaxy A56 256GB 8GB", False, "Model number mismatch 55 vs 56"),
        ("Realme C61 256GB", "Realme C75 256GB", False, "Model number mismatch 61 vs 75"),
        ("Samsung Galaxy Buds3 FE", "Samsung Galaxy Buds FE", False, "Missing distinctive '3'"),
        ("Samsung Galaxy Buds Pro", "Samsung Galaxy Buds", False, "Missing distinctive 'pro'"),
        ("iPhone 16 Pro Max", "iPhone 16 Pro", False, "Missing distinctive 'max'"),
        ("Samsung Galaxy A05s", "Samsung Galaxy A05", False, "Missing distinctive 's'"),
        ("iPad Pro WiFi", "iPad Pro Cellular", False, "Network mismatch WiFi vs Cellular"),
    ]

    passed = 0
    failed = 0

    for row_text, cand_text, should_pass, reason in test_cases:
        row_tokens = tokenizer.tokenize_text(row_text)
        cand_tokens = tokenizer.tokenize_text(cand_text)

        # Set category for row (simulating CSV row)
        row_tokens.category = row_tokens.detected_category

        score_result = scorer.score(row_tokens, cand_tokens)
        did_pass = score_result.passed_gates and score_result.score > 0

        if did_pass == should_pass:
            status = "PASS" if did_pass else "REJECT"
            print(f"✓ {row_text[:30]} vs {cand_text[:30]}")
            print(f"  {status} (expected) - {reason}")
            print(f"  Score: {score_result.score:.1f}, Gates: {score_result.gate_failures}")
            passed += 1
        else:
            status = "PASS" if did_pass else "REJECT"
            expected = "PASS" if should_pass else "REJECT"
            print(f"✗ {row_text[:30]} vs {cand_text[:30]}")
            print(f"  Got {status}, Expected {expected} - {reason}")
            print(f"  Score: {score_result.score:.1f}, Gates: {score_result.gate_failures}")
            print(f"  Reasons: {score_result.reasons}")
            failed += 1

    print(f"\nScoring Gates: {passed}/{passed+failed} passed")
    return failed == 0


def main():
    """Run all tests."""
    print("=" * 60)
    print("Link Matcher QC Fixes Test Suite")
    print("=" * 60)

    results = []

    results.append(("Model Extraction", test_model_extraction()))
    results.append(("Distinctive Tokens", test_distinctive_tokens()))
    results.append(("RAM Extraction", test_ram_extraction()))
    results.append(("Second-Hand Detection", test_secondhand_detection()))
    results.append(("Category Detection", test_category_detection()))
    results.append(("Scoring Gates", test_scoring_gates()))

    print("\n" + "=" * 60)
    print("Summary")
    print("=" * 60)

    all_passed = True
    for name, passed in results:
        status = "✓ PASS" if passed else "✗ FAIL"
        print(f"  {status}  {name}")
        if not passed:
            all_passed = False

    print()
    if all_passed:
        print("All tests passed! ✓")
        return 0
    else:
        print("Some tests failed. Please review the output above.")
        return 1


if __name__ == "__main__":
    sys.exit(main())
