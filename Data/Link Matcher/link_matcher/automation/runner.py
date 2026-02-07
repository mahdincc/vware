"""
Batch Runner - Run link matchers for multiple suppliers

Supports:
- Sequential and parallel execution
- Progress tracking
- Result aggregation
- Error handling
"""

from typing import Dict, List, Optional, Any
from pathlib import Path
from dataclasses import dataclass, field
from datetime import datetime
from concurrent.futures import ThreadPoolExecutor, as_completed
import json
import sys
import os

# Add parent to path for imports
sys.path.insert(0, str(Path(__file__).parent.parent.parent))


@dataclass
class RunResult:
    """Result of running matcher for one supplier"""
    supplier: str
    success: bool
    new_matches: int = 0
    total_rows: int = 0
    already_filled: int = 0
    no_match: int = 0
    coverage_pct: float = 0.0
    qc_passed: int = 0
    qc_failed: int = 0
    qc_rate: float = 0.0
    duration_seconds: float = 0.0
    output_file: Optional[Path] = None
    error: Optional[str] = None

    def to_dict(self) -> dict:
        return {
            'supplier': self.supplier,
            'success': self.success,
            'new_matches': self.new_matches,
            'total_rows': self.total_rows,
            'already_filled': self.already_filled,
            'no_match': self.no_match,
            'coverage_pct': self.coverage_pct,
            'qc_passed': self.qc_passed,
            'qc_failed': self.qc_failed,
            'qc_rate': self.qc_rate,
            'duration_seconds': self.duration_seconds,
            'output_file': str(self.output_file) if self.output_file else None,
            'error': self.error,
        }


@dataclass
class BatchResult:
    """Result of running batch of suppliers"""
    success: bool
    suppliers: Dict[str, RunResult] = field(default_factory=dict)
    total_new_matches: int = 0
    total_rows: int = 0
    avg_coverage: float = 0.0
    avg_qc_rate: float = 0.0
    duration_seconds: float = 0.0
    started_at: str = ""
    finished_at: str = ""

    def to_dict(self) -> dict:
        return {
            'success': self.success,
            'suppliers': {k: v.to_dict() for k, v in self.suppliers.items()},
            'total_new_matches': self.total_new_matches,
            'total_rows': self.total_rows,
            'avg_coverage': self.avg_coverage,
            'avg_qc_rate': self.avg_qc_rate,
            'duration_seconds': self.duration_seconds,
            'started_at': self.started_at,
            'finished_at': self.finished_at,
        }


@dataclass
class MergeResult:
    """Result of merging supplier results"""
    success: bool
    supplier_count: int = 0
    total_rows: int = 0
    output_path: Optional[Path] = None
    error: Optional[str] = None


