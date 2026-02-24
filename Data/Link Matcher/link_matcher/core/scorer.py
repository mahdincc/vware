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
from ..utils.constants import (
    CATEGORY_INCOMPATIBLE,
    NETWORK_INCOMPATIBLE,
    DISTINCTIVE_TOKENS,
    ACCESSORY_INDICATORS,
)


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
    distinctive_token_penalty: float = -50.0  # Missing pro/fe/plus etc.
    model_number_mismatch_penalty: float = -100.0  # C61 vs C75
    category_mismatch_penalty: float = -100.0  # Mobile vs Tablet
    network_mismatch_penalty: float = -100.0  # WiFi vs Cellular
    secondhand_penalty: float = -100.0  # Used/refurbished products
    accessory_mismatch_penalty: float = -100.0  # Phone matched to phone case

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
    model_number_match_boost: float = 15.0  # Model number exact match
    distinctive_token_match_boost: float = 10.0  # All distinctive tokens match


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

        # Gate 0: Second-hand check (hard reject)
        if not self._check_secondhand_gate(candidate_tokens, result):
            return result

        # Gate 0.5: Accessory mismatch check (phone vs phone case)
        if not self._check_accessory_gate(row_tokens, candidate_tokens, result):
            return result

        # Gate 1: Brand check
        if not self._check_brand_gate(row_tokens, candidate_tokens, result):
            return result

        # Gate 2: Category compatibility check (hard gate)
        if not self._check_category_compatibility_gate(row_tokens, candidate_tokens, result):
            return result

        # Gate 3: Model number check (hard gate)
        if not self._check_model_number_gate(row_tokens, candidate_tokens, result):
            return result

        # Gate 4: Network type check (hard gate for tablets/watches)
        if not self._check_network_gate(row_tokens, candidate_tokens, result):
            return result

        # Gate 5: Category hints check (soft gate - penalizes but doesn't reject)
        self._check_category_gate(row_tokens, candidate_tokens, result)

        # Scoring: Token overlap
        self._score_token_overlap(row_tokens, candidate_tokens, result)

        # Scoring: Spec matching
        self._score_specs(row_tokens, candidate_tokens, result)

        # Scoring: Model matching
        self._score_model(row_tokens, candidate_tokens, result)

        # Scoring: Distinctive tokens
        self._score_distinctive_tokens(row_tokens, candidate_tokens, result)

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

    def _check_secondhand_gate(
        self,
        candidate_tokens: TokenResult,
        result: ScoreResult
    ) -> bool:
        """
        Check if candidate is a second-hand/used product.

        Returns False if candidate appears to be used/refurbished.
        """
        if candidate_tokens.is_secondhand:
            result.passed_gates = False
            result.gate_failures.append('secondhand_product')
            result.score += self.config.secondhand_penalty
            return False
        return True

    def _check_accessory_gate(
        self,
        row_tokens: TokenResult,
        candidate_tokens: TokenResult,
        result: ScoreResult
    ) -> bool:
        """
        Check if candidate is an accessory when source is a main product.

        Prevents matching phones to phone cases, screen protectors, etc.
        Returns False if source is NOT an accessory but candidate IS an accessory.
        """
        # If source is an accessory, allow accessory matches
        if row_tokens.is_accessory:
            return True

        # If candidate is an accessory but source is NOT, reject
        if candidate_tokens.is_accessory:
            result.passed_gates = False
            result.gate_failures.append('accessory_mismatch:source_not_accessory')
            result.score += self.config.accessory_mismatch_penalty
            return False

        return True

    def _check_category_compatibility_gate(
        self,
        row_tokens: TokenResult,
        candidate_tokens: TokenResult,
        result: ScoreResult
    ) -> bool:
        """
        Check category compatibility (hard gate).

        Returns False if categories are incompatible (e.g., mobile vs tablet).
        """
        row_cat = row_tokens.category or row_tokens.detected_category
        cand_cat = candidate_tokens.detected_category

        if not row_cat or not cand_cat:
            return True  # Can't verify - pass gate

        row_cat_lower = row_cat.lower()
        cand_cat_lower = cand_cat.lower()

        # Check incompatibility matrix
        if row_cat_lower in CATEGORY_INCOMPATIBLE:
            if cand_cat_lower in CATEGORY_INCOMPATIBLE[row_cat_lower]:
                result.passed_gates = False
                result.gate_failures.append(f'category_incompatible:{row_cat}!={cand_cat}')
                result.score += self.config.category_mismatch_penalty
                return False

        return True

    def _check_model_number_gate(
        self,
        row_tokens: TokenResult,
        candidate_tokens: TokenResult,
        result: ScoreResult
    ) -> bool:
        """
        Check if model numbers match (hard gate).

        If row has explicit model number (e.g., C61, Note 50), candidate must match.
        Returns False if model numbers are different.

        Model numbers must match exactly - no tolerance for differences.
        Examples of rejections: 61 vs 67, 13 vs 14, 50 vs 51
        """
        row_num = row_tokens.model_number
        cand_num = candidate_tokens.model_number

        if not row_num or not cand_num:
            return True  # Can't verify - pass gate

        # Model numbers must match exactly
        if row_num != cand_num:
            result.passed_gates = False
            result.gate_failures.append(f'model_number_mismatch:{row_num}!={cand_num}')
            result.score += self.config.model_number_mismatch_penalty
            return False

        # Model numbers match - add boost
        result.score += self.config.model_number_match_boost
        result.reasons.append(f'model_number_match:{row_num}')
        return True

    def _check_network_gate(
        self,
        row_tokens: TokenResult,
        candidate_tokens: TokenResult,
        result: ScoreResult
    ) -> bool:
        """
        Check network type compatibility (hard gate).

        WiFi-only products cannot match cellular and vice versa.
        4G products cannot match 5G and vice versa.
        """
        row_net = row_tokens.network_type
        cand_net = candidate_tokens.network_type

        if not row_net or not cand_net:
            return True  # Can't verify - pass gate

        # Check incompatibility
        if row_net in NETWORK_INCOMPATIBLE:
            if cand_net in NETWORK_INCOMPATIBLE[row_net]:
                result.passed_gates = False
                result.gate_failures.append(f'network_mismatch:{row_net}!={cand_net}')
                result.score += self.config.network_mismatch_penalty
                return False

        # Also check 4G vs 5G mismatch (important for phones)
        if row_net == '4g' and cand_net == '5g':
            result.passed_gates = False
            result.gate_failures.append(f'network_mismatch:4g!=5g')
            result.score += self.config.network_mismatch_penalty
            return False
        if row_net == '5g' and cand_net == '4g':
            result.passed_gates = False
            result.gate_failures.append(f'network_mismatch:5g!=4g')
            result.score += self.config.network_mismatch_penalty
            return False

        return True

    def _score_distinctive_tokens(
        self,
        row_tokens: TokenResult,
        candidate_tokens: TokenResult,
        result: ScoreResult
    ) -> None:
        """
        Score based on distinctive token matching.

        Distinctive tokens (pro, fe, plus, etc.) should match between
        row and candidate. Missing distinctive tokens is a strong
        signal of wrong product.
        """
        row_distinctive = row_tokens.distinctive_tokens or set()
        cand_distinctive = candidate_tokens.distinctive_tokens or set()

        if not row_distinctive:
            return  # No distinctive tokens to check

        # Find missing and extra distinctive tokens
        missing = row_distinctive - cand_distinctive
        extra = cand_distinctive - row_distinctive

        if missing:
            # Penalty for each missing distinctive token
            penalty = self.config.distinctive_token_penalty * len(missing)
            result.score += penalty
            result.reasons.append(f'missing_distinctive:{missing}')

            # If important suffix is missing, it's a hard fail
            important_suffixes = {'pro', 'fe', 'plus', 'ultra', 'max', 's'}
            if missing & important_suffixes:
                result.passed_gates = False
                result.gate_failures.append(f'missing_suffix:{missing & important_suffixes}')

        if extra:
            # Candidate has extra distinctive tokens not in row
            # This is also problematic (e.g., row is "AirPods 3", candidate is "AirPods 3 Pro")
            important_extras = extra & {'pro', 'max', 'ultra', 'plus', 'fe', 'lite', 'mini', 'nc', 'anc', 'active'}
            if important_extras:
                # Hard fail for important extras like pro, max, ultra
                result.passed_gates = False
                result.gate_failures.append(f'extra_suffix:{important_extras}')
                penalty = self.config.distinctive_token_penalty * len(important_extras)
            else:
                penalty = self.config.distinctive_token_penalty * len(extra) * 0.5  # Lighter penalty
            result.score += penalty
            result.reasons.append(f'extra_distinctive:{extra}')

        # If all distinctive tokens match, add boost
        if not missing and not extra and row_distinctive:
            result.score += self.config.distinctive_token_match_boost
            result.reasons.append('distinctive_match')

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

        # NOTE: Distinctive token scoring moved to _score_distinctive_tokens()
        # which uses enhanced extraction from TokenResult.distinctive_tokens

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
