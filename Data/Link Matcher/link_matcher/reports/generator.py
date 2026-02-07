"""
Report Generator - Generate QC and coverage reports

Generates:
- Summary reports (text, JSON)
- Detailed supplier reports
- Issue breakdowns
- Data for dashboard rendering
"""

from typing import Dict, List, Optional, Any
from pathlib import Path
from dataclasses import dataclass, field, asdict
from datetime import datetime
from collections import defaultdict
import json

from ..core.matcher import MatchResult
from ..core.qc import QCResult, QCIssue


@dataclass
class SupplierStats:
    """Statistics for a single supplier"""
    supplier: str
    name: str
    total_rows: int = 0
    already_filled: int = 0
    new_matches: int = 0
    no_match: int = 0
    coverage_pct: float = 0.0
    qc_passed: int = 0
    qc_failed: int = 0
    qc_rate: float = 0.0
    avg_score: float = 0.0
    high_confidence: int = 0
    medium_confidence: int = 0
    low_confidence: int = 0
    issues_by_type: Dict[str, int] = field(default_factory=dict)
    last_run: Optional[str] = None

    def to_dict(self) -> dict:
        return asdict(self)


@dataclass
class ReportSummary:
    """Summary of matching results across all suppliers"""
    generated_at: str
    total_suppliers: int = 0
    total_rows: int = 0
    total_filled: int = 0
    total_new_fills: int = 0
    total_coverage_pct: float = 0.0
    avg_qc_rate: float = 0.0
    suppliers: List[SupplierStats] = field(default_factory=list)
    issues_summary: Dict[str, int] = field(default_factory=dict)

    def to_dict(self) -> dict:
        return {
            'generated_at': self.generated_at,
            'total_suppliers': self.total_suppliers,
            'total_rows': self.total_rows,
            'total_filled': self.total_filled,
            'total_new_fills': self.total_new_fills,
            'total_coverage_pct': self.total_coverage_pct,
            'avg_qc_rate': self.avg_qc_rate,
            'suppliers': [s.to_dict() for s in self.suppliers],
            'issues_summary': self.issues_summary,
        }


