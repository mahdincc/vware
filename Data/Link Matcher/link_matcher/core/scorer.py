"""
Scorer - Calculate match scores between products

Implements a multi-gate scoring system:
1. Brand gate (must match)
2. Category gate (should match)
3. Token overlap scoring
4. Spec matching (storage, RAM)
5. Model code matching
"""

from typing import Dict, List, Optional, Tuple
from dataclasses import dataclass, field

from .tokenizer import Tokenizer, TokenResult


@dataclass
class ScoringConfig:
    """Configuration for scoring weights and thresholds"""
    # Weights
    token_overlap_weight: float = 50.0
    model_match_weight: float = 25.0
    storage_match_weight: float = 15.0
    ram_match_weight: float = 10.0
    brand_match_weight: float = 10.0

    # Penalties
    storage_mismatch_penalty: float = -100.0  # Hard reject
    ram_mismatch_penalty: float = -100.0  # Hard reject
    brand_mismatch_penalty: float = -50.0  # Strong penalty

    # Thresholds
    min_token_overlap: int = 2
    min_score_for_match: float = 35.0
    high_confidence_threshold: float = 60.0
    very_high_confidence_threshold: float = 80.0
    min_score_for_high: float = 60.0
    min_score_for_medium: float = 40.0
    min_score_for_low: float = 20.0

    # Boosts
    exact_model_boost: float = 20.0
    high_overlap_boost: float = 10.0  # When >80% token overlap
    multi_supplier_boost: float = 1.2  # Boost when 3+ suppliers agree
    min_suppliers_for_boost: int = 3


@dataclass
class ScoreResult:
    """Result of scoring a candidate"""
    score: float = 0.0
    confidence: str = 'NONE'  # NONE, LOW, MEDIUM, HIGH, VERY_HIGH
    reasons: List[str] = field(default_factory=list)
    passed_gates: bool = True
    gate_failures: List[str] = field(default_factory=list)