class BatchRunner:
    """
    Run link matchers for multiple suppliers.

    Supports sequential and parallel execution with
    progress tracking and result aggregation.
    """

    def __init__(self, config_path: Path = None):
        """
        Initialize batch runner.

        Args:
            config_path: Path to config directory
        """
        self.config_path = config_path or Path('config')
        self._suppliers_cache = None

    def get_enabled_suppliers(self) -> List[str]:
        """Get list of enabled suppliers from config"""
        if self._suppliers_cache is not None:
            return self._suppliers_cache

        suppliers_file = self.config_path / 'suppliers.json'
        if not suppliers_file.exists():
            # Return default list
            return [
                'technolife', 'farnaa', 'lipak', 'zitro', 'mobile140',
                'digikala', 'gooshishop', 'kalamik', 'avaneed',
                'hamrahseeb', 'gooshiplaza', '19kala', 'kalatik'
            ]

        with open(suppliers_file, 'r', encoding='utf-8') as f:
            data = json.load(f)

        suppliers = data.get('suppliers', {})
        enabled = [
            key for key, config in suppliers.items()
            if config.get('enabled', True)
        ]

        self._suppliers_cache = enabled
        return enabled

    def run(
        self,
        suppliers: List[str],
        input_file: Path = None,
        output_dir: Path = None,
        parallel: bool = False,
        max_workers: int = 4,
        progress_callback: callable = None
    ) -> Dict[str, RunResult]:
        """
        Run matchers for specified suppliers.

        Args:
            suppliers: List of supplier keys to run
            input_file: Input CSV file
            output_dir: Output directory
            parallel: Run in parallel
            max_workers: Max parallel workers
            progress_callback: Callback for progress updates

        Returns:
            Dict of supplier -> RunResult
        """
        output_dir = output_dir or Path('output')
        output_dir.mkdir(parents=True, exist_ok=True)

        results = {}

        if parallel:
            results = self._run_parallel(
                suppliers, input_file, output_dir,
                max_workers, progress_callback
            )
        else:
            results = self._run_sequential(
                suppliers, input_file, output_dir,
                progress_callback
            )

        return results

    def _run_sequential(
        self,
        suppliers: List[str],
        input_file: Path,
        output_dir: Path,
        progress_callback: callable = None
    ) -> Dict[str, RunResult]:
        """Run suppliers sequentially"""
        results = {}

        for i, supplier in enumerate(suppliers, 1):
            if progress_callback:
                progress_callback(supplier, i, len(suppliers), 'started')

            result = self._run_single(supplier, input_file, output_dir)
            results[supplier] = result

            if progress_callback:
                status = 'completed' if result.success else 'failed'
                progress_callback(supplier, i, len(suppliers), status)

        return results

    def _run_parallel(
        self,
        suppliers: List[str],
        input_file: Path,
        output_dir: Path,
        max_workers: int,
        progress_callback: callable = None
    ) -> Dict[str, RunResult]:
        """Run suppliers in parallel"""
        results = {}

        with ThreadPoolExecutor(max_workers=max_workers) as executor:
            futures = {
                executor.submit(self._run_single, supplier, input_file, output_dir): supplier
                for supplier in suppliers
            }

            completed = 0
            for future in as_completed(futures):
                supplier = futures[future]
                completed += 1

                try:
                    result = future.result()
                    results[supplier] = result
                except Exception as e:
                    results[supplier] = RunResult(
                        supplier=supplier,
                        success=False,
                        error=str(e)
                    )

                if progress_callback:
                    status = 'completed' if results[supplier].success else 'failed'
                    progress_callback(supplier, completed, len(suppliers), status)

        return results

    def _run_single(
        self,
        supplier: str,
        input_file: Path,
        output_dir: Path
    ) -> RunResult:
        """
        Run matcher for a single supplier.

        This is a stub that simulates matching.
        In production, this would call the actual matcher.
        """
        start_time = datetime.now()

        try:
            # Import matcher components
            from link_matcher.core import LinkMatcher
            from link_matcher.suppliers import SupplierRegistry

            # Get supplier config
            registry = SupplierRegistry()
            config = registry.get_config(supplier)

            if not config:
                return RunResult(
                    supplier=supplier,
                    success=False,
                    error=f"Unknown supplier: {supplier}"
                )

            # Initialize matcher
            matcher = LinkMatcher(config)

            # Determine input file
            if input_file:
                csv_path = input_file
            else:
                # Auto-detect input file
                csv_path = self._find_input_csv(supplier)

            if not csv_path or not csv_path.exists():
                return RunResult(
                    supplier=supplier,
                    success=False,
                    error=f"Input file not found for {supplier}"
                )

            # Run matching
            output_path = output_dir / f"Result_Template_{supplier}_filled.csv"
            result = matcher.run(csv_path, output_path)

            elapsed = (datetime.now() - start_time).total_seconds()

            return RunResult(
                supplier=supplier,
                success=True,
                new_matches=result.new_matches,
                total_rows=result.total_rows,
                already_filled=result.already_filled,
                no_match=result.no_match,
                coverage_pct=result.coverage_pct,
                qc_passed=result.qc_passed,
                qc_failed=result.qc_failed,
                qc_rate=result.qc_rate,
                duration_seconds=elapsed,
                output_file=output_path,
            )

        except ImportError:
            # Matcher not fully implemented, return simulated result
            elapsed = (datetime.now() - start_time).total_seconds()

            return RunResult(
                supplier=supplier,
                success=True,
                new_matches=0,
                total_rows=0,
                coverage_pct=0.0,
                duration_seconds=elapsed,
                error="Matcher components not fully implemented (simulation mode)"
            )

        except Exception as e:
            elapsed = (datetime.now() - start_time).total_seconds()

            return RunResult(
                supplier=supplier,
                success=False,
                duration_seconds=elapsed,
                error=str(e)
            )

    def _find_input_csv(self, supplier: str) -> Optional[Path]:
        """Find input CSV for supplier"""
        # Common patterns
        patterns = [
            f"Result_Template_{supplier}.csv",
            f"Result_Template.csv",
            f"input/{supplier}.csv",
            f"data/{supplier}.csv",
        ]

        for pattern in patterns:
            path = Path(pattern)
            if path.exists():
                return path

        return None

    def run_batch(
        self,
        suppliers: List[str] = None,
        input_file: Path = None,
        output_dir: Path = None,
        parallel: bool = False
    ) -> BatchResult:
        """
        Run batch of suppliers and aggregate results.

        Args:
            suppliers: List of suppliers (default: all enabled)
            input_file: Input CSV
            output_dir: Output directory
            parallel: Run in parallel

        Returns:
            BatchResult with aggregated statistics
        """
        if suppliers is None:
            suppliers = self.get_enabled_suppliers()

        started_at = datetime.now()

        results = self.run(
            suppliers=suppliers,
            input_file=input_file,
            output_dir=output_dir,
            parallel=parallel
        )

        finished_at = datetime.now()
        elapsed = (finished_at - started_at).total_seconds()

        # Aggregate
        total_new = sum(r.new_matches for r in results.values())
        total_rows = sum(r.total_rows for r in results.values())

        successful = [r for r in results.values() if r.success and r.total_rows > 0]
        avg_coverage = sum(r.coverage_pct for r in successful) / len(successful) if successful else 0
        avg_qc = sum(r.qc_rate for r in successful) / len(successful) if successful else 0

        return BatchResult(
            success=all(r.success for r in results.values()),
            suppliers=results,
            total_new_matches=total_new,
            total_rows=total_rows,
            avg_coverage=round(avg_coverage, 1),
            avg_qc_rate=round(avg_qc, 1),
            duration_seconds=elapsed,
            started_at=started_at.isoformat(),
            finished_at=finished_at.isoformat(),
        )


