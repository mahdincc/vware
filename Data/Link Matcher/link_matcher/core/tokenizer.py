"""
Tokenizer - Extract meaningful tokens from URLs and product names

Handles:
- English word extraction
- Persian text normalization
- Model code detection (a54, s24, etc.)
- Compound token creation (iphone + 14 = iphone14)
- Spec extraction (storage, RAM)

Supports loading configuration from:
- Python constants (legacy)
- JSON config files (Phase 2)
"""

import re
from typing import Set, Dict, Optional, List, Tuple
from urllib.parse import unquote
from dataclasses import dataclass

from ..utils.constants import (
    NOISE_TOKENS,
    PRODUCT_LINE_WORDS,
    SPEC_NUMBERS,
    BRAND_ALIASES,
    TOKEN_ALIASES,
    MODEL_SERIES_PATTERNS,
    DISTINCTIVE_TOKENS,
    MODEL_NUMBER_TOKENS,
    SECONDHAND_INDICATORS,
    CATEGORY_KEYWORDS,
    RAM_PATTERNS,
    STORAGE_PATTERNS,
    VALID_RAM_SIZES,
    VALID_STORAGE_SIZES,
    ACCESSORY_INDICATORS,
    MAIN_PRODUCT_INDICATORS,
)
from ..utils.persian import normalize_persian, is_persian


@dataclass
class TokenResult:
    """Result of tokenization"""
    tokens: Set[str]
    brand: Optional[str] = None
    model: Optional[str] = None
    model_number: Optional[str] = None  # Extracted number (e.g., "61" from C61)
    model_suffix: Optional[str] = None  # Extracted suffix (e.g., "pro", "fe", "s")
    storage_gb: Optional[int] = None
    ram_gb: Optional[int] = None
    category: Optional[str] = None
    detected_category: Optional[str] = None  # Category detected from text
    is_persian: bool = False
    is_secondhand: bool = False  # True if appears to be used/refurbished
    is_accessory: bool = False  # True if product is an accessory (case, glass, etc.)
    distinctive_tokens: Set[str] = None  # Tokens that must match (pro, fe, etc.)
    network_type: Optional[str] = None  # wifi, cellular, 5g, etc.

    def __post_init__(self):
        if self.distinctive_tokens is None:
            self.distinctive_tokens = set()