class ProductScorer:
    """
    Score candidate URLs against a product row.

    Uses a multi-gate approach:
    1. Gates (must pass): brand match, category check
    2. Scoring: token overlap, spec matching, model match
    3. Boosts: high overlap, exact model
    """

    def __init__(self, config: ScoringConfig = None):
        self.config = config or ScoringConfig()
        self.tokenizer = Tokenizer()

    def score(
        self,
        row_tokens: TokenResult,
        candidate_tokens: TokenResult
    ) -> ScoreResult:
        """
        Score a candidate against row tokens.

        Args:
            row_tokens: Tokens from CSV row
            candidate_tokens: Tokens from candidate URL

        Returns:
            ScoreResult with score and confidence
        """
        result = ScoreResult()

        # Gate 1: Brand check
        if not self._check_brand_gate(row_tokens, candidate_tokens, result):
            return result

        # Gate 2: Category check (soft gate - penalizes but doesn't reject)
        self._check_category_gate(row_tokens, candidate_tokens, result)

        # Scoring: Token overlap
        self._score_token_overlap(row_tokens, candidate_tokens, result)

        # Scoring: Spec matching
        self._score_specs(row_tokens, candidate_tokens, result)

        # Scoring: Model matching
        self._score_model(row_tokens, candidate_tokens, result)

        # Apply boosts
        self._apply_boosts(row_tokens, candidate_tokens, result)

        # Determine confidence
        self._set_confidence(result)

        return result

    def score_url(
        self,
        row: Dict,
        candidate_url: str,
        supplier_key: str = None
    ) -> ScoreResult:
        """
        Score a candidate URL against a CSV row.

        Convenience method that handles tokenization.
        """
        row_tokens = self.tokenizer.tokenize_row(row)
        candidate_tokens = self.tokenizer.tokenize_url(candidate_url, supplier_key)

        return self.score(row_tokens, candidate_tokens)

    def _check_brand_gate(
        self,
        row_tokens: TokenResult,
        candidate_tokens: TokenResult,
        result: ScoreResult
    ) -> bool:
        """
        Check brand gate.

        Returns False if brands are incompatible.
        """
        row_brand = row_tokens.brand
        cand_brand = candidate_tokens.brand

        if not row_brand or not cand_brand:
            # Can't verify brand - pass gate but no bonus
            return True

        if row_brand.lower() == cand_brand.lower():
            # Brand matches - bonus
            result.score += self.config.brand_match_weight
            result.reasons.append(f'brand_match:{row_brand}')
            return True

        # Brand mismatch - can still pass if it's a sub-brand match
        sub_brands = {
            'xiaomi': ['redmi', 'poco'],
            'anker': ['soundcore'],
        }

        for parent, subs in sub_brands.items():
            if row_brand.lower() == parent and cand_brand.lower() in subs:
                return True
            if cand_brand.lower() == parent and row_brand.lower() in subs:
                return True

        # Hard brand mismatch
        result.passed_gates = False
        result.gate_failures.append(f'brand_mismatch:{row_brand}!={cand_brand}')
        result.score += self.config.brand_mismatch_penalty
        return False

    def _check_category_gate(
        self,
        row_tokens: TokenResult,
        candidate_tokens: TokenResult,
        result: ScoreResult
    ) -> None:
        """
        Check category compatibility (soft gate).
        """
        # This is a soft gate - we don't reject, just note mismatches
        row_cat = row_tokens.category
        if not row_cat:
            return

        # Check if candidate tokens suggest wrong category
        candidate_text = ' '.join(candidate_tokens.tokens)

        wrong_category_hints = {
            'mobile': ['کاور', 'case', 'cover', 'glass', 'charger', 'cable'],
            'tablet': ['گوشی', 'mobile', 'phone'],
            'watch': ['گوشی', 'mobile', 'tablet'],
        }

        if row_cat.lower() in wrong_category_hints:
            for hint in wrong_category_hints[row_cat.lower()]:
                if hint in candidate_text:
                    result.reasons.append(f'category_warning:{hint}')

    def _score_token_overlap(
        self,
        row_tokens: TokenResult,
        candidate_tokens: TokenResult,
        result: ScoreResult
    ) -> None:
        """Score based on token overlap"""
        row_set = row_tokens.tokens
        cand_set = candidate_tokens.tokens

        if not row_set or not cand_set:
            return

        common = row_set & cand_set
        common_count = len(common)

        if common_count < self.config.min_token_overlap:
            result.reasons.append(f'low_overlap:{common_count}')
            return

        # Calculate overlap ratio
        overlap_ratio = common_count / max(len(row_set), len(cand_set))
        token_score = overlap_ratio * self.config.token_overlap_weight

        result.score += token_score
        result.reasons.append(f'tokens:{common_count}/{len(row_set)}({overlap_ratio:.0%})')

        # Distinctive tokens that must match if present in query
        # Missing these is a strong signal of wrong product
        distinctive_tokens = {'fe', 'ultra', 'classic', 'pro', 'max', 'plus', 'mini',
                             'lite', 'note', 'fold', 'flip', 'se', 'edge', 'active'}

        query_distinctive = row_set & distinctive_tokens
        if query_distinctive:
            candidate_distinctive = cand_set & distinctive_tokens
            missing = query_distinctive - candidate_distinctive
            if missing:
                # Penalty for missing distinctive tokens
                penalty = -20.0 * len(missing)
                result.score += penalty
                result.reasons.append(f'missing_distinctive:{missing}')

        # Year tokens must match if present
        year_tokens = {'2020', '2021', '2022', '2023', '2024', '2025', '2026'}
        query_years = row_set & year_tokens
        if query_years:
            candidate_years = cand_set & year_tokens
            if query_years != candidate_years:
                # Year mismatch - strong penalty
                result.score += self.config.storage_mismatch_penalty  # -100
                result.reasons.append(f'year_mismatch:{query_years}vs{candidate_years}')
                result.passed_gates = False
                result.gate_failures.append('year_mismatch')

        # Size tokens (mm) must match if present
        size_tokens = {'40mm', '41mm', '42mm', '43mm', '44mm', '45mm', '46mm', '47mm', '49mm'}
        query_sizes = row_set & size_tokens
        if query_sizes:
            candidate_sizes = cand_set & size_tokens
            if query_sizes != candidate_sizes:
                # Size mismatch - strong penalty
                result.score += self.config.storage_mismatch_penalty  # -100
                result.reasons.append(f'size_mismatch:{query_sizes}vs{candidate_sizes}')
                result.passed_gates = False
                result.gate_failures.append('size_mismatch')

    def _score_specs(
        self,
        row_tokens: TokenResult,
        candidate_tokens: TokenResult,
        result: ScoreResult
    ) -> None:
        """Score based on spec matching (storage, RAM)"""
        # Storage matching
        if row_tokens.storage_gb and candidate_tokens.storage_gb:
            if row_tokens.storage_gb == candidate_tokens.storage_gb:
                result.score += self.config.storage_match_weight
                result.reasons.append(f'storage_match:{row_tokens.storage_gb}GB')
            else:
                result.score += self.config.storage_mismatch_penalty
                result.reasons.append(
                    f'storage_conflict:{row_tokens.storage_gb}vs{candidate_tokens.storage_gb}'
                )
                result.passed_gates = False
                result.gate_failures.append('storage_mismatch')

        # RAM matching
        if row_tokens.ram_gb and candidate_tokens.ram_gb:
            if row_tokens.ram_gb == candidate_tokens.ram_gb:
                result.score += self.config.ram_match_weight
                result.reasons.append(f'ram_match:{row_tokens.ram_gb}GB')
            else:
                result.score += self.config.ram_mismatch_penalty
                result.reasons.append(
                    f'ram_conflict:{row_tokens.ram_gb}vs{candidate_tokens.ram_gb}'
                )
                result.passed_gates = False
                result.gate_failures.append('ram_mismatch')

    def _score_model(
        self,
        row_tokens: TokenResult,
        candidate_tokens: TokenResult,
        result: ScoreResult
    ) -> None:
        """Score based on model matching"""
        row_model = row_tokens.model
        cand_model = candidate_tokens.model

        if not row_model or not cand_model:
            return

        if row_model == cand_model:
            result.score += self.config.model_match_weight
            result.reasons.append(f'model_match:{row_model}')

    def _apply_boosts(
        self,
        row_tokens: TokenResult,
        candidate_tokens: TokenResult,
        result: ScoreResult
    ) -> None:
        """Apply scoring boosts"""
        # High overlap boost
        if row_tokens.tokens and candidate_tokens.tokens:
            common = row_tokens.tokens & candidate_tokens.tokens
            overlap_ratio = len(common) / max(len(row_tokens.tokens), len(candidate_tokens.tokens))
            if overlap_ratio >= 0.8:
                result.score += self.config.high_overlap_boost
                result.reasons.append('high_overlap_boost')

        # Exact model boost
        if row_tokens.model and row_tokens.model == candidate_tokens.model:
            result.score += self.config.exact_model_boost
            result.reasons.append('exact_model_boost')

    def _set_confidence(self, result: ScoreResult) -> None:
        """Set confidence level based on score"""
        if not result.passed_gates:
            result.confidence = 'NONE'
        elif result.score >= self.config.very_high_confidence_threshold:
            result.confidence = 'VERY_HIGH'
        elif result.score >= self.config.high_confidence_threshold:
            result.confidence = 'HIGH'
        elif result.score >= self.config.min_score_for_match:
            result.confidence = 'MEDIUM'
        elif result.score > 0:
            result.confidence = 'LOW'
        else:
            result.confidence = 'NONE'
