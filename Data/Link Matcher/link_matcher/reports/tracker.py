"""
History Tracker - Track matching runs and historical trends

Tracks:
- Run history with timestamps
- Coverage trends over time
- QC rate trends
- Per-supplier historical data
"""

from typing import Dict, List, Optional, Any
from pathlib import Path
from dataclasses import dataclass, field, asdict
from datetime import datetime, timedelta
from collections import defaultdict
import json

from .generator import ReportSummary, SupplierStats


@dataclass
class RunRecord:
    """Record of a single matching run"""
    run_id: str
    timestamp: str
    total_rows: int = 0
    total_filled: int = 0
    total_new_fills: int = 0
    coverage_pct: float = 0.0
    avg_qc_rate: float = 0.0
    supplier_count: int = 0
    suppliers: Dict[str, dict] = field(default_factory=dict)
    issues_count: int = 0
    duration_seconds: float = 0.0
    notes: str = ""

    def to_dict(self) -> dict:
        return asdict(self)

    @classmethod
    def from_dict(cls, data: dict) -> 'RunRecord':
        return cls(**data)


@dataclass
class TrendPoint:
    """A single point in a trend series"""
    timestamp: str
    value: float
    run_id: str = ""


class HistoryTracker:
    """
    Track matching run history and compute trends.

    Stores run history in JSON format and provides
    trend analysis for coverage, QC rates, and other metrics.
    """

    def __init__(
        self,
        history_file: Path = None,
        max_history: int = 100
    ):
        """
        Initialize history tracker.

        Args:
            history_file: Path to history JSON file
            max_history: Maximum number of runs to keep
        """
        self.history_file = Path(history_file) if history_file else Path('output/run_history.json')
        self.max_history = max_history
        self.runs: List[RunRecord] = []
        self._load_history()

    def _load_history(self) -> None:
        """Load history from file"""
        if self.history_file.exists():
            try:
                with open(self.history_file, 'r', encoding='utf-8') as f:
                    data = json.load(f)
                    self.runs = [
                        RunRecord.from_dict(r)
                        for r in data.get('runs', [])
                    ]
            except (json.JSONDecodeError, KeyError):
                self.runs = []

    def _save_history(self) -> None:
        """Save history to file"""
        self.history_file.parent.mkdir(parents=True, exist_ok=True)

        # Trim to max history
        if len(self.runs) > self.max_history:
            self.runs = self.runs[-self.max_history:]

        data = {
            'version': '1.0',
            'updated_at': datetime.now().isoformat(),
            'run_count': len(self.runs),
            'runs': [r.to_dict() for r in self.runs]
        }

        with open(self.history_file, 'w', encoding='utf-8') as f:
            json.dump(data, f, indent=2, ensure_ascii=False)

    def record_run(
        self,
        summary: ReportSummary,
        duration_seconds: float = 0.0,
        notes: str = ""
    ) -> RunRecord:
        """
        Record a matching run.

        Args:
            summary: ReportSummary from the run
            duration_seconds: How long the run took
            notes: Optional notes about the run

        Returns:
            RunRecord for this run
        """
        run_id = datetime.now().strftime('%Y%m%d_%H%M%S_%f')

        # Extract per-supplier data
        suppliers_data = {}
        for s in summary.suppliers:
            suppliers_data[s.supplier] = {
                'name': s.name,
                'total_rows': s.total_rows,
                'new_matches': s.new_matches,
                'coverage_pct': s.coverage_pct,
                'qc_rate': s.qc_rate,
                'avg_score': s.avg_score,
            }

        record = RunRecord(
            run_id=run_id,
            timestamp=summary.generated_at,
            total_rows=summary.total_rows,
            total_filled=summary.total_filled,
            total_new_fills=summary.total_new_fills,
            coverage_pct=summary.total_coverage_pct,
            avg_qc_rate=summary.avg_qc_rate,
            supplier_count=summary.total_suppliers,
            suppliers=suppliers_data,
            issues_count=sum(summary.issues_summary.values()),
            duration_seconds=duration_seconds,
            notes=notes,
        )

        self.runs.append(record)
        self._save_history()

        return record

    def get_runs(
        self,
        limit: int = None,
        since: datetime = None
    ) -> List[RunRecord]:
        """
        Get run history.

        Args:
            limit: Max number of runs to return
            since: Only return runs after this time

        Returns:
            List of RunRecord (newest first)
        """
        runs = list(reversed(self.runs))

        if since:
            since_str = since.isoformat()
            runs = [r for r in runs if r.timestamp >= since_str]

        if limit:
            runs = runs[:limit]

        return runs

    def get_latest_run(self) -> Optional[RunRecord]:
        """Get the most recent run"""
        return self.runs[-1] if self.runs else None

    def get_coverage_trend(
        self,
        days: int = 30,
        supplier: str = None
    ) -> List[TrendPoint]:
        """
        Get coverage percentage trend.

        Args:
            days: Number of days to include
            supplier: Optional - get trend for specific supplier

        Returns:
            List of TrendPoint
        """
        cutoff = datetime.now() - timedelta(days=days)
        cutoff_str = cutoff.isoformat()

        points = []
        for run in self.runs:
            if run.timestamp < cutoff_str:
                continue

            if supplier and supplier in run.suppliers:
                value = run.suppliers[supplier].get('coverage_pct', 0)
            else:
                value = run.coverage_pct

            points.append(TrendPoint(
                timestamp=run.timestamp,
                value=value,
                run_id=run.run_id
            ))

        return points

    def get_qc_trend(
        self,
        days: int = 30,
        supplier: str = None
    ) -> List[TrendPoint]:
        """
        Get QC rate trend.

        Args:
            days: Number of days to include
            supplier: Optional - get trend for specific supplier

        Returns:
            List of TrendPoint
        """
        cutoff = datetime.now() - timedelta(days=days)
        cutoff_str = cutoff.isoformat()

        points = []
        for run in self.runs:
            if run.timestamp < cutoff_str:
                continue

            if supplier and supplier in run.suppliers:
                value = run.suppliers[supplier].get('qc_rate', 0)
            else:
                value = run.avg_qc_rate

            points.append(TrendPoint(
                timestamp=run.timestamp,
                value=value,
                run_id=run.run_id
            ))

        return points

    def get_new_fills_trend(
        self,
        days: int = 30,
        supplier: str = None
    ) -> List[TrendPoint]:
        """
        Get new fills trend.

        Args:
            days: Number of days to include
            supplier: Optional - get trend for specific supplier

        Returns:
            List of TrendPoint
        """
        cutoff = datetime.now() - timedelta(days=days)
        cutoff_str = cutoff.isoformat()

        points = []
        for run in self.runs:
            if run.timestamp < cutoff_str:
                continue

            if supplier and supplier in run.suppliers:
                value = run.suppliers[supplier].get('new_matches', 0)
            else:
                value = run.total_new_fills

            points.append(TrendPoint(
                timestamp=run.timestamp,
                value=float(value),
                run_id=run.run_id
            ))

        return points

    def get_all_trends(
        self,
        days: int = 30
    ) -> Dict[str, List[dict]]:
        """
        Get all trends for dashboard.

        Args:
            days: Number of days to include

        Returns:
            Dict with coverage, qc_rate, new_fills trends
        """
        return {
            'coverage': [
                {'timestamp': p.timestamp, 'value': p.value}
                for p in self.get_coverage_trend(days)
            ],
            'qc_rate': [
                {'timestamp': p.timestamp, 'value': p.value}
                for p in self.get_qc_trend(days)
            ],
            'new_fills': [
                {'timestamp': p.timestamp, 'value': p.value}
                for p in self.get_new_fills_trend(days)
            ],
        }

    def get_supplier_history(
        self,
        supplier: str,
        limit: int = 10
    ) -> List[dict]:
        """
        Get history for a specific supplier.

        Args:
            supplier: Supplier key
            limit: Max records to return

        Returns:
            List of supplier run data (newest first)
        """
        history = []

        for run in reversed(self.runs):
            if supplier in run.suppliers:
                data = run.suppliers[supplier].copy()
                data['run_id'] = run.run_id
                data['timestamp'] = run.timestamp
                history.append(data)

                if len(history) >= limit:
                    break

        return history

    def compare_runs(
        self,
        run_id_1: str,
        run_id_2: str = None
    ) -> Dict[str, Any]:
        """
        Compare two runs.

        Args:
            run_id_1: First run ID
            run_id_2: Second run ID (default: latest)

        Returns:
            Dict with comparison data
        """
        run1 = None
        run2 = None

        for run in self.runs:
            if run.run_id == run_id_1:
                run1 = run
            if run_id_2 and run.run_id == run_id_2:
                run2 = run

        if not run1:
            return {'error': f'Run {run_id_1} not found'}

        if not run2:
            run2 = self.get_latest_run()

        if not run2 or run1.run_id == run2.run_id:
            return {'error': 'Need two different runs to compare'}

        # Compute deltas
        return {
            'run_1': {
                'run_id': run1.run_id,
                'timestamp': run1.timestamp,
                'coverage_pct': run1.coverage_pct,
                'avg_qc_rate': run1.avg_qc_rate,
                'total_new_fills': run1.total_new_fills,
            },
            'run_2': {
                'run_id': run2.run_id,
                'timestamp': run2.timestamp,
                'coverage_pct': run2.coverage_pct,
                'avg_qc_rate': run2.avg_qc_rate,
                'total_new_fills': run2.total_new_fills,
            },
            'deltas': {
                'coverage_pct': round(run2.coverage_pct - run1.coverage_pct, 2),
                'avg_qc_rate': round(run2.avg_qc_rate - run1.avg_qc_rate, 2),
                'total_new_fills': run2.total_new_fills - run1.total_new_fills,
            }
        }

    def get_statistics(self) -> Dict[str, Any]:
        """
        Get overall statistics from history.

        Returns:
            Dict with aggregate statistics
        """
        if not self.runs:
            return {
                'run_count': 0,
                'message': 'No runs recorded'
            }

        coverages = [r.coverage_pct for r in self.runs]
        qc_rates = [r.avg_qc_rate for r in self.runs]
        new_fills = [r.total_new_fills for r in self.runs]

        # Get improvement (compare first and last)
        first = self.runs[0]
        last = self.runs[-1]

        return {
            'run_count': len(self.runs),
            'first_run': first.timestamp,
            'last_run': last.timestamp,
            'coverage': {
                'current': last.coverage_pct,
                'min': min(coverages),
                'max': max(coverages),
                'avg': round(sum(coverages) / len(coverages), 1),
                'improvement': round(last.coverage_pct - first.coverage_pct, 2),
            },
            'qc_rate': {
                'current': last.avg_qc_rate,
                'min': min(qc_rates),
                'max': max(qc_rates),
                'avg': round(sum(qc_rates) / len(qc_rates), 1),
                'improvement': round(last.avg_qc_rate - first.avg_qc_rate, 2),
            },
            'new_fills': {
                'total': sum(new_fills),
                'avg_per_run': round(sum(new_fills) / len(new_fills)),
                'min': min(new_fills),
                'max': max(new_fills),
            },
        }

    def generate_report(self) -> str:
        """
        Generate a text report of run history.

        Returns:
            Report as string
        """
        stats = self.get_statistics()

        if stats.get('run_count', 0) == 0:
            return "No runs recorded yet."

        lines = [
            "=" * 60,
            "Run History Report",
            "=" * 60,
            f"Total Runs: {stats['run_count']}",
            f"First Run: {stats['first_run']}",
            f"Last Run: {stats['last_run']}",
            "",
            "COVERAGE",
            "-" * 40,
            f"  Current: {stats['coverage']['current']}%",
            f"  Min: {stats['coverage']['min']}%",
            f"  Max: {stats['coverage']['max']}%",
            f"  Average: {stats['coverage']['avg']}%",
            f"  Improvement: {stats['coverage']['improvement']:+.1f}%",
            "",
            "QC RATE",
            "-" * 40,
            f"  Current: {stats['qc_rate']['current']}%",
            f"  Min: {stats['qc_rate']['min']}%",
            f"  Max: {stats['qc_rate']['max']}%",
            f"  Average: {stats['qc_rate']['avg']}%",
            f"  Improvement: {stats['qc_rate']['improvement']:+.1f}%",
            "",
            "NEW FILLS",
            "-" * 40,
            f"  Total: {stats['new_fills']['total']:,}",
            f"  Avg per Run: {stats['new_fills']['avg_per_run']:,}",
            f"  Min: {stats['new_fills']['min']:,}",
            f"  Max: {stats['new_fills']['max']:,}",
            "",
        ]

        # Recent runs
        lines.append("RECENT RUNS (last 5)")
        lines.append("-" * 40)

        for run in list(reversed(self.runs))[:5]:
            lines.append(f"\n  Run: {run.run_id}")
            lines.append(f"    Time: {run.timestamp}")
            lines.append(f"    Coverage: {run.coverage_pct}%")
            lines.append(f"    QC Rate: {run.avg_qc_rate}%")
            lines.append(f"    New Fills: {run.total_new_fills:,}")

        lines.append("\n" + "=" * 60)

        return "\n".join(lines)

    def clear_history(self) -> None:
        """Clear all history"""
        self.runs = []
        self._save_history()

    def export_csv(self, output_path: Path) -> Path:
        """
        Export history to CSV.

        Args:
            output_path: Path to save CSV

        Returns:
            Path to saved file
        """
        output_path = Path(output_path)
        output_path.parent.mkdir(parents=True, exist_ok=True)

        headers = [
            'run_id', 'timestamp', 'total_rows', 'total_filled',
            'total_new_fills', 'coverage_pct', 'avg_qc_rate',
            'supplier_count', 'issues_count', 'duration_seconds'
        ]

        lines = [','.join(headers)]

        for run in self.runs:
            row = [
                run.run_id,
                run.timestamp,
                str(run.total_rows),
                str(run.total_filled),
                str(run.total_new_fills),
                str(run.coverage_pct),
                str(run.avg_qc_rate),
                str(run.supplier_count),
                str(run.issues_count),
                str(run.duration_seconds),
            ]
            lines.append(','.join(row))

        with open(output_path, 'w', encoding='utf-8') as f:
            f.write('\n'.join(lines))

        return output_path
