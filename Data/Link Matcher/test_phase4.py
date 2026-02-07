"""
Phase 4 Test Script - Quality & Reporting Dashboard

Tests the reporting system:
1. Report Generator
2. Dashboard Builder
3. History Tracker
4. Module exports
"""

import sys
import os
import tempfile
from pathlib import Path
from datetime import datetime

# Add link_matcher to path
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))


def test_imports():
    """Test that all Phase 4 modules can be imported"""
    print("\n" + "=" * 60)
    print("TEST 1: Module Imports")
    print("=" * 60)

    try:
        from link_matcher.reports import (
            ReportGenerator,
            ReportSummary,
            SupplierStats,
            DashboardBuilder,
            HistoryTracker,
            RunRecord,
            TrendPoint,
        )
        print("\n[OK] All Phase 4 modules imported successfully")

        print(f"\nClasses available:")
        print(f"  - ReportGenerator")
        print(f"  - ReportSummary, SupplierStats")
        print(f"  - DashboardBuilder")
        print(f"  - HistoryTracker, RunRecord, TrendPoint")

        return True
    except ImportError as e:
        print(f"\n[X] Import error: {e}")
        import traceback
        traceback.print_exc()
        return False


def test_supplier_stats():
    """Test SupplierStats dataclass"""
    print("\n" + "=" * 60)
    print("TEST 2: SupplierStats")
    print("=" * 60)

    from link_matcher.reports import SupplierStats

    stats = SupplierStats(
        supplier='technolife',
        name='Technolife',
        total_rows=1000,
        already_filled=500,
        new_matches=300,
        no_match=200,
        coverage_pct=80.0,
        qc_passed=280,
        qc_failed=20,
        qc_rate=93.3,
        avg_score=85.5,
        high_confidence=200,
        medium_confidence=80,
        low_confidence=20,
        issues_by_type={'broken_link': 10, 'wrong_category': 10},
    )

    print(f"\nSupplierStats created:")
    print(f"  Supplier: {stats.supplier}")
    print(f"  Name: {stats.name}")
    print(f"  Total rows: {stats.total_rows}")
    print(f"  Coverage: {stats.coverage_pct}%")
    print(f"  QC Rate: {stats.qc_rate}%")

    # Test to_dict
    d = stats.to_dict()
    print(f"\nto_dict() keys: {len(d)}")
    assert 'supplier' in d
    assert 'coverage_pct' in d

    print("\n[OK] SupplierStats tests passed")
    return True


def test_report_summary():
    """Test ReportSummary dataclass"""
    print("\n" + "=" * 60)
    print("TEST 3: ReportSummary")
    print("=" * 60)

    from link_matcher.reports import ReportSummary, SupplierStats

    summary = ReportSummary(
        generated_at=datetime.now().isoformat(),
        total_suppliers=3,
        total_rows=3000,
        total_filled=2400,
        total_new_fills=900,
        total_coverage_pct=80.0,
        avg_qc_rate=92.5,
    )

    # Add supplier stats
    summary.suppliers.append(SupplierStats(
        supplier='technolife',
        name='Technolife',
        total_rows=1000,
        coverage_pct=85.0,
    ))
    summary.suppliers.append(SupplierStats(
        supplier='digikala',
        name='Digikala',
        total_rows=1500,
        coverage_pct=78.0,
    ))

    summary.issues_summary = {'broken_link': 20, 'mismatch': 10}

    print(f"\nReportSummary created:")
    print(f"  Generated at: {summary.generated_at}")
    print(f"  Total suppliers: {summary.total_suppliers}")
    print(f"  Total rows: {summary.total_rows}")
    print(f"  Coverage: {summary.total_coverage_pct}%")
    print(f"  Suppliers in list: {len(summary.suppliers)}")

    # Test to_dict
    d = summary.to_dict()
    print(f"\nto_dict() keys: {list(d.keys())}")
    assert 'suppliers' in d
    assert len(d['suppliers']) == 2

    print("\n[OK] ReportSummary tests passed")
    return True


