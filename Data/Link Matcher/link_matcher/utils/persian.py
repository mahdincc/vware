"""
Persian text utilities for Link Matcher

Handles Persian character normalization, text extraction, and spec parsing.
"""

import re
from typing import Dict, Optional, Tuple


# Persian digit mapping
PERSIAN_DIGITS = {
    '۰': '0', '۱': '1', '۲': '2', '۳': '3', '۴': '4',
    '۵': '5', '۶': '6', '۷': '7', '۸': '8', '۹': '9',
}

# Arabic digit mapping
ARABIC_DIGITS = {
    '٠': '0', '١': '1', '٢': '2', '٣': '3', '٤': '4',
    '٥': '5', '٦': '6', '٧': '7', '٨': '8', '٩': '9',
}

# Persian character normalization
PERSIAN_NORMALIZATION = {
    'ي': 'ی',  # Arabic Ya to Persian Ya
    'ك': 'ک',  # Arabic Kaf to Persian Kaf
    '‌': '',   # Zero-width non-joiner
    '\u200c': '',  # ZWNJ
}


def normalize_persian(text: str) -> str:
    """
    Normalize Persian text for consistent matching.

    - Converts Arabic characters to Persian equivalents
    - Converts Persian/Arabic digits to Western digits
    - Removes zero-width characters
    """
    if not text:
        return ''

    result = text

    # Normalize characters
    for old, new in PERSIAN_NORMALIZATION.items():
        result = result.replace(old, new)

    # Convert Persian digits
    for persian, western in PERSIAN_DIGITS.items():
        result = result.replace(persian, western)

    # Convert Arabic digits
    for arabic, western in ARABIC_DIGITS.items():
        result = result.replace(arabic, western)

    return result


def extract_persian_specs(text: str) -> Dict[str, Optional[int]]:
    """
    Extract storage and RAM specs from Persian text.

    Patterns:
    - ظرفیت 256 گیگابایت
    - رم 8 گیگابایت
    - 256GB/8GB
    - ۲۵۶ گیگ
    """
    specs = {'storage_gb': None, 'ram_gb': None}

    # Normalize text
    text = normalize_persian(text.lower())

    # Pattern: ظرفیت-256 or ظرفیت 256
    storage_patterns = [
        r'ظرفیت[_\-\s]*(\d+)',
        r'حافظه[_\-\s]*(\d+)',
        r'(\d+)\s*گیگابایت\s*حافظه',
        r'(\d+)\s*gb\s*storage',
    ]

    for pattern in storage_patterns:
        match = re.search(pattern, text)
        if match:
            val = int(match.group(1))
            if val >= 16:  # Storage is typically 16GB or more
                specs['storage_gb'] = val
                break

    # Pattern: رم-8 or رم 8
    ram_patterns = [
        r'رم[_\-\s]*(\d+)',
        r'(\d+)\s*گیگابایت\s*رم',
        r'(\d+)\s*gb\s*ram',
    ]

    for pattern in ram_patterns:
        match = re.search(pattern, text)
        if match:
            val = int(match.group(1))
            if val <= 32:  # RAM is typically 32GB or less
                specs['ram_gb'] = val
                break

    # Fallback: Extract all GB values and use heuristics
    if not specs['storage_gb'] or not specs['ram_gb']:
        gb_matches = re.findall(r'(\d+)\s*(?:gb|گیگابایت|گیگ)', text)
        gb_values = [int(m) for m in gb_matches if int(m) in {4, 6, 8, 12, 16, 32, 64, 128, 256, 512, 1024}]

        if len(gb_values) >= 2:
            if not specs['storage_gb']:
                specs['storage_gb'] = max(gb_values)
            if not specs['ram_gb']:
                specs['ram_gb'] = min(gb_values)
        elif len(gb_values) == 1:
            val = gb_values[0]
            if val >= 32 and not specs['storage_gb']:
                specs['storage_gb'] = val
            elif val <= 16 and not specs['ram_gb']:
                specs['ram_gb'] = val

    return specs


def extract_persian_model(text: str) -> Optional[str]:
    """
    Extract model identifier from Persian text.

    Examples:
    - "گلکسی A54" -> "a54"
    - "آیفون 15 پرو" -> "15 pro"
    - "ردمی نوت 13" -> "note 13"
    """
    text = normalize_persian(text.lower())

    # iPhone patterns
    iphone_match = re.search(r'آیفون\s*(\d+)\s*(پرو|مکس|پلاس)?', text)
    if iphone_match:
        model = f"iphone{iphone_match.group(1)}"
        if iphone_match.group(2):
            suffix_map = {'پرو': 'pro', 'مکس': 'max', 'پلاس': 'plus'}
            model += suffix_map.get(iphone_match.group(2), '')
        return model

    # Galaxy patterns
    galaxy_match = re.search(r'گلکسی\s*([a-z]?\d+[a-z]*)', text)
    if galaxy_match:
        return f"galaxy{galaxy_match.group(1)}"

    # Redmi patterns
    redmi_match = re.search(r'ردمی\s*(نوت\s*)?(\d+[a-z]*)', text)
    if redmi_match:
        model = "redmi"
        if redmi_match.group(1):
            model += "note"
        model += redmi_match.group(2)
        return model

    return None


def is_persian(text: str) -> bool:
    """Check if text contains Persian characters"""
    persian_range = re.compile(r'[\u0600-\u06FF\u0750-\u077F\uFB50-\uFDFF\uFE70-\uFEFF]')
    return bool(persian_range.search(text))


def extract_color_persian(text: str) -> Optional[str]:
    """Extract color name from Persian text"""
    color_map = {
        'مشکی': 'black',
        'سفید': 'white',
        'آبی': 'blue',
        'سبز': 'green',
        'قرمز': 'red',
        'طلایی': 'gold',
        'نقره‌ای': 'silver',
        'بنفش': 'purple',
        'صورتی': 'pink',
        'خاکستری': 'gray',
        'نارنجی': 'orange',
        'زرد': 'yellow',
        'کرم': 'cream',
        'تیتانیوم': 'titanium',
    }

    text_lower = normalize_persian(text.lower())
    for persian, english in color_map.items():
        if persian in text_lower:
            return english

    return None
