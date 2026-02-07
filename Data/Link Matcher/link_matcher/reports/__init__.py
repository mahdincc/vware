"""
Reporting modules for Link Matcher

Provides:
- ReportGenerator: Generate text/JSON reports from matching results
- DashboardBuilder: Build HTML dashboards with charts
- HistoryTracker: Track run history and trends
"""

from .generator import (
    ReportGenerator,
    ReportSummary,
    SupplierStats,
)

from .dashboard import (
    DashboardBuilder,
)

from .tracker import (
    HistoryTracker,
    RunRecord,
    TrendPoint,
)

__all__ = [
    # Generator
    'ReportGenerator',
    'ReportSummary',
    'SupplierStats',
    # Dashboard
    'DashboardBuilder',
    # Tracker
    'HistoryTracker',
    'RunRecord',
    'TrendPoint',
]