def test_report_generator():
    """Test ReportGenerator"""
    print("\n" + "=" * 60)
    print("TEST 4: ReportGenerator")
    print("=" * 60)

    from link_matcher.reports import ReportGenerator, ReportSummary, SupplierStats

    generator = ReportGenerator()

    # Create a mock summary
    summary = ReportSummary(
        generated_at=datetime.now().isoformat(),
        total_suppliers=2,
        total_rows=2500,
        total_filled=2000,
        total_new_fills=500,
        total_coverage_pct=80.0,
        avg_qc_rate=95.0,
    )
    summary.suppliers = [
        SupplierStats(
            supplier='technolife',
            name='Technolife',
            total_rows=1000,
            already_filled=600,
            new_matches=300,
            no_match=100,
            coverage_pct=90.0,
            qc_rate=96.0,
            avg_score=88.0,
            high_confidence=250,
            medium_confidence=40,
            low_confidence=10,
        ),
        SupplierStats(
            supplier='digikala',
            name='Digikala',
            total_rows=1500,
            already_filled=800,
            new_matches=200,
            no_match=500,
            coverage_pct=66.7,
            qc_rate=94.0,
            avg_score=82.0,
            high_confidence=150,
            medium_confidence=30,
            low_confidence=20,
        ),
    ]
    summary.issues_summary = {'broken_link': 15, 'wrong_category': 8, 'low_score': 5}

    # Test text report
    text_report = generator.generate_text_report(summary)
    print(f"\nText report generated: {len(text_report)} chars")
    print("\nFirst 500 chars of text report:")
    print("-" * 40)
    print(text_report[:500])
    print("-" * 40)

    # Test JSON report
    json_report = generator.generate_json_report(summary)
    print(f"\nJSON report keys: {list(json_report.keys())}")

    # Test dashboard data
    dashboard_data = generator.get_dashboard_data(summary)
    print(f"\nDashboard data keys: {list(dashboard_data.keys())}")
    print(f"  Suppliers: {len(dashboard_data['suppliers'])}")
    print(f"  Issues: {len(dashboard_data['issues'])}")

    print("\n[OK] ReportGenerator tests passed")
    return True


def test_dashboard_builder():
    """Test DashboardBuilder"""
    print("\n" + "=" * 60)
    print("TEST 5: DashboardBuilder")
    print("=" * 60)

    from link_matcher.reports import DashboardBuilder, ReportSummary, SupplierStats

    builder = DashboardBuilder()

    # Create mock summary
    summary = ReportSummary(
        generated_at=datetime.now().isoformat(),
        total_suppliers=2,
        total_rows=2500,
        total_filled=2000,
        total_new_fills=500,
        total_coverage_pct=80.0,
        avg_qc_rate=95.0,
    )
    summary.suppliers = [
        SupplierStats(
            supplier='technolife',
            name='Technolife',
            total_rows=1000,
            new_matches=300,
            coverage_pct=90.0,
            qc_rate=96.0,
            avg_score=88.0,
        ),
        SupplierStats(
            supplier='digikala',
            name='Digikala',
            total_rows=1500,
            new_matches=200,
            coverage_pct=66.7,
            qc_rate=94.0,
            avg_score=82.0,
        ),
    ]
    summary.issues_summary = {'broken_link': 15, 'wrong_category': 8}

    # Create temp directory for output
    with tempfile.TemporaryDirectory() as tmpdir:
        output_path = Path(tmpdir) / 'dashboard.html'

        # Build dashboard
        result_path = builder.build(summary, output_path=output_path)

        print(f"\nDashboard built: {result_path}")
        print(f"  File exists: {result_path.exists()}")

        if result_path.exists():
            content = result_path.read_text(encoding='utf-8')
            print(f"  File size: {len(content)} bytes")
            print(f"  Contains HTML: {'<!DOCTYPE html>' in content}")
            print(f"  Contains Chart.js: {'Chart' in content}")
            print(f"  Contains supplier data: {'technolife' in content.lower()}")

    print("\n[OK] DashboardBuilder tests passed")
    return True


def test_history_tracker():
    """Test HistoryTracker"""
    print("\n" + "=" * 60)
    print("TEST 6: HistoryTracker")
    print("=" * 60)

    from link_matcher.reports import HistoryTracker, ReportSummary, SupplierStats

    # Use temp file for history
    with tempfile.NamedTemporaryFile(mode='w', suffix='.json', delete=False) as f:
        f.write('{}')
        temp_history = Path(f.name)

    try:
        tracker = HistoryTracker(history_file=temp_history)

        print(f"\nInitial runs: {len(tracker.runs)}")

        # Create mock summary
        summary = ReportSummary(
            generated_at=datetime.now().isoformat(),
            total_suppliers=2,
            total_rows=2500,
            total_filled=2000,
            total_new_fills=500,
            total_coverage_pct=80.0,
            avg_qc_rate=95.0,
        )
        summary.suppliers = [
            SupplierStats(
                supplier='technolife',
                name='Technolife',
                total_rows=1000,
                new_matches=300,
                coverage_pct=90.0,
                qc_rate=96.0,
            ),
        ]

        # Record run
        record = tracker.record_run(summary, duration_seconds=15.5)
        print(f"\nRecorded run: {record.run_id}")
        print(f"  Coverage: {record.coverage_pct}%")
        print(f"  New fills: {record.total_new_fills}")

        # Record another run
        summary.total_coverage_pct = 82.0
        summary.total_new_fills = 600
        record2 = tracker.record_run(summary, duration_seconds=12.0)

        print(f"\nRecorded second run: {record2.run_id}")
        print(f"  Runs in tracker: {len(tracker.runs)}")

        # Test trends
        coverage_trend = tracker.get_coverage_trend(days=30)
        print(f"\nCoverage trend points: {len(coverage_trend)}")

        # Test all trends
        all_trends = tracker.get_all_trends(days=30)
        print(f"All trends keys: {list(all_trends.keys())}")

        # Test statistics
        stats = tracker.get_statistics()
        print(f"\nStatistics:")
        print(f"  Run count: {stats['run_count']}")
        print(f"  Current coverage: {stats['coverage']['current']}%")
        print(f"  Coverage improvement: {stats['coverage']['improvement']:+.1f}%")

        # Test report
        report = tracker.generate_report()
        print(f"\nHistory report: {len(report)} chars")

        # Test compare
        compare = tracker.compare_runs(record.run_id, record2.run_id)
        print(f"\nComparison delta coverage: {compare['deltas']['coverage_pct']:+.1f}%")

        # Clean up
        temp_history.unlink()

    except Exception as e:
        print(f"\n[X] Error: {e}")
        import traceback
        traceback.print_exc()
        return False

    print("\n[OK] HistoryTracker tests passed")
    return True


