"""
Sitemap handling modules for Link Matcher

Phase 1: Basic loading and parsing
Phase 3: Fetching, standardization, scheduling
"""

from .loader import SitemapLoader
from .parser import SitemapParser, SitemapFormat, SitemapEntry
from .fetcher import SitemapFetcher, FetchResult
from .standardizer import SitemapStandardizer, StandardizeResult
from .scheduler import SitemapScheduler, SupplierStatus, ScheduleConfig

__all__ = [
    # Phase 1
    'SitemapLoader',
    'SitemapParser',
    'SitemapFormat',
    'SitemapEntry',
    # Phase 3
    'SitemapFetcher',
    'FetchResult',
    'SitemapStandardizer',
    'StandardizeResult',
    'SitemapScheduler',
    'SupplierStatus',
    'ScheduleConfig',
]
