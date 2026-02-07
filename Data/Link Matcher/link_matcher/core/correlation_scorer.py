"""
Correlation Scorer - Score candidates using cross-supplier correlation

Scores candidate URLs based on how well they match the tokens and specs
extracted from existing matched links for the same SnappShop product.
"""

import re
from typing import Dict, List, Set, Optional, Tuple
from dataclasses import dataclass, field
from urllib.parse import unquote

from .cross_supplier import CrossSupplierData, CrossSupplierIndex


@dataclass
class CorrelationResult:
    """Result of cross-supplier correlation matching"""
    match: Optional[str] = None  # Best matching URL
    score: float = 0.0
    confidence: str = 'NONE'  # NONE, LOW, MEDIUM, HIGH, VERY_HIGH
    reasons: List[str] = field(default_factory=list)
    method: str = 'cross_supplier_correlation'
    conflict: Optional[str] = None  # Conflicting URL if any
    token_overlap: int = 0
    token_total: int = 0


@dataclass
class ScoringConfig:
    """Configuration for correlation scoring weights"""
    token_overlap_weight: float = 50.0  # Max score for token overlap
    storage_match_weight: float = 20.0
    ram_match_weight: float = 15.0
    brand_match_weight: float = 10.0
    multi_supplier_boost: float = 1.2  # Boost when 3+ suppliers agree
    min_suppliers_for_boost: int = 3
    min_score_for_high: float = 60.0
    min_score_for_medium: float = 40.0
    min_score_for_low: float = 20.0
    storage_mismatch_penalty: float = -100.0  # Hard reject
    ram_mismatch_penalty: float = -100.0  # Hard reject


