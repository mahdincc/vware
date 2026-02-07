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
)
from ..utils.persian import normalize_persian, is_persian


@dataclass
class TokenResult:
    """Result of tokenization"""
    tokens: Set[str]
    brand: Optional[str] = None
    model: Optional[str] = None
    storage_gb: Optional[int] = None
    ram_gb: Optional[int] = None
    category: Optional[str] = None
    is_persian: bool = False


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

        except Exception:
            # Fall back to constants
            self.noise_tokens = NOISE_TOKENS
            self.brand_aliases = BRAND_ALIASES
            self.product_line_words = PRODUCT_LINE_WORDS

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
        result = TokenResult(tokens=set())
        text_lower = normalize_persian(text.lower())

        # Check if Persian
        result.is_persian = is_persian(text)

        # Extract tokens
        result.tokens = self._extract_tokens(text_lower)

        # Extract brand
        result.brand = self._extract_brand(text_lower)

        # Extract model
        result.model = self._extract_model(text_lower)

        # Extract specs
        specs = self._extract_specs(text_lower)
        result.storage_gb = specs.get('storage_gb')
        result.ram_gb = specs.get('ram_gb')

        # Add compound tokens
        result.tokens.update(self._create_compound_tokens(text_lower))

        return result

    def tokenize_row(self, row: Dict) -> TokenResult:
        """
        Tokenize a CSV row using multiple fields.

        Combines tokens from:
        - 1-Name En (English name)
        - 2-Name (Persian name)
        - 4-Brand
        - 3-Category
        """
        combined_result = TokenResult(tokens=set())

        # Tokenize English name
        name_en = row.get('1-Name En', '')
        if name_en:
            en_result = self.tokenize_text(name_en)
            combined_result.tokens.update(en_result.tokens)
            combined_result.brand = combined_result.brand or en_result.brand
            combined_result.model = combined_result.model or en_result.model
            combined_result.storage_gb = combined_result.storage_gb or en_result.storage_gb
            combined_result.ram_gb = combined_result.ram_gb or en_result.ram_gb

        # Tokenize Persian name
        name_fa = row.get('2-Name', '')
        if name_fa:
            fa_result = self.tokenize_text(name_fa)
            combined_result.tokens.update(fa_result.tokens)
            combined_result.is_persian = fa_result.is_persian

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

        # Extract English tokens (letters followed by alphanumeric)
        eng_tokens = re.findall(r'[a-z][a-z0-9.+]*', text)
        for token in eng_tokens:
            if len(token) > 1 and token not in self.noise_tokens:
                tokens.add(token)

        # Extract model codes (e.g., a54, s24, m52)
        model_codes = re.findall(r'\b([a-z]\d{1,2}[a-z]?)\b', text)
        for code in model_codes:
            if code not in self.noise_tokens:
                tokens.add(code)

        # Extract standalone numbers that might be model identifiers
        numbers = re.findall(r'\b(\d{1,3})\b', text)
        for num in numbers:
            n = int(num)
            # Include if it's a likely model number (not a spec)
            if 2 <= n <= 99 and n not in SPEC_NUMBERS:
                tokens.add(num)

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
        # iPhone patterns
        match = re.search(r'iphone\s*(\d+)\s*(pro|max|plus|mini)?', text)
        if match:
            model = f"iphone{match.group(1)}"
            if match.group(2):
                model += match.group(2)
            return model

        # Galaxy patterns
        match = re.search(r'galaxy\s*([a-z]?\d+[a-z]*)', text)
        if match:
            return f"galaxy{match.group(1)}"

        # Redmi patterns
        match = re.search(r'redmi\s*(note\s*)?(\d+[a-z]*)', text)
        if match:
            model = "redmi"
            if match.group(1):
                model += "note"
            model += match.group(2)
            return model

        # Poco patterns
        match = re.search(r'poco\s*([a-z]\d+[a-z]*|\w+)', text)
        if match:
            return f"poco{match.group(1)}"

        return None

    def _extract_specs(self, text: str) -> Dict:
        """Extract storage and RAM from text"""
        specs = {'storage_gb': None, 'ram_gb': None}

        # Find all GB values
        gb_patterns = [
            r'(\d+)\s*gb',
            r'(\d+)\s*گیگابایت',
            r'(\d+)\s*گیگ',
            r'ظرفیت[_\-\s]*(\d+)',
            r'رم[_\-\s]*(\d+)',
        ]

        gb_values = []
        for pattern in gb_patterns:
            matches = re.findall(pattern, text)
            for m in matches:
                val = int(m)
                if val in {4, 6, 8, 12, 16, 32, 64, 128, 256, 512, 1024}:
                    gb_values.append(val)

        # Deduplicate
        gb_values = list(set(gb_values))

        # Assign based on heuristics
        if len(gb_values) >= 2:
            specs['storage_gb'] = max(gb_values)
            specs['ram_gb'] = min(gb_values)
        elif len(gb_values) == 1:
            val = gb_values[0]
            if val >= 32:
                specs['storage_gb'] = val
            elif val <= 16:
                # Could be RAM or storage for small devices
                # Leave ambiguous
                pass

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