class Tokenizer:
    """
    Extract tokens from text for matching.

    Supports:
    - URLs (extracts slug and tokenizes)
    - Product names (English and Persian)
    - Model codes and compound tokens

    Can load brand aliases and noise tokens from JSON config (Phase 2).
    """

    def __init__(
        self,
        noise_tokens: Set[str] = None,
        brand_aliases: Dict[str, str] = None,
        product_line_words: Set[str] = None,
        use_config: bool = False
    ):
        """
        Initialize tokenizer.

        Args:
            noise_tokens: Set of tokens to exclude
            brand_aliases: Dict mapping aliases to canonical brand names
            product_line_words: Set of product line words for compound tokens
            use_config: If True, load settings from JSON config files
        """
        if use_config:
            self._load_from_config()
        else:
            self.noise_tokens = noise_tokens or NOISE_TOKENS
            self.brand_aliases = brand_aliases or BRAND_ALIASES
            self.product_line_words = product_line_words or PRODUCT_LINE_WORDS
            self.token_aliases = TOKEN_ALIASES

    def _load_from_config(self):
        """Load settings from JSON config files"""
        try:
            from ..config import get_config
            loader = get_config()

            # Load brands config
            brands = loader.load_brands()
            self.brand_aliases = {**brands.aliases, **brands.persian_map, **brands.typos}

            # Load filters config
            filters = loader.load_filters()
            self.noise_tokens = filters.get_all_noise_tokens()
            self.product_line_words = filters.get_product_line_words()
            self.token_aliases = TOKEN_ALIASES

        except Exception:
            # Fall back to constants
            self.noise_tokens = NOISE_TOKENS
            self.brand_aliases = BRAND_ALIASES
            self.product_line_words = PRODUCT_LINE_WORDS
            self.token_aliases = TOKEN_ALIASES

    def tokenize_url(self, url: str, supplier_key: str = None) -> TokenResult:
        """
        Tokenize a product URL.

        Args:
            url: Full product URL
            supplier_key: Supplier identifier for prefix removal

        Returns:
            TokenResult with extracted tokens and specs
        """
        # Decode URL
        url = unquote(url)

        # Extract slug
        slug = self._extract_slug(url, supplier_key)

        # Tokenize slug
        return self.tokenize_text(slug)

    def tokenize_text(self, text: str) -> TokenResult:
        """
        Tokenize product text (name, slug, etc.).

        Args:
            text: Text to tokenize

        Returns:
            TokenResult with extracted tokens and specs
        """
        result = TokenResult(tokens=set(), distinctive_tokens=set())
        text_lower = normalize_persian(text.lower())

        # Check if Persian
        result.is_persian = is_persian(text)

        # Check for second-hand indicators
        result.is_secondhand = self._check_secondhand(text_lower)

        # Check for accessory indicators (case, glass, cover, etc.)
        result.is_accessory = self._check_accessory(text_lower)

        # Extract tokens
        result.tokens = self._extract_tokens(text_lower)

        # Extract brand
        result.brand = self._extract_brand(text_lower)

        # Extract model with enhanced pattern matching
        model_info = self._extract_model_enhanced(text_lower, result.brand)
        result.model = model_info.get('model')
        result.model_number = model_info.get('number')
        result.model_suffix = model_info.get('suffix')

        # Extract distinctive tokens (must-match tokens)
        result.distinctive_tokens = self._extract_distinctive_tokens(text_lower)

        # Extract specs with improved patterns
        specs = self._extract_specs_enhanced(text_lower)
        result.storage_gb = specs.get('storage_gb')
        result.ram_gb = specs.get('ram_gb')

        # Detect category from text
        result.detected_category = self._detect_category(text_lower)

        # Extract network type
        result.network_type = self._extract_network_type(text_lower)

        # Add compound tokens
        result.tokens.update(self._create_compound_tokens(text_lower))

        return result

    def tokenize_row(self, row: Dict) -> TokenResult:
        """
        Tokenize a CSV row using multiple fields.

        Combines tokens from:
        - 2-Normallized Name (English name) - primary
        - 1-Name En (English name) - fallback
        - 2-Name (Persian name) - fallback
        - 8-Snappshop Name (product name)
        - 4-Brand
        - 3-Category
        """
        combined_result = TokenResult(tokens=set(), distinctive_tokens=set())

        # Tokenize English name - try multiple column names
        name_en = row.get('2-Normallized Name', '') or row.get('1-Name En', '')
        if name_en:
            en_result = self.tokenize_text(name_en)
            combined_result.tokens.update(en_result.tokens)
            combined_result.brand = combined_result.brand or en_result.brand
            combined_result.model = combined_result.model or en_result.model
            combined_result.model_number = combined_result.model_number or en_result.model_number
            combined_result.model_suffix = combined_result.model_suffix or en_result.model_suffix
            combined_result.storage_gb = combined_result.storage_gb or en_result.storage_gb
            combined_result.ram_gb = combined_result.ram_gb or en_result.ram_gb
            combined_result.distinctive_tokens.update(en_result.distinctive_tokens or set())
            combined_result.network_type = combined_result.network_type or en_result.network_type

        # Tokenize Snappshop name if available
        snappshop_name = row.get('8-Snappshop Name', '')
        if snappshop_name:
            ss_result = self.tokenize_text(snappshop_name)
            combined_result.tokens.update(ss_result.tokens)
            combined_result.model = combined_result.model or ss_result.model
            combined_result.model_number = combined_result.model_number or ss_result.model_number
            combined_result.model_suffix = combined_result.model_suffix or ss_result.model_suffix
            combined_result.storage_gb = combined_result.storage_gb or ss_result.storage_gb
            combined_result.ram_gb = combined_result.ram_gb or ss_result.ram_gb
            combined_result.distinctive_tokens.update(ss_result.distinctive_tokens or set())
            combined_result.network_type = combined_result.network_type or ss_result.network_type

        # Tokenize Persian name
        name_fa = row.get('2-Name', '')
        if name_fa:
            fa_result = self.tokenize_text(name_fa)
            combined_result.tokens.update(fa_result.tokens)
            combined_result.is_persian = fa_result.is_persian
            combined_result.distinctive_tokens.update(fa_result.distinctive_tokens or set())
            # Also get specs from Persian name if not found
            combined_result.storage_gb = combined_result.storage_gb or fa_result.storage_gb
            combined_result.ram_gb = combined_result.ram_gb or fa_result.ram_gb

        # Add brand from row
        brand = row.get('4-Brand', '').strip()
        if brand and not combined_result.brand:
            combined_result.brand = brand
            combined_result.tokens.add(brand.lower())

        # Add category
        category = row.get('3-Category', '').strip()
        if category:
            combined_result.category = category.lower()

        return combined_result

    def _extract_slug(self, url: str, supplier_key: str = None) -> str:
        """Extract slug from URL"""
        # Remove protocol and domain
        if '://' in url:
            url = url.split('://', 1)[1]
            if '/' in url:
                url = url.split('/', 1)[1]

        # Remove common prefixes based on supplier
        url = url.lstrip('/')

        # Remove query string
        if '?' in url:
            url = url.split('?')[0]

        # Remove common path prefixes
        prefixes_to_remove = [
            'product-single/', 'product/', 'gsp-', 'products/',
            'categories/', 'fa/product/', 'en/product/',
        ]
        for prefix in prefixes_to_remove:
            if url.startswith(prefix):
                url = url[len(prefix):]

        # If starts with product ID, try to get slug after it
        if url and url[0].isdigit():
            parts = url.split('/', 1)
            if len(parts) > 1:
                url = parts[1]

        return url

    def _extract_tokens(self, text: str) -> Set[str]:
        """Extract meaningful tokens from text"""
        tokens = set()

        # Patterns to exclude (RAM/storage indicators)
        # r4, r6, r8, r12, r16 = RAM; g64, g128, g256 = storage
        spec_pattern = re.compile(r'^r\d+$|^g\d+$', re.IGNORECASE)

        # Extract English tokens (letters followed by alphanumeric)
        eng_tokens = re.findall(r'[a-z][a-z0-9.+]*', text)
        for token in eng_tokens:
            if len(token) > 1 and token not in self.noise_tokens:
                # Skip RAM/storage indicators
                if spec_pattern.match(token):
                    continue
                tokens.add(token)

        # Extract Persian tokens (continuous Persian character sequences)
        persian_tokens = re.findall(r'[\u0600-\u06FF]+', text)
        for token in persian_tokens:
            if len(token) > 1 and token not in self.noise_tokens:
                tokens.add(token)

        # Extract model codes (e.g., a54, s24, m52)
        model_codes = re.findall(r'\b([a-z]\d{1,2}[a-z]?)\b', text)
        for code in model_codes:
            # Skip RAM/storage indicators
            if spec_pattern.match(code):
                continue
            if code not in self.noise_tokens:
                tokens.add(code)

        # Extract standalone numbers that might be model identifiers
        numbers = re.findall(r'\b(\d{1,3})\b', text)
        for num in numbers:
            n = int(num)
            # Include if it's a likely model number (not a spec)
            if 2 <= n <= 99 and n not in SPEC_NUMBERS:
                tokens.add(num)

        # Extract year tokens (2020-2030)
        years = re.findall(r'\b(20[2-3]\d)\b', text)
        for year in years:
            tokens.add(year)

        # Extract mm size tokens (e.g., 40mm, 42mm, 44mm, 46mm)
        mm_sizes = re.findall(r'\b(\d{2})[\s-]?mm\b', text, re.IGNORECASE)
        for size in mm_sizes:
            tokens.add(f'{size}mm')

        # Expand token aliases (e.g., "noise" -> also add "anc")
        alias_tokens = set()
        for token in tokens:
            if token in self.token_aliases:
                alias_tokens.add(self.token_aliases[token])
        tokens.update(alias_tokens)

        return tokens

    def _extract_brand(self, text: str) -> Optional[str]:
        """Extract brand from text"""
        # Check known brands
        for alias, brand in self.brand_aliases.items():
            if alias in text:
                return brand

        # Check for product-specific patterns
        if 'iphone' in text or 'airpods' in text or 'ipad' in text:
            return 'Apple'
        if 'galaxy' in text:
            return 'Samsung'

        return None

    def _extract_model(self, text: str) -> Optional[str]:
        """Extract model identifier from text"""
        # Normalize separators to spaces for matching
        normalized = re.sub(r'[-_]+', ' ', text)

        # iPhone patterns
        match = re.search(r'iphone\s*(\d+)\s*(pro|max|plus|mini)?', normalized)
        if match:
            model = f"iphone{match.group(1)}"
            if match.group(2):
                model += match.group(2)
            return model

        # Galaxy S series patterns (S24, S25, S25 Ultra, S25 FE, etc.)
        match = re.search(r'galaxy\s*s\s*(\d+)\s*(ultra|plus|fe)?', normalized)
        if match:
            model = f"galaxys{match.group(1)}"
            if match.group(2):
                model += match.group(2)
            return model

        # Galaxy A series patterns (A07, A36, A55, A05, etc.)
        match = re.search(r'galaxy\s*a\s*(\d+)', normalized)
        if match:
            return f"galaxya{match.group(1)}"

        # Galaxy M series patterns (M52, M33, etc.)
        match = re.search(r'galaxy\s*m\s*(\d+)', normalized)
        if match:
            return f"galaxym{match.group(1)}"

        # Galaxy Z series patterns (Z Fold, Z Flip)
        match = re.search(r'galaxy\s*z\s*(fold|flip)\s*(\d+)?', normalized)
        if match:
            model = f"galaxyz{match.group(1)}"
            if match.group(2):
                model += match.group(2)
            return model

        # Generic Galaxy pattern (fallback)
        match = re.search(r'galaxy\s*([a-z]?\s*\d+[a-z]*)', normalized)
        if match:
            # Remove any whitespace from captured group
            model_part = re.sub(r'\s+', '', match.group(1))
            return f"galaxy{model_part}"

        # Redmi patterns
        match = re.search(r'redmi\s*(note\s*)?(\d+[a-z]*)', normalized)
        if match:
            model = "redmi"
            if match.group(1):
                model += "note"
            model += match.group(2)
            return model

        # Poco patterns
        match = re.search(r'poco\s*([a-z]\d+[a-z]*|\w+)', normalized)
        if match:
            return f"poco{match.group(1)}"

        return None

    def _extract_model_enhanced(self, text: str, brand: str = None) -> Dict:
        """
        Enhanced model extraction using configurable patterns.

        Returns dict with:
        - model: Full model identifier (e.g., "galaxya55", "iphone16pro")
        - number: Model number (e.g., "55", "16")
        - suffix: Model suffix (e.g., "pro", "fe", "s")
        """
        result = {'model': None, 'number': None, 'suffix': None}
        normalized = re.sub(r'[-_]+', ' ', text)

        # Try patterns from MODEL_SERIES_PATTERNS
        for pattern_brand, pattern_name, pattern_regex, format_str in MODEL_SERIES_PATTERNS:
            # Skip if brand is known and doesn't match
            if brand and pattern_brand.lower() != brand.lower():
                # But allow sub-brands (xiaomi includes redmi, poco)
                if not (pattern_brand == 'xiaomi' and brand.lower() in ['redmi', 'poco']):
                    continue

            match = re.search(pattern_regex, normalized, re.IGNORECASE)
            if match:
                groups = [g or '' for g in match.groups()]

                # Build model string
                try:
                    model = format_str.format(*groups).strip()
                    model = re.sub(r'\s+', '', model)  # Remove spaces
                    result['model'] = model
                except (IndexError, KeyError):
                    result['model'] = ''.join(groups)

                # Extract number from groups
                for g in groups:
                    if g and g.isdigit():
                        result['number'] = g
                        break

                # Extract suffix from groups
                suffix_keywords = {'pro', 'max', 'plus', 'mini', 'lite', 'ultra', 'fe', 'se',
                                   's', 'a', 'c', 'active', 'fold', 'flip', 'note', 'nc'}
                for g in groups:
                    if g and g.lower() in suffix_keywords:
                        result['suffix'] = g.lower()
                        break

                return result

        # Fallback to legacy extraction
        legacy_model = self._extract_model(text)
        if legacy_model:
            result['model'] = legacy_model

            # Try to extract number from legacy model
            num_match = re.search(r'(\d+)', legacy_model)
            if num_match:
                result['number'] = num_match.group(1)

        return result

    def _check_secondhand(self, text: str) -> bool:
        """Check if text indicates a second-hand/used product."""
        text_lower = text.lower()
        for indicator in SECONDHAND_INDICATORS:
            if indicator in text_lower:
                return True
        return False

    def _check_accessory(self, text: str) -> bool:
        """
        Check if text indicates an accessory product (case, glass, charger, etc.).

        Returns True if product appears to be an accessory rather than
        the main product (phone, tablet, watch, etc.).
        """
        text_lower = text.lower()

        # Check for accessory indicators
        has_accessory_indicator = False
        for indicator in ACCESSORY_INDICATORS:
            if indicator in text_lower:
                has_accessory_indicator = True
                break

        if not has_accessory_indicator:
            return False

        # If has accessory indicator AND main product indicator,
        # it might be "iPhone 15 case" - the case is an accessory
        # But "iPhone 15 with case" might be a phone bundle
        # So we check if accessory keyword appears in a prominent position

        # Strong accessory indicators that override main product indicators
        strong_accessory = {'گلس', 'محافظ', 'قاب', 'کاور', 'glass', 'case', 'cover',
                          'protector', 'tempered', 'charger', 'شارژر', 'cable', 'کابل'}

        for indicator in strong_accessory:
            if indicator in text_lower:
                # Found strong accessory indicator - this is an accessory
                return True

        return has_accessory_indicator

    def _extract_distinctive_tokens(self, text: str) -> Set[str]:
        """Extract tokens that must match (pro, fe, plus, etc.)."""
        found = set()
        text_lower = text.lower()

        # Normalize text for better matching (add spaces around numbers and hyphens)
        normalized = re.sub(r'(\d+)', r' \1 ', text_lower)
        normalized = re.sub(r'[-_]', ' ', normalized)
        normalized = re.sub(r'\s+', ' ', normalized)

        # Check each distinctive token
        for token in DISTINCTIVE_TOKENS:
            # Use word boundary matching for short tokens
            if len(token) <= 3:
                # Short tokens need word boundaries
                # Check in both original and normalized text
                if re.search(rf'\b{re.escape(token)}\b', text_lower):
                    found.add(token)
                elif re.search(rf'\b{re.escape(token)}\b', normalized):
                    found.add(token)
                # Also check with hyphen/underscore boundaries for URLs
                elif re.search(rf'(?:^|[-_/])({re.escape(token)})(?:$|[-_/])', text_lower):
                    found.add(token)
            else:
                # Longer tokens can match as substrings with boundaries
                if re.search(rf'(?:^|[\s\-_/])({re.escape(token)})(?:$|[\s\-_/])', text_lower):
                    found.add(token)
                elif re.search(rf'(?:^|[\s\-_/])({re.escape(token)})(?:$|[\s\-_/])', normalized):
                    found.add(token)

        # Extract trailing suffix on model codes (a05s -> 's', buds3 -> '3')
        # Pattern: word followed by single digit or 's' at the end
        trailing_matches = re.findall(r'[a-z]+(\d)(?:\s|$|-|_)', text_lower)
        for match in trailing_matches:
            if match in DISTINCTIVE_TOKENS:
                found.add(match)

        # Pattern: model code ending with 's' (a05s, a15s)
        s_suffix_matches = re.findall(r'[a-z]\d+([s])\b', text_lower)
        for match in s_suffix_matches:
            if match in DISTINCTIVE_TOKENS:
                found.add(match)

        # Check for noise canceling indicators (normalize different spellings)
        if 'نویز' in text_lower or 'noise' in text_lower or re.search(r'\banc\b', text_lower):
            found.add('anc')

        # Also extract model numbers that should match
        for num in MODEL_NUMBER_TOKENS:
            # Check as standalone number or attached to letters
            patterns = [
                rf'(?:^|[\s\-_/])({re.escape(num)})(?:$|[\s\-_/])',  # standalone
                rf'[a-z]({re.escape(num)})[s]?\b',  # a55, c61, a05s
            ]
            for pattern in patterns:
                if re.search(pattern, text_lower):
                    found.add(num)
                    break

        return found

    def _detect_category(self, text: str) -> Optional[str]:
        """Detect product category from text."""
        text_lower = text.lower()

        # Count keyword matches for each category
        scores = {}
        for category, keywords in CATEGORY_KEYWORDS.items():
            score = sum(1 for kw in keywords if kw in text_lower)
            if score > 0:
                scores[category] = score

        # Return category with highest score
        if scores:
            return max(scores, key=scores.get)

        return None

    def _extract_network_type(self, text: str) -> Optional[str]:
        """Extract network type (wifi, cellular, 5g, 4g, etc.)."""
        text_lower = text.lower()

        # Priority order: cellular > wifi > 5g > 4g
        if 'cellular' in text_lower or 'سلولار' in text_lower:
            return 'cellular'
        if 'wifi' in text_lower or 'wi-fi' in text_lower or 'وای فای' in text_lower:
            return 'wifi'

        # Check for 5G - with word boundary to avoid false positives
        if re.search(r'\b5g\b', text_lower) or '-5g' in text_lower or '_5g' in text_lower:
            return '5g'

        # Check for 4G/LTE - with word boundary
        if re.search(r'\b4g\b', text_lower) or '-4g' in text_lower or '_4g' in text_lower:
            return '4g'
        if 'lte' in text_lower:
            return '4g'

        return None

    def _extract_specs_enhanced(self, text: str) -> Dict:
        """
        Enhanced spec extraction using configurable patterns.

        Uses RAM_PATTERNS and STORAGE_PATTERNS from constants for
        better cross-supplier compatibility.
        """
        specs = {'storage_gb': None, 'ram_gb': None}

        storage_values = []
        ram_values = []

        # Extract RAM using configured patterns
        for pattern in RAM_PATTERNS:
            matches = re.findall(pattern, text, re.IGNORECASE)
            for m in matches:
                try:
                    val = int(m)
                    if val in VALID_RAM_SIZES:
                        ram_values.append(val)
                except (ValueError, TypeError):
                    pass

        # Extract storage using configured patterns
        for pattern in STORAGE_PATTERNS:
            matches = re.findall(pattern, text, re.IGNORECASE)
            for m in matches:
                try:
                    val = int(m)
                    if val in VALID_STORAGE_SIZES:
                        storage_values.append(val)
                except (ValueError, TypeError):
                    pass

        # Deduplicate
        storage_values = list(set(storage_values))
        ram_values = list(set(ram_values))

        # Assign storage (prefer larger values)
        if storage_values:
            specs['storage_gb'] = max(storage_values)

        # Assign RAM (prefer common sizes)
        if ram_values:
            for preferred in [8, 12, 6, 4, 16, 3, 2, 1]:
                if preferred in ram_values:
                    specs['ram_gb'] = preferred
                    break
            if specs['ram_gb'] is None:
                specs['ram_gb'] = min(ram_values)

        # Fallback: disambiguate GB values if no explicit RAM found
        if specs['ram_gb'] is None:
            gb_matches = re.findall(r'(\d+)\s*gb', text, re.IGNORECASE)
            gb_values = []
            for m in gb_matches:
                val = int(m)
                if val in VALID_RAM_SIZES or val in VALID_STORAGE_SIZES:
                    gb_values.append(val)
            gb_values = list(set(gb_values))

            if len(gb_values) >= 2:
                # Assume larger is storage, smaller is RAM
                gb_values.sort()
                potential_ram = [v for v in gb_values if v in VALID_RAM_SIZES]
                potential_storage = [v for v in gb_values if v in VALID_STORAGE_SIZES]

                if potential_ram and potential_storage:
                    specs['ram_gb'] = min(potential_ram)
                    specs['storage_gb'] = max(potential_storage)
            elif len(gb_values) == 1:
                val = gb_values[0]
                if val in VALID_STORAGE_SIZES and val >= 32:
                    specs['storage_gb'] = val

        return specs

    def _extract_specs(self, text: str) -> Dict:
        """Extract storage and RAM from text"""
        specs = {'storage_gb': None, 'ram_gb': None}

        # Find all storage values (GB format)
        storage_patterns = [
            r'(\d+)\s*gb',           # 256gb, 256 gb
            r'(\d+)-gb',             # 256-gb (URL format)
            r'(\d+)g\b',             # 256G (product name format)
            r'(\d+)\s*گیگابایت',    # Persian
            r'(\d+)\s*گیگ',          # Persian short
            r'ظرفیت[_\-\s]*(\d+)',  # ظرفیت 256
        ]

        # Find RAM values explicitly (R8, R12, ram-8gb patterns)
        ram_patterns = [
            r'\br(\d+)\b',           # R8, R12 (product name format)
            r'ram[_\-\s]*(\d+)',     # ram-8gb, ram 8gb
            r'رم[_\-\s]*(\d+)',      # Persian RAM
        ]

        storage_values = []
        ram_values = []

        # Extract storage
        for pattern in storage_patterns:
            matches = re.findall(pattern, text, re.IGNORECASE)
            for m in matches:
                val = int(m)
                if val in {32, 64, 128, 256, 512, 1024}:
                    storage_values.append(val)

        # Extract RAM explicitly
        for pattern in ram_patterns:
            matches = re.findall(pattern, text, re.IGNORECASE)
            for m in matches:
                val = int(m)
                if val in {1, 2, 3, 4, 6, 8, 12, 16, 18, 24, 32}:
                    ram_values.append(val)

        # Deduplicate
        storage_values = list(set(storage_values))
        ram_values = list(set(ram_values))

        # Assign storage (prefer larger values)
        if storage_values:
            specs['storage_gb'] = max(storage_values)

        # Assign RAM (prefer the value from explicit patterns)
        if ram_values:
            # If multiple, take most common RAM sizes first
            for preferred in [8, 12, 6, 4, 16, 3, 2]:
                if preferred in ram_values:
                    specs['ram_gb'] = preferred
                    break
            if specs['ram_gb'] is None:
                specs['ram_gb'] = min(ram_values)

        # Fallback: if we only found GB values without explicit RAM
        if specs['ram_gb'] is None and specs['storage_gb'] is None:
            # Old logic for simple cases like "128gb 8gb"
            gb_matches = re.findall(r'(\d+)\s*gb', text, re.IGNORECASE)
            gb_values = [int(m) for m in gb_matches if int(m) in {4, 6, 8, 12, 16, 32, 64, 128, 256, 512, 1024}]
            gb_values = list(set(gb_values))

            if len(gb_values) >= 2:
                specs['storage_gb'] = max(gb_values)
                specs['ram_gb'] = min(gb_values)
            elif len(gb_values) == 1:
                val = gb_values[0]
                if val >= 32:
                    specs['storage_gb'] = val

        return specs

    def _create_compound_tokens(self, text: str) -> Set[str]:
        """Create compound tokens from product line words + numbers"""
        compounds = set()
        parts = re.split(r'[-_/\s]+', text)

        for i, part in enumerate(parts):
            if part in self.product_line_words and i + 1 < len(parts):
                next_part = parts[i + 1]
                if next_part.isdigit():
                    compounds.add(part + next_part)
                elif re.match(r'^[a-z]?\d+[a-z]?$', next_part):
                    compounds.add(part + next_part)

        return compounds

    def similarity_score(self, tokens1: Set[str], tokens2: Set[str]) -> float:
        """
        Calculate token similarity score.

        Returns:
            Score between 0 and 1
        """
        if not tokens1 or not tokens2:
            return 0.0

        common = tokens1 & tokens2
        if not common:
            return 0.0

        # Jaccard-like similarity
        return len(common) / max(len(tokens1), len(tokens2))
