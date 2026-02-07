"""
Sitemap Scheduler - Schedule and track sitemap updates

Features:
- Track last update times per supplier
- Configure update intervals
- Identify stale sitemaps needing refresh
- Persist state to JSON file
"""

from typing import Dict, List, Optional
from pathlib import Path
from dataclasses import dataclass, field, asdict
from datetime import datetime, timedelta
import json


@dataclass
class SupplierStatus:
    """Status of a supplier's sitemap"""
    supplier: str
    last_update: Optional[datetime] = None
    last_url_count: int = 0
    last_fetch_time: float = 0.0
    last_error: Optional[str] = None
    update_count: int = 0
    enabled: bool = True

    def to_dict(self) -> dict:
        """Convert to JSON-serializable dict"""
        return {
            'supplier': self.supplier,
            'last_update': self.last_update.isoformat() if self.last_update else None,
            'last_url_count': self.last_url_count,
            'last_fetch_time': self.last_fetch_time,
            'last_error': self.last_error,
            'update_count': self.update_count,
            'enabled': self.enabled,
        }

    @classmethod
    def from_dict(cls, data: dict) -> 'SupplierStatus':
        """Create from dict"""
        last_update = None
        if data.get('last_update'):
            try:
                last_update = datetime.fromisoformat(data['last_update'])
            except (ValueError, TypeError):
                pass

        return cls(
            supplier=data.get('supplier', ''),
            last_update=last_update,
            last_url_count=data.get('last_url_count', 0),
            last_fetch_time=data.get('last_fetch_time', 0.0),
            last_error=data.get('last_error'),
            update_count=data.get('update_count', 0),
            enabled=data.get('enabled', True),
        )


@dataclass
class ScheduleConfig:
    """Configuration for update scheduling"""
    default_interval_days: int = 7
    supplier_intervals: Dict[str, int] = field(default_factory=dict)

    # Pre-configured intervals (days)
    DEFAULT_INTERVALS = {
        'technolife': 7,    # Large, weekly
        'digikala': 3,      # Very large, more frequent
        'farnaa': 5,        # Medium
        'lipak': 7,
        'zitro': 7,
        'mobile140': 7,
        'gooshishop': 7,
        'kalamik': 7,
        'avaneed': 7,
        'hamrahseeb': 7,
        'gooshiplaza': 7,
        '19kala': 7,
        'kalatik': 7,
        'barsamgd': 7,
    }

    def get_interval(self, supplier: str) -> timedelta:
        """Get update interval for supplier"""
        days = self.supplier_intervals.get(
            supplier,
            self.DEFAULT_INTERVALS.get(supplier, self.default_interval_days)
        )
        return timedelta(days=days)