def test_integration():
    """Test integration between components"""
    print("\n" + "=" * 60)
    print("TEST 7: Integration")
    print("=" * 60)

    from link_matcher.reports import (
        ReportGenerator,
        DashboardBuilder,
        HistoryTracker,
        ReportSummary,
        SupplierStats,
    )

    # Create temp directory
    with tempfile.TemporaryDirectory() as tmpdir:
        tmpdir = Path(tmpdir)
        history_file = tmpdir / 'history.json'

        # Initialize components
        generator = ReportGenerator()
        builder = DashboardBuilder()
        tracker = HistoryTracker(history_file=history_file)

        # Create summary
        summary = ReportSummary(
            generated_at=datetime.now().isoformat(),
            total_suppliers=3,
            total_rows=5000,
            total_filled=4000,
            total_new_fills=1000,
            total_coverage_pct=80.0,
            avg_qc_rate=92.0,
        )
        summary.suppliers = [
            SupplierStats(supplier='supplier1', name='Supplier 1', total_rows=2000, coverage_pct=85.0, qc_rate=95.0),
            SupplierStats(supplier='supplier2', name='Supplier 2', total_rows=2000, coverage_pct=75.0, qc_rate=90.0),
            SupplierStats(supplier='supplier3', name='Supplier 3', total_rows=1000, coverage_pct=80.0, qc_rate=91.0),
        ]
        summary.issues_summary = {'issue1': 20, 'issue2': 10}

        # Record run
        tracker.record_run(summary, duration_seconds=30.0)

        # Get trends for dashboard
        trends = tracker.get_all_trends(days=30)

        # Build dashboard with trends
        dashboard_path = tmpdir / 'dashboard.html'
        builder.build(summary, trends=trends, output_path=dashboard_path)

        # Generate reports
        text_report = generator.generate_text_report(summary, output_path=tmpdir / 'report.txt')
        json_report = generator.generate_json_report(summary, output_path=tmpdir / 'report.json')

        # Export history
        csv_path = tracker.export_csv(tmpdir / 'history.csv')

        print(f"\nGenerated files:")
        for f in tmpdir.iterdir():
            print(f"  - {f.name}: {f.stat().st_size} bytes")

        # Verify all files exist
        assert dashboard_path.exists(), "Dashboard not created"
        assert (tmpdir / 'report.txt').exists(), "Text report not created"
        assert (tmpdir / 'report.json').exists(), "JSON report not created"
        assert csv_path.exists(), "CSV export not created"

    print("\n[OK] Integration tests passed")
    return True


def main():
    """Run all tests"""
    print("=" * 60)
    print("Phase 4 Test Suite - Quality & Reporting Dashboard")
    print("=" * 60)

    tests = [
        ("Module Imports", test_imports),
        ("SupplierStats", test_supplier_stats),
        ("ReportSummary", test_report_summary),
        ("ReportGenerator", test_report_generator),
        ("DashboardBuilder", test_dashboard_builder),
        ("HistoryTracker", test_history_tracker),
        ("Integration", test_integration),
    ]

    results = []
    for name, test_func in tests:
        try:
            passed = test_func()
            results.append((name, passed, None))
        except Exception as e:
            results.append((name, False, str(e)))
            import traceback
            traceback.print_exc()

    # Summary
    print("\n" + "=" * 60)
    print("TEST SUMMARY")
    print("=" * 60)

    passed = sum(1 for _, p, _ in results if p)
    total = len(results)

    for name, p, error in results:
        status = "[OK] PASS" if p else "[X] FAIL"
        print(f"  {status}: {name}")
        if error:
            print(f"         Error: {error}")

    print(f"\nTotal: {passed}/{total} passed")
    print("=" * 60)

    return passed == total


if __name__ == '__main__':
    success = main()
    sys.exit(0 if success else 1)