class ReportGenerator:
    """
    Generate QC and coverage reports.

    Supports:
    - Text reports
    - JSON reports
    - HTML dashboard data
    - Per-supplier detailed reports
    """

    def __init__(self, output_dir: Path = None):
        """
        Initialize report generator.

        Args:
            output_dir: Directory to save reports
        """
        self.output_dir = Path(output_dir) if output_dir else Path('output/reports')

    def generate_summary(
        self,
        results: Dict[str, List[MatchResult]],
        qc_results: Dict[str, QCResult] = None,
        supplier_names: Dict[str, str] = None
    ) -> ReportSummary:
        """
        Generate summary report from matching results.

        Args:
            results: Dict of supplier -> list of MatchResult
            qc_results: Dict of supplier -> QCResult
            supplier_names: Dict of supplier key -> display name

        Returns:
            ReportSummary with aggregated statistics
        """
        supplier_names = supplier_names or {}
        qc_results = qc_results or {}

        summary = ReportSummary(
            generated_at=datetime.now().isoformat(),
        )

        all_issues = defaultdict(int)

        for supplier, match_results in results.items():
            stats = self._compute_supplier_stats(
                supplier,
                supplier_names.get(supplier, supplier.title()),
                match_results,
                qc_results.get(supplier)
            )

            summary.suppliers.append(stats)
            summary.total_rows += stats.total_rows
            summary.total_filled += stats.already_filled + stats.new_matches
            summary.total_new_fills += stats.new_matches

            # Aggregate issues
            for issue_type, count in stats.issues_by_type.items():
                all_issues[issue_type] += count

        summary.total_suppliers = len(results)
        summary.issues_summary = dict(all_issues)

        # Calculate overall metrics
        if summary.total_rows > 0:
            summary.total_coverage_pct = round(
                (summary.total_filled / summary.total_rows) * 100, 1
            )

        if summary.suppliers:
            total_qc = sum(s.qc_rate for s in summary.suppliers)
            summary.avg_qc_rate = round(total_qc / len(summary.suppliers), 1)

        return summary

    def _compute_supplier_stats(
        self,
        supplier: str,
        name: str,
        match_results: List[MatchResult],
        qc_result: QCResult = None
    ) -> SupplierStats:
        """Compute statistics for a single supplier"""
        stats = SupplierStats(
            supplier=supplier,
            name=name,
            total_rows=len(match_results),
            last_run=datetime.now().isoformat(),
        )

        scores = []
        for result in match_results:
            if result.method == 'already_filled':
                stats.already_filled += 1
            elif result.url:
                stats.new_matches += 1
                if result.score:
                    scores.append(result.score)

                # Confidence breakdown
                conf = result.confidence.upper() if result.confidence else ''
                if conf in ('HIGH', 'VERY_HIGH'):
                    stats.high_confidence += 1
                elif conf == 'MEDIUM':
                    stats.medium_confidence += 1
                elif conf == 'LOW':
                    stats.low_confidence += 1
            else:
                stats.no_match += 1

        # Coverage
        filled = stats.already_filled + stats.new_matches
        if stats.total_rows > 0:
            stats.coverage_pct = round((filled / stats.total_rows) * 100, 1)

        # Average score
        if scores:
            stats.avg_score = round(sum(scores) / len(scores), 1)

        # QC stats
        if qc_result:
            stats.qc_passed = qc_result.passed
            stats.qc_failed = qc_result.failed

            if qc_result.total_checked > 0:
                stats.qc_rate = round(
                    (qc_result.passed / qc_result.total_checked) * 100, 1
                )

            stats.issues_by_type = dict(qc_result.by_type)

        return stats

    def generate_text_report(
        self,
        summary: ReportSummary,
        output_path: Path = None
    ) -> str:
        """
        Generate a text report.

        Args:
            summary: ReportSummary to format
            output_path: Optional path to save report

        Returns:
            Report as string
        """
        lines = [
            "=" * 70,
            "VWare Link Matcher Report",
            "=" * 70,
            f"Generated: {summary.generated_at}",
            "",
            "OVERALL SUMMARY",
            "-" * 40,
            f"Total Suppliers: {summary.total_suppliers}",
            f"Total Rows: {summary.total_rows:,}",
            f"Total Filled: {summary.total_filled:,}",
            f"New Fills: {summary.total_new_fills:,}",
            f"Coverage: {summary.total_coverage_pct}%",
            f"Avg QC Rate: {summary.avg_qc_rate}%",
            "",
        ]

        # Per-supplier breakdown
        lines.append("PER-SUPPLIER BREAKDOWN")
        lines.append("-" * 40)

        for s in sorted(summary.suppliers, key=lambda x: x.coverage_pct, reverse=True):
            lines.append(f"\n{s.name} ({s.supplier})")
            lines.append(f"  Rows: {s.total_rows:,}")
            lines.append(f"  Already filled: {s.already_filled:,}")
            lines.append(f"  New matches: {s.new_matches:,}")
            lines.append(f"  No match: {s.no_match:,}")
            lines.append(f"  Coverage: {s.coverage_pct}%")
            lines.append(f"  QC Rate: {s.qc_rate}%")
            lines.append(f"  Avg Score: {s.avg_score}")
            lines.append(f"  Confidence: HIGH={s.high_confidence} MED={s.medium_confidence} LOW={s.low_confidence}")

        # Issues summary
        if summary.issues_summary:
            lines.append("\n")
            lines.append("QC ISSUES SUMMARY")
            lines.append("-" * 40)

            total_issues = sum(summary.issues_summary.values())
            for issue_type, count in sorted(
                summary.issues_summary.items(),
                key=lambda x: x[1],
                reverse=True
            ):
                pct = round((count / total_issues) * 100, 1) if total_issues > 0 else 0
                lines.append(f"  {issue_type}: {count} ({pct}%)")

        lines.append("\n" + "=" * 70)

        report = "\n".join(lines)

        if output_path:
            output_path = Path(output_path)
            output_path.parent.mkdir(parents=True, exist_ok=True)
            with open(output_path, 'w', encoding='utf-8') as f:
                f.write(report)

        return report

    def generate_json_report(
        self,
        summary: ReportSummary,
        output_path: Path = None
    ) -> dict:
        """
        Generate a JSON report.

        Args:
            summary: ReportSummary to serialize
            output_path: Optional path to save report

        Returns:
            Report as dict
        """
        data = summary.to_dict()

        if output_path:
            output_path = Path(output_path)
            output_path.parent.mkdir(parents=True, exist_ok=True)
            with open(output_path, 'w', encoding='utf-8') as f:
                json.dump(data, f, indent=2, ensure_ascii=False)

        return data

    def generate_supplier_report(
        self,
        supplier: str,
        match_results: List[MatchResult],
        qc_result: QCResult = None,
        output_path: Path = None
    ) -> str:
        """
        Generate detailed report for a single supplier.

        Args:
            supplier: Supplier key
            match_results: List of MatchResult
            qc_result: Optional QCResult
            output_path: Optional path to save report

        Returns:
            Report as string
        """
        stats = self._compute_supplier_stats(
            supplier, supplier.title(), match_results, qc_result
        )

        lines = [
            "=" * 70,
            f"Supplier Report: {stats.name}",
            "=" * 70,
            f"Generated: {datetime.now().isoformat()}",
            "",
            "STATISTICS",
            "-" * 40,
            f"Total Rows: {stats.total_rows:,}",
            f"Already Filled: {stats.already_filled:,}",
            f"New Matches: {stats.new_matches:,}",
            f"No Match: {stats.no_match:,}",
            f"Coverage: {stats.coverage_pct}%",
            "",
            f"QC Passed: {stats.qc_passed}",
            f"QC Failed: {stats.qc_failed}",
            f"QC Rate: {stats.qc_rate}%",
            "",
            f"Average Score: {stats.avg_score}",
            f"High Confidence: {stats.high_confidence}",
            f"Medium Confidence: {stats.medium_confidence}",
            f"Low Confidence: {stats.low_confidence}",
            "",
        ]

        # Sample matches
        lines.append("SAMPLE NEW MATCHES (first 10)")
        lines.append("-" * 40)

        new_matches = [r for r in match_results if r.is_new and r.url][:10]
        for i, m in enumerate(new_matches, 1):
            lines.append(f"\n{i}. ID: {m.snappshop_id}")
            lines.append(f"   URL: {m.url[:60]}..." if len(m.url or '') > 60 else f"   URL: {m.url}")
            lines.append(f"   Score: {m.score}, Confidence: {m.confidence}")
            lines.append(f"   Method: {m.method}")

        # QC Issues
        if qc_result and qc_result.issues:
            lines.append("\n")
            lines.append("QC ISSUES (first 20)")
            lines.append("-" * 40)

            for issue in qc_result.issues[:20]:
                lines.append(f"\n[{issue.severity}] {issue.issue_type}")
                lines.append(f"  ID: {issue.snappshop_id}")
                lines.append(f"  Message: {issue.message}")

        lines.append("\n" + "=" * 70)

        report = "\n".join(lines)

        if output_path:
            output_path = Path(output_path)
            output_path.parent.mkdir(parents=True, exist_ok=True)
            with open(output_path, 'w', encoding='utf-8') as f:
                f.write(report)

        return report

    def generate_issues_report(
        self,
        qc_results: Dict[str, QCResult],
        output_path: Path = None
    ) -> str:
        """
        Generate a report of all QC issues.

        Args:
            qc_results: Dict of supplier -> QCResult
            output_path: Optional path to save report

        Returns:
            Report as string
        """
        lines = [
            "=" * 70,
            "QC Issues Report",
            "=" * 70,
            f"Generated: {datetime.now().isoformat()}",
            "",
        ]

        all_issues = []
        for supplier, qc_result in qc_results.items():
            for issue in qc_result.issues:
                all_issues.append((supplier, issue))

        # Group by severity
        by_severity = defaultdict(list)
        for supplier, issue in all_issues:
            by_severity[issue.severity].append((supplier, issue))

        for severity in ['ERROR', 'WARNING', 'INFO']:
            issues = by_severity.get(severity, [])
            if not issues:
                continue

            lines.append(f"\n{severity} ({len(issues)} issues)")
            lines.append("-" * 40)

            for supplier, issue in issues[:50]:  # Limit to 50 per severity
                lines.append(f"\n[{supplier}] {issue.issue_type}")
                lines.append(f"  ID: {issue.snappshop_id}")
                lines.append(f"  {issue.message}")

            if len(issues) > 50:
                lines.append(f"\n  ... and {len(issues) - 50} more {severity} issues")

        # Summary by type
        lines.append("\n")
        lines.append("ISSUES BY TYPE")
        lines.append("-" * 40)

        by_type = defaultdict(int)
        for _, issue in all_issues:
            by_type[issue.issue_type] += 1

        for issue_type, count in sorted(by_type.items(), key=lambda x: x[1], reverse=True):
            lines.append(f"  {issue_type}: {count}")

        lines.append(f"\nTotal Issues: {len(all_issues)}")
        lines.append("=" * 70)

        report = "\n".join(lines)

        if output_path:
            output_path = Path(output_path)
            output_path.parent.mkdir(parents=True, exist_ok=True)
            with open(output_path, 'w', encoding='utf-8') as f:
                f.write(report)

        return report

    def get_dashboard_data(
        self,
        summary: ReportSummary
    ) -> dict:
        """
        Get data formatted for dashboard rendering.

        Args:
            summary: ReportSummary

        Returns:
            Dict with dashboard data
        """
        return {
            'generated_at': summary.generated_at,
            'overview': {
                'total_suppliers': summary.total_suppliers,
                'total_coverage': summary.total_coverage_pct,
                'avg_qc_rate': summary.avg_qc_rate,
                'total_new_fills': summary.total_new_fills,
            },
            'suppliers': [
                {
                    'key': s.supplier,
                    'name': s.name,
                    'coverage': s.coverage_pct,
                    'qc_rate': s.qc_rate,
                    'new_fills': s.new_matches,
                    'total': s.total_rows,
                    'avg_score': s.avg_score,
                }
                for s in sorted(summary.suppliers, key=lambda x: x.coverage_pct, reverse=True)
            ],
            'issues': [
                {'type': k, 'count': v, 'percentage': round(v / max(sum(summary.issues_summary.values()), 1) * 100, 1)}
                for k, v in sorted(summary.issues_summary.items(), key=lambda x: x[1], reverse=True)
            ],
        }