class SitemapScheduler:
    """
    Schedule and track sitemap updates.

    Tracks when sitemaps were last updated and identifies
    which ones need refreshing based on configured intervals.
    """

    def __init__(
        self,
        status_file: Path = None,
        config: ScheduleConfig = None
    ):
        """
        Initialize scheduler.

        Args:
            status_file: Path to status JSON file
            config: Schedule configuration
        """
        self.status_file = Path(status_file) if status_file else None
        self.config = config or ScheduleConfig()
        self.status: Dict[str, SupplierStatus] = {}

        if self.status_file and self.status_file.exists():
            self.load_status()

    def load_status(self) -> None:
        """Load status from file"""
        if not self.status_file or not self.status_file.exists():
            return

        try:
            with open(self.status_file, 'r', encoding='utf-8') as f:
                data = json.load(f)

            for supplier, status_data in data.get('suppliers', {}).items():
                self.status[supplier] = SupplierStatus.from_dict(status_data)

        except Exception as e:
            print(f"Warning: Failed to load status: {e}")

    def save_status(self) -> None:
        """Save status to file"""
        if not self.status_file:
            return

        self.status_file.parent.mkdir(parents=True, exist_ok=True)

        data = {
            'updated_at': datetime.now().isoformat(),
            'suppliers': {
                supplier: status.to_dict()
                for supplier, status in self.status.items()
            }
        }

        with open(self.status_file, 'w', encoding='utf-8') as f:
            json.dump(data, f, indent=2, ensure_ascii=False)

    def record_update(
        self,
        supplier: str,
        url_count: int = 0,
        fetch_time: float = 0.0,
        error: str = None
    ) -> None:
        """
        Record a sitemap update.

        Args:
            supplier: Supplier key
            url_count: Number of URLs fetched
            fetch_time: Time taken to fetch
            error: Error message if failed
        """
        if supplier not in self.status:
            self.status[supplier] = SupplierStatus(supplier=supplier)

        status = self.status[supplier]
        status.last_update = datetime.now()
        status.last_url_count = url_count
        status.last_fetch_time = fetch_time
        status.last_error = error
        status.update_count += 1

        self.save_status()

    def is_stale(self, supplier: str) -> bool:
        """
        Check if supplier's sitemap is stale.

        Returns True if:
        - Never updated
        - Last update older than configured interval
        """
        status = self.status.get(supplier)

        if not status or not status.last_update:
            return True

        interval = self.config.get_interval(supplier)
        age = datetime.now() - status.last_update

        return age > interval

    def get_stale_suppliers(self, suppliers: List[str] = None) -> List[str]:
        """
        Get list of suppliers needing sitemap refresh.

        Args:
            suppliers: List to check (None for all known)

        Returns:
            List of stale supplier keys
        """
        if suppliers is None:
            suppliers = list(self.config.DEFAULT_INTERVALS.keys())

        stale = []
        for supplier in suppliers:
            if self.is_stale(supplier):
                stale.append(supplier)

        return stale

    def get_status(self, supplier: str) -> Optional[SupplierStatus]:
        """Get status for a supplier"""
        return self.status.get(supplier)

    def get_all_status(self) -> Dict[str, SupplierStatus]:
        """Get status for all suppliers"""
        return self.status.copy()

    def get_next_update(self, supplier: str) -> Optional[datetime]:
        """
        Get next scheduled update time for supplier.

        Returns None if never updated.
        """
        status = self.status.get(supplier)
        if not status or not status.last_update:
            return None

        interval = self.config.get_interval(supplier)
        return status.last_update + interval

    def get_schedule_summary(self) -> Dict[str, dict]:
        """
        Get summary of all supplier schedules.

        Returns dict with status, next update, etc.
        """
        summary = {}

        for supplier in self.config.DEFAULT_INTERVALS.keys():
            status = self.status.get(supplier)
            is_stale = self.is_stale(supplier)
            next_update = self.get_next_update(supplier)

            summary[supplier] = {
                'enabled': status.enabled if status else True,
                'last_update': status.last_update.isoformat() if status and status.last_update else None,
                'url_count': status.last_url_count if status else 0,
                'is_stale': is_stale,
                'next_update': next_update.isoformat() if next_update else None,
                'interval_days': self.config.get_interval(supplier).days,
                'last_error': status.last_error if status else None,
            }

        return summary

    def set_interval(self, supplier: str, days: int) -> None:
        """Set custom interval for supplier"""
        self.config.supplier_intervals[supplier] = days

    def enable_supplier(self, supplier: str) -> None:
        """Enable a supplier for updates"""
        if supplier not in self.status:
            self.status[supplier] = SupplierStatus(supplier=supplier)
        self.status[supplier].enabled = True
        self.save_status()

    def disable_supplier(self, supplier: str) -> None:
        """Disable a supplier from updates"""
        if supplier not in self.status:
            self.status[supplier] = SupplierStatus(supplier=supplier)
        self.status[supplier].enabled = False
        self.save_status()

    def clear_status(self, supplier: str = None) -> None:
        """
        Clear status for supplier(s).

        Args:
            supplier: Specific supplier (None for all)
        """
        if supplier:
            if supplier in self.status:
                del self.status[supplier]
        else:
            self.status.clear()

        self.save_status()

    def get_update_report(self) -> str:
        """Generate a text report of update status"""
        lines = [
            "Sitemap Update Status Report",
            "=" * 50,
            f"Generated: {datetime.now().strftime('%Y-%m-%d %H:%M:%S')}",
            "",
        ]

        summary = self.get_schedule_summary()

        # Group by status
        stale = []
        fresh = []
        never_updated = []

        for supplier, info in summary.items():
            if info['last_update'] is None:
                never_updated.append((supplier, info))
            elif info['is_stale']:
                stale.append((supplier, info))
            else:
                fresh.append((supplier, info))

        if never_updated:
            lines.append("NEVER UPDATED:")
            for supplier, info in never_updated:
                lines.append(f"  - {supplier}")
            lines.append("")

        if stale:
            lines.append("STALE (needs refresh):")
            for supplier, info in stale:
                last = info['last_update'][:10] if info['last_update'] else 'never'
                lines.append(f"  - {supplier}: last updated {last}")
            lines.append("")

        if fresh:
            lines.append("FRESH:")
            for supplier, info in fresh:
                last = info['last_update'][:10] if info['last_update'] else 'never'
                next_up = info['next_update'][:10] if info['next_update'] else 'unknown'
                lines.append(f"  - {supplier}: updated {last}, next {next_up}")
            lines.append("")

        lines.append("=" * 50)
        lines.append(f"Total: {len(summary)} suppliers")
        lines.append(f"  Stale: {len(stale)}")
        lines.append(f"  Fresh: {len(fresh)}")
        lines.append(f"  Never updated: {len(never_updated)}")

        return '\n'.join(lines)
