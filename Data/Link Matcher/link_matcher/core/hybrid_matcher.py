"""
Hybrid Matcher - Combines direct matching with cross-supplier correlation

This module provides the main matching interface that uses both:
1. Direct matching (token-based scoring against sitemap products)
2. Cross-supplier correlation (using existing matched links as reference)

The hybrid approach provides:
- Higher accuracy through cross-validation
- Gap filling when direct matching fails
- Conflict detection when methods disagree
"""

import re
from typing import Dict, List, Set, Optional, Tuple, Any
from dataclasses import dataclass, field
from urllib.parse import unquote

from .cross_supplier import CrossSupplierIndex, CrossSupplierData
from .correlation_scorer import CorrelationScorer, CorrelationResult, ScoringConfig


@dataclass
class HybridMatchResult:
    """Result from hybrid matching"""
    match: Optional[str] = None  # Best matching URL
    score: float = 0.0
    confidence: str = 'NONE'  # NONE, LOW, MEDIUM, HIGH, VERY_HIGH
    method: str = 'no_match'  # direct_only, cross_only, direct+cross_agree, cross_override, etc.
    reasons: List[str] = field(default_factory=list)
    conflict: Optional[str] = None  # Conflicting URL if methods disagree
    direct_score: float = 0.0
    cross_score: float = 0.0
    token_overlap: int = 0
    supplier_count: int = 0


@dataclass
class DirectMatchResult:
    """Result from direct matching"""
    match: Optional[str] = None
    score: float = 0.0
    reasons: List[str] = field(default_factory=list)


