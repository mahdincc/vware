"""
VWare Link Matcher - Production-Grade Product Matching System

A modular link matching system for matching SnappShop products
to supplier URLs across 23+ Iranian e-commerce suppliers.

Features:
- Cross-supplier correlation (transitive matching)
- Multi-gate scoring system
- Automated sitemap management
- Quality control and reporting
- HTML dashboards with trends
- CLI and automation tools

Phases:
- Phase 0: Cross-supplier correlation
- Phase 1: Modular architecture
- Phase 2: Centralized JSON configuration
- Phase 3: Automated sitemap management
- Phase 4: Quality & reporting dashboards
- Phase 5: CLI & automation
- Phase 6: Integration & documentation
"""

__version__ = "2.0.0"
__author__ = "VWare Team"
__description__ = "Production-grade product matching system for SnappShop"

from .core import (
    # Phase 0: Cross-supplier
    CrossSupplierIndex,
    CrossSupplierData,
    CorrelationScorer,
    CorrelationResult,
    HybridMatcher,
    HybridMatchResult,

    # Phase 1: Modular architecture
    Tokenizer,
    TokenResult,
    ProductScorer,
    ScoreResult,
    ScoringConfig,
    ProductIndex,
    ProductEntry,
    LinkMatcher,
    MatchResult,
    MatcherFactory,
    QualityChecker,
    QCResult,
)

from .suppliers import SupplierConfig, SupplierRegistry
from .sitemap import SitemapLoader, SitemapParser

# Phase 2: Centralized configuration
from .config import ConfigLoader, get_config

# Phase 3: Sitemap management
from .sitemap import (
    SitemapFetcher,
    FetchResult,
    SitemapStandardizer,
    StandardizeResult,
    SitemapScheduler,
    SupplierStatus,
)

# Phase 4: Reporting
from .reports import (
    ReportGenerator,
    ReportSummary,
    SupplierStats,
    DashboardBuilder,
    HistoryTracker,
    RunRecord,
    TrendPoint,
)

# Phase 5: Automation
from .automation import (
    BatchRunner,
    ResultMerger,
    RunResult,
    BatchResult,
    TaskScheduler,
    TaskRunner,
    TaskResult,
)

__all__ = [
    # Version info
    '__version__',
    '__author__',
    '__description__',
    # Core
    'CrossSupplierIndex',
    'CrossSupplierData',
    'CorrelationScorer',
    'CorrelationResult',
    'HybridMatcher',
    'HybridMatchResult',
    'Tokenizer',
    'TokenResult',
    'ProductScorer',
    'ScoreResult',
    'ScoringConfig',
    'ProductIndex',
    'ProductEntry',
    'LinkMatcher',
    'MatchResult',
    'MatcherFactory',
    'QualityChecker',
    'QCResult',
    # Suppliers
    'SupplierConfig',
    'SupplierRegistry',
    # Sitemap
    'SitemapLoader',
    'SitemapParser',
    'SitemapFetcher',
    'FetchResult',
    'SitemapStandardizer',
    'StandardizeResult',
    'SitemapScheduler',
    'SupplierStatus',
    # Config
    'ConfigLoader',
    'get_config',
    # Reports
    'ReportGenerator',
    'ReportSummary',
    'SupplierStats',
    'DashboardBuilder',
    'HistoryTracker',
    'RunRecord',
    'TrendPoint',
    # Automation
    'BatchRunner',
    'ResultMerger',
    'RunResult',
    'BatchResult',
    'TaskScheduler',
    'TaskRunner',
    'TaskResult',
]
