"""
Core modules for Link Matcher
"""

# Phase 0: Cross-Supplier Correlation
from .cross_supplier import CrossSupplierIndex, CrossSupplierData, build_cross_supplier_index
from .correlation_scorer import CorrelationScorer, CorrelationResult, ScoringConfig
from .hybrid_matcher import HybridMatcher, HybridMatchResult, DirectMatchResult

# Phase 1: Modular Architecture
from .tokenizer import Tokenizer, TokenResult
from .scorer import ProductScorer, ScoreResult, ScoringConfig
from .indexer import ProductIndex, ProductEntry, IndexStats
from .matcher import LinkMatcher, MatchResult, MatcherStats, SupplierConfig, MatcherFactory
from .qc import QualityChecker, QCResult, QCIssue