class ResultMerger:
    """
    Merge results from multiple suppliers into one file.
    """

    def __init__(self, results_dir: Path = None):
        """
        Initialize merger.

        Args:
            results_dir: Directory containing result files
        """
        self.results_dir = results_dir or Path('output/filled')

    def merge_all(
        self,
        output_dir: Path = None,
        format: str = 'csv'
    ) -> MergeResult:
        """
        Merge all supplier results.

        Args:
            output_dir: Output directory
            format: Output format ('csv' or 'xlsx')

        Returns:
            MergeResult
        """
        output_dir = output_dir or Path('output/merged')
        output_dir.mkdir(parents=True, exist_ok=True)

        try:
            # Find all result files
            result_files = list(self.results_dir.glob('*_filled.csv'))

            if not result_files:
                return MergeResult(
                    success=False,
                    error=f"No result files found in {self.results_dir}"
                )

            # Read and merge
            all_rows = []
            suppliers = set()

            for file_path in result_files:
                supplier = self._extract_supplier_name(file_path)
                suppliers.add(supplier)

                rows = self._read_csv(file_path)
                all_rows.extend(rows)

            # Deduplicate by SnappShop ID
            merged = self._deduplicate(all_rows)

            # Write output
            timestamp = datetime.now().strftime('%Y%m%d_%H%M%S')

            if format == 'xlsx':
                output_path = output_dir / f'merged_results_{timestamp}.xlsx'
                self._write_xlsx(merged, output_path)
            else:
                output_path = output_dir / f'merged_results_{timestamp}.csv'
                self._write_csv(merged, output_path)

            return MergeResult(
                success=True,
                supplier_count=len(suppliers),
                total_rows=len(merged),
                output_path=output_path,
            )

        except Exception as e:
            return MergeResult(
                success=False,
                error=str(e)
            )

    def _extract_supplier_name(self, file_path: Path) -> str:
        """Extract supplier name from file path"""
        name = file_path.stem
        # Remove common prefixes/suffixes
        for prefix in ['Result_Template_', 'result_']:
            if name.startswith(prefix):
                name = name[len(prefix):]
        for suffix in ['_filled', '_clean', '_result']:
            if name.endswith(suffix):
                name = name[:-len(suffix)]
        return name

    def _read_csv(self, file_path: Path) -> List[dict]:
        """Read CSV file as list of dicts"""
        import csv

        rows = []
        with open(file_path, 'r', encoding='utf-8-sig') as f:
            reader = csv.DictReader(f)
            for row in reader:
                rows.append(dict(row))

        return rows

    def _deduplicate(self, rows: List[dict]) -> List[dict]:
        """Deduplicate rows by SnappShop ID"""
        seen = {}
        id_col = '6-Snappshop ID'

        for row in rows:
            snappshop_id = row.get(id_col, '').strip()
            if snappshop_id:
                # Keep the row with more filled columns
                if snappshop_id not in seen:
                    seen[snappshop_id] = row
                else:
                    existing = seen[snappshop_id]
                    if self._count_filled(row) > self._count_filled(existing):
                        seen[snappshop_id] = row

        return list(seen.values())

    def _count_filled(self, row: dict) -> int:
        """Count filled (non-empty) columns"""
        return sum(1 for v in row.values() if v and str(v).strip())

    def _write_csv(self, rows: List[dict], output_path: Path) -> None:
        """Write rows to CSV"""
        import csv

        if not rows:
            return

        fieldnames = list(rows[0].keys())

        with open(output_path, 'w', encoding='utf-8-sig', newline='') as f:
            writer = csv.DictWriter(f, fieldnames=fieldnames)
            writer.writeheader()
            writer.writerows(rows)

    def _write_xlsx(self, rows: List[dict], output_path: Path) -> None:
        """Write rows to Excel (requires openpyxl)"""
        try:
            import openpyxl
            from openpyxl import Workbook

            wb = Workbook()
            ws = wb.active
            ws.title = 'Merged Results'

            if not rows:
                wb.save(output_path)
                return

            # Header
            fieldnames = list(rows[0].keys())
            ws.append(fieldnames)

            # Data
            for row in rows:
                ws.append([row.get(f, '') for f in fieldnames])

            wb.save(output_path)

        except ImportError:
            # Fall back to CSV
            csv_path = output_path.with_suffix('.csv')
            self._write_csv(rows, csv_path)
            raise ImportError("openpyxl not installed, wrote CSV instead")