class HybridMatcher:
    """
    Hybrid matcher combining direct and cross-supplier correlation.

    Strategy:
    1. Try direct matching against sitemap index
    2. If cross-supplier data available, score candidates with correlation
    3. Combine scores for final decision:
       - Both agree → VERY_HIGH confidence
       - Cross-supplier only → HIGH/MEDIUM confidence (gap filling)
       - Direct only → MEDIUM confidence
       - Conflict → Flag for review, prefer higher evidence
    """

    def __init__(
        self,
        cross_index: CrossSupplierIndex,
        supplier_key: str,
        scoring_config: ScoringConfig = None
    ):
        self.cross_index = cross_index
        self.supplier_key = supplier_key
        self.correlation_scorer = CorrelationScorer(scoring_config)

        # Direct matching config
        self.min_direct_score = 36
        self.direct_boost_threshold = 60  # Above this, direct match is strong

    def find_match(
        self,
        row: Dict,
        candidate_urls: List[str],
        direct_matcher_func=None
    ) -> HybridMatchResult:
        """
        Find best match using hybrid approach.

        Args:
            row: CSV row dictionary with product info
            candidate_urls: List of candidate URLs from sitemap
            direct_matcher_func: Optional function for direct matching
                                 (receives row, returns DirectMatchResult)

        Returns:
            HybridMatchResult with match and confidence
        """
        snappshop_id = row.get('6-Snappshop ID', '').strip()
        result = HybridMatchResult()

        # Step 1: Get cross-supplier data (if available)
        cross_data = self.cross_index.get_cross_data(snappshop_id)

        # Step 2: Direct matching (if function provided)
        direct_result = None
        if direct_matcher_func:
            direct_result = direct_matcher_func(row)
            result.direct_score = direct_result.score if direct_result else 0

        # Step 3: Cross-supplier correlation (if data available)
        cross_result = None
        if cross_data and cross_data.tokens:
            cross_result = self.correlation_scorer.find_best_match(
                candidate_urls=candidate_urls,
                cross_data=cross_data,
                supplier_key=self.supplier_key,
                min_score=20  # Lower threshold for cross-matching
            )
            result.cross_score = cross_result.score
            result.token_overlap = cross_result.token_overlap
            result.supplier_count = cross_data.supplier_count

        # Step 4: Decision logic
        return self._make_decision(result, direct_result, cross_result)

    def find_match_cross_only(
        self,
        snappshop_id: str,
        candidate_urls: List[str]
    ) -> HybridMatchResult:
        """
        Find match using only cross-supplier correlation.

        Useful for gap filling when direct matching fails.

        Args:
            snappshop_id: SnappShop product ID
            candidate_urls: List of candidate URLs

        Returns:
            HybridMatchResult
        """
        result = HybridMatchResult()

        cross_data = self.cross_index.get_cross_data(snappshop_id)
        if not cross_data or not cross_data.tokens:
            result.method = 'no_cross_data'
            return result

        cross_result = self.correlation_scorer.find_best_match(
            candidate_urls=candidate_urls,
            cross_data=cross_data,
            supplier_key=self.supplier_key,
            min_score=40  # Higher threshold for cross-only
        )

        if cross_result.match and cross_result.confidence in ('HIGH', 'MEDIUM'):
            result.match = cross_result.match
            result.score = cross_result.score
            result.confidence = cross_result.confidence
            result.method = 'cross_inferred'
            result.reasons = cross_result.reasons
            result.token_overlap = cross_result.token_overlap
            result.supplier_count = cross_data.supplier_count

        return result

    def validate_match(
        self,
        snappshop_id: str,
        proposed_url: str
    ) -> Tuple[bool, str, List[str]]:
        """
        Validate a proposed match against cross-supplier data.

        Args:
            snappshop_id: SnappShop product ID
            proposed_url: URL to validate

        Returns:
            Tuple of (is_valid, confidence, reasons)
        """
        cross_data = self.cross_index.get_cross_data(snappshop_id)

        if not cross_data or not cross_data.tokens:
            return True, 'NO_CROSS_DATA', ['no_cross_supplier_data_to_validate']

        result = self.correlation_scorer.score_candidate(
            candidate_url=proposed_url,
            cross_data=cross_data,
            supplier_key=self.supplier_key
        )

        if result.score < 0:
            # Hard reject (spec mismatch)
            return False, 'CONFLICT', result.reasons

        if result.confidence in ('HIGH', 'MEDIUM'):
            return True, result.confidence, result.reasons

        if result.confidence == 'LOW':
            return True, 'LOW', result.reasons + ['low_correlation_warning']

        return False, 'NONE', result.reasons + ['no_correlation_found']

    def _make_decision(
        self,
        result: HybridMatchResult,
        direct_result: Optional[DirectMatchResult],
        cross_result: Optional[CorrelationResult]
    ) -> HybridMatchResult:
        """
        Make final decision based on direct and cross results.
        """
        has_direct = direct_result and direct_result.match and direct_result.score >= self.min_direct_score
        has_cross = cross_result and cross_result.match and cross_result.confidence in ('HIGH', 'MEDIUM', 'LOW')

        # Case 1: Both methods found a match
        if has_direct and has_cross:
            direct_url = direct_result.match
            cross_url = cross_result.match

            if self._urls_match(direct_url, cross_url):
                # Agreement → VERY HIGH confidence
                result.match = direct_url
                result.score = direct_result.score + cross_result.score
                result.confidence = 'VERY_HIGH'
                result.method = 'direct+cross_agree'
                result.reasons = direct_result.reasons + ['cross_validated'] + cross_result.reasons
            else:
                # Conflict → choose based on evidence
                if cross_result.confidence == 'HIGH' and result.supplier_count >= 3:
                    # Trust cross-supplier (more evidence)
                    result.match = cross_url
                    result.score = cross_result.score
                    result.confidence = 'HIGH'
                    result.method = 'cross_override'
                    result.reasons = cross_result.reasons + [f'overrode_direct:{direct_url[:50]}']
                    result.conflict = direct_url
                else:
                    # Trust direct match
                    result.match = direct_url
                    result.score = direct_result.score
                    result.confidence = 'MEDIUM'
                    result.method = 'direct_preferred'
                    result.reasons = direct_result.reasons + ['cross_conflict_noted']
                    result.conflict = cross_url

        # Case 2: Direct match only
        elif has_direct:
            result.match = direct_result.match
            result.score = direct_result.score
            result.confidence = 'MEDIUM' if direct_result.score >= self.direct_boost_threshold else 'LOW'
            result.method = 'direct_only'
            result.reasons = direct_result.reasons

        # Case 3: Cross-supplier match only (gap filling)
        elif has_cross and cross_result.confidence in ('HIGH', 'MEDIUM'):
            result.match = cross_result.match
            result.score = cross_result.score
            result.confidence = cross_result.confidence
            result.method = 'cross_inferred'
            result.reasons = cross_result.reasons + ['gap_filled']

        # Case 4: No match
        else:
            result.method = 'no_match'

        return result

    def _urls_match(self, url1: str, url2: str) -> bool:
        """Check if two URLs point to the same product (fuzzy match)"""
        if url1 == url2:
            return True

        # Extract and compare slugs
        slug1 = self._extract_slug(url1)
        slug2 = self._extract_slug(url2)

        # Exact slug match
        if slug1 == slug2:
            return True

        # Token overlap check
        tokens1 = set(re.findall(r'[a-z0-9]+', slug1.lower()))
        tokens2 = set(re.findall(r'[a-z0-9]+', slug2.lower()))

        # Remove noise
        noise = {'product', 'com', 'ir', 'www', 'https', 'http'}
        tokens1 -= noise
        tokens2 -= noise

        if not tokens1 or not tokens2:
            return False

        # High overlap = same product
        overlap = len(tokens1 & tokens2) / max(len(tokens1), len(tokens2))
        return overlap >= 0.8

    def _extract_slug(self, url: str) -> str:
        """Extract slug from URL"""
        url = unquote(url)
        if '://' in url:
            path = url.split('://', 1)[1]
            if '/' in path:
                path = path.split('/', 1)[1]
            return path
        return url


class HybridMatcherFactory:
    """Factory for creating HybridMatcher instances"""

    @staticmethod
    def create_for_supplier(
        csv_path: str,
        supplier_key: str,
        scoring_config: ScoringConfig = None
    ) -> HybridMatcher:
        """
        Create a HybridMatcher for a specific supplier.

        Args:
            csv_path: Path to master CSV
            supplier_key: Target supplier key
            scoring_config: Optional scoring configuration

        Returns:
            Configured HybridMatcher instance
        """
        from .cross_supplier import build_cross_supplier_index

        # Build cross-supplier index excluding target supplier
        cross_index = build_cross_supplier_index(
            csv_path=csv_path,
            exclude_supplier=supplier_key
        )

        return HybridMatcher(
            cross_index=cross_index,
            supplier_key=supplier_key,
            scoring_config=scoring_config
        )