class CorrelationScorer:
    """
    Score candidate URLs using cross-supplier correlation.

    Uses tokens and specs from existing matched links to evaluate
    how well a candidate URL matches the expected product.
    """

    # Noise tokens to exclude from scoring
    NOISE_TOKENS = {
        'gb', 'tb', 'ram', 'dual', 'sim', 'mobile', 'phone', 'stock',
        'html', 'edition', 'version', 'original', 'wireless', 'bluetooth',
        'product', 'capacity', 'model', 'gen', 'generation', 'inch',
        'active', 'with', 'wifi', 'of', 'ch', 'lp', 'and', 'phones',
        'com', 'ir', 'net', 'www', 'https', 'http', 'single',
    }

    # Product line words for compound tokens
    PRODUCT_LINE_WORDS = {
        'iphone', 'ipad', 'airpods', 'airpod', 'watch', 'note', 'tab', 'buds',
        'band', 'gt', 'gts', 'gtr', 'series', 'galaxy', 'redmi', 'poco',
    }

    def __init__(self, config: ScoringConfig = None):
        self.config = config or ScoringConfig()

    def score_candidate(
        self,
        candidate_url: str,
        cross_data: CrossSupplierData,
        supplier_key: str
    ) -> CorrelationResult:
        """
        Score a candidate URL against cross-supplier data.

        Args:
            candidate_url: URL to evaluate
            cross_data: Cross-supplier data for this SnappShop product
            supplier_key: Target supplier key (for URL parsing)

        Returns:
            CorrelationResult with score and reasoning
        """
        result = CorrelationResult()
        score = 0.0
        reasons = []

        # Extract tokens from candidate URL
        candidate_slug = self._extract_slug(candidate_url, supplier_key)
        candidate_tokens = self._tokenize_slug(candidate_slug)
        candidate_specs = self._extract_specs_from_slug(candidate_slug)

        # Get cross-supplier tokens (existing matched links)
        existing_tokens = cross_data.tokens

        # 1. Token overlap scoring
        common_tokens = existing_tokens & candidate_tokens
        result.token_overlap = len(common_tokens)
        result.token_total = len(existing_tokens)

        if existing_tokens:
            token_ratio = len(common_tokens) / len(existing_tokens)
            token_score = token_ratio * self.config.token_overlap_weight
            score += token_score
            reasons.append(f"tokens={len(common_tokens)}/{len(existing_tokens)}({token_ratio:.0%})")

            # Bonus for high overlap
            if token_ratio >= 0.8:
                score += 10
                reasons.append("high_overlap_bonus")

        # 2. Storage matching
        if cross_data.storage_gb and candidate_specs.get('storage_gb'):
            if cross_data.storage_gb == candidate_specs['storage_gb']:
                score += self.config.storage_match_weight
                reasons.append(f"storage_match({cross_data.storage_gb}GB)")
            else:
                score += self.config.storage_mismatch_penalty
                reasons.append(f"storage_conflict({cross_data.storage_gb}vs{candidate_specs['storage_gb']})")

        # 3. RAM matching
        if cross_data.ram_gb and candidate_specs.get('ram_gb'):
            if cross_data.ram_gb == candidate_specs['ram_gb']:
                score += self.config.ram_match_weight
                reasons.append(f"ram_match({cross_data.ram_gb}GB)")
            else:
                score += self.config.ram_mismatch_penalty
                reasons.append(f"ram_conflict({cross_data.ram_gb}vs{candidate_specs['ram_gb']})")

        # 4. Brand matching (from slug)
        candidate_brand = self._extract_brand_from_slug(candidate_slug)
        if cross_data.brand and candidate_brand:
            if cross_data.brand.lower() == candidate_brand.lower():
                score += self.config.brand_match_weight
                reasons.append("brand_match")
            elif cross_data.brand.lower() not in candidate_slug.lower():
                # Brand not found in URL - mild penalty
                score -= 5
                reasons.append("brand_not_in_url")

        # 5. Multi-supplier confidence boost
        if cross_data.supplier_count >= self.config.min_suppliers_for_boost:
            score *= self.config.multi_supplier_boost
            reasons.append(f"multi_supplier_boost({cross_data.supplier_count})")

        # Determine confidence level
        if score >= self.config.min_score_for_high:
            confidence = 'HIGH'
        elif score >= self.config.min_score_for_medium:
            confidence = 'MEDIUM'
        elif score >= self.config.min_score_for_low:
            confidence = 'LOW'
        else:
            confidence = 'NONE'

        result.score = score
        result.confidence = confidence
        result.reasons = reasons
        result.match = candidate_url if score > 0 else None

        return result

    def find_best_match(
        self,
        candidate_urls: List[str],
        cross_data: CrossSupplierData,
        supplier_key: str,
        min_score: float = 0
    ) -> CorrelationResult:
        """
        Find the best matching URL from a list of candidates.

        Args:
            candidate_urls: List of candidate URLs to evaluate
            cross_data: Cross-supplier data for this SnappShop product
            supplier_key: Target supplier key
            min_score: Minimum score to consider a match

        Returns:
            CorrelationResult for the best match
        """
        best_result = CorrelationResult()
        best_score = min_score

        for url in candidate_urls:
            result = self.score_candidate(url, cross_data, supplier_key)

            if result.score > best_score:
                best_score = result.score
                best_result = result

        return best_result

    def _extract_slug(self, url: str, supplier_key: str) -> str:
        """Extract slug from URL"""
        url = unquote(url)

        # Remove common prefixes
        prefixes = [
            f'https://www.{supplier_key}',
            f'https://{supplier_key}',
            f'http://www.{supplier_key}',
            f'http://{supplier_key}',
        ]

        for prefix in prefixes:
            if url.startswith(prefix):
                path = url[len(prefix):]
                if path.startswith('.com') or path.startswith('.ir'):
                    path = path.split('/', 1)[-1] if '/' in path else ''
                return path

        # Fallback: extract path
        if '://' in url:
            path = url.split('://', 1)[1]
            if '/' in path:
                path = path.split('/', 1)[1]
            return path

        return url

    def _tokenize_slug(self, slug: str) -> Set[str]:
        """Extract tokens from slug"""
        tokens = set()
        slug_lower = slug.lower()

        # Extract English tokens
        eng_tokens = re.findall(r'[a-z][a-z0-9.+]*', slug_lower)
        for token in eng_tokens:
            if len(token) > 1 and token not in self.NOISE_TOKENS:
                tokens.add(token)

        # Extract model codes (a54, s24, etc.)
        model_codes = re.findall(r'\b([a-z]\d{1,2}[a-z]?)\b', slug_lower)
        tokens.update(model_codes)

        # Create compound tokens
        parts = re.split(r'[-_/\s]+', slug_lower)
        for i, part in enumerate(parts):
            if part in self.PRODUCT_LINE_WORDS and i + 1 < len(parts):
                next_part = parts[i + 1]
                if next_part.isdigit():
                    tokens.add(part + next_part)

        # Extract standalone model numbers
        numbers = re.findall(r'\b(\d{1,3})\b', slug)
        spec_numbers = {6, 8, 12, 16, 32, 64, 128, 256, 512, 1024}
        for num in numbers:
            n = int(num)
            if 2 <= n <= 99 and n not in spec_numbers:
                tokens.add(num)

        return tokens

    def _extract_specs_from_slug(self, slug: str) -> Dict:
        """Extract storage and RAM from slug"""
        specs = {'storage_gb': None, 'ram_gb': None}
        slug_lower = slug.lower()

        # Find GB values
        gb_matches = re.findall(r'(\d+)(?:gb|-gb|گیگابایت)', slug_lower)
        gb_values = [int(m) for m in gb_matches]

        # Persian patterns
        storage_match = re.search(r'ظرفیت[_-]?(\d+)', slug_lower)
        if storage_match:
            val = int(storage_match.group(1))
            if val not in gb_values:
                gb_values.append(val)

        ram_match = re.search(r'رم[_-]?(\d+)', slug_lower)
        if ram_match:
            val = int(ram_match.group(1))
            if val not in gb_values:
                gb_values.append(val)

        # Max/min heuristic
        if len(gb_values) >= 2:
            specs['storage_gb'] = max(gb_values)
            specs['ram_gb'] = min(gb_values)
        elif len(gb_values) == 1 and gb_values[0] >= 32:
            specs['storage_gb'] = gb_values[0]

        return specs

    def _extract_brand_from_slug(self, slug: str) -> Optional[str]:
        """Extract brand from slug"""
        slug_lower = slug.lower()

        # Brand patterns
        brand_patterns = {
            'samsung': 'Samsung', 'apple': 'Apple', 'xiaomi': 'Xiaomi',
            'honor': 'Honor', 'realme': 'Realme', 'nothing': 'Nothing',
            'huawei': 'Huawei', 'nokia': 'Nokia', 'motorola': 'Motorola',
            'poco': 'Xiaomi', 'redmi': 'Xiaomi', 'oppo': 'Oppo',
            'oneplus': 'OnePlus', 'google': 'Google', 'sony': 'Sony',
        }

        for pattern, brand in brand_patterns.items():
            if pattern in slug_lower:
                return brand

        # Product-specific patterns
        if 'iphone' in slug_lower or 'airpods' in slug_lower or 'ipad' in slug_lower:
            return 'Apple'
        if 'galaxy' in slug_lower:
            return 'Samsung'

        return None
