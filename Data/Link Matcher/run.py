#!/usr/bin/env python
"""
VWare Link Matcher - Main Entry Point

Quick usage:
    python run.py                    # Show help
    python run.py technolife         # Run single supplier
    python run.py --all              # Run all suppliers
    python run.py --status           # Show status

For full CLI:
    python cli.py --help
"""

import sys
import os
from pathlib import Path
from datetime import datetime

# Add package to path
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))


def print_header():
    """Print application header"""
    print("=" * 60)
    print("VWare Link Matcher v2.0")
    print("=" * 60)


def print_help():
    """Print usage help"""
    print("""
Usage:
    python run.py <supplier>         Run matcher for single supplier
    python run.py --all              Run all enabled suppliers
    python run.py --status           Show system status
    python run.py --help             Show this help

Examples:
    python run.py technolife         Match Technolife products
    python run.py farnaa,lipak       Match multiple suppliers
    python run.py --all --parallel   Run all in parallel

For full CLI with all options:
    python cli.py --help

Available suppliers:
    technolife, farnaa, lipak, zitro, mobile140, digikala,
    gooshishop, kalamik, avaneed, hamrahseeb, gooshiplaza,
    19kala, kalatik, barsamgd
""")


def show_status():
    """Show system status"""
    print("\nSystem Status")
    print("-" * 40)

    # Check config
    config_path = Path('config')
    if config_path.exists():
        config_files = list(config_path.glob('*.json'))
        print(f"Config files: {len(config_files)}")
    else:
        print("Config directory: NOT FOUND")

    # Check sitemaps
    sitemap_path = Path('sitemaps')
    if sitemap_path.exists():
        sitemap_files = list(sitemap_path.glob('*.xml'))
        print(f"Sitemap files: {len(sitemap_files)}")
    else:
        print("Sitemaps directory: NOT FOUND")

    # Check output
    output_path = Path('output')
    if output_path.exists():
        result_files = list(output_path.glob('**/*_filled.csv'))
        print(f"Result files: {len(result_files)}")
    else:
        print("Output directory: NOT FOUND")

    # Run history
    try:
        from link_matcher.reports import HistoryTracker
        tracker = HistoryTracker()
        stats = tracker.get_statistics()

        if stats.get('run_count', 0) > 0:
            print(f"\nRun History:")
            print(f"  Total runs: {stats['run_count']}")
            print(f"  Last run: {stats.get('last_run', 'N/A')}")
            print(f"  Coverage: {stats['coverage']['current']}%")
        else:
            print("\nNo run history found")
    except ImportError:
        print("\nHistory tracking not available")

    # Sitemap status
    try:
        from link_matcher.sitemap import SitemapScheduler
        scheduler = SitemapScheduler()
        stale = scheduler.get_stale_suppliers()
        print(f"\nStale sitemaps: {len(stale)}")
    except ImportError:
        pass


def run_supplier(supplier: str, parallel: bool = False):
    """Run matcher for supplier(s)"""
    from link_matcher.automation import BatchRunner

    runner = BatchRunner()

    # Parse supplier list
    if supplier == 'all':
        suppliers = runner.get_enabled_suppliers()
    else:
        suppliers = [s.strip() for s in supplier.split(',')]

    print(f"\nRunning {len(suppliers)} supplier(s)...")
    print("-" * 40)

    start_time = datetime.now()

    # Progress callback
    def progress(name, current, total, status):
        print(f"  [{current}/{total}] {name}: {status}")

    results = runner.run(
        suppliers=suppliers,
        parallel=parallel,
        progress_callback=progress
    )

    elapsed = (datetime.now() - start_time).total_seconds()

    # Print summary
    print("\n" + "-" * 40)
    print("RESULTS")
    print("-" * 40)

    total_new = 0
    successful = 0

    for name, result in results.items():
        if result.success:
            successful += 1
            total_new += result.new_matches
            print(f"  {name}: {result.new_matches} new matches, {result.coverage_pct}% coverage")
        else:
            print(f"  {name}: FAILED - {result.error}")

    print(f"\nCompleted: {successful}/{len(results)}")
    print(f"Total new matches: {total_new}")
    print(f"Duration: {elapsed:.1f}s")

    # Record to history
    try:
        from link_matcher.reports import HistoryTracker, ReportSummary, SupplierStats

        summary = ReportSummary(
            generated_at=datetime.now().isoformat(),
            total_suppliers=len(results),
            total_new_fills=total_new,
        )

        for name, result in results.items():
            if result.success:
                summary.suppliers.append(SupplierStats(
                    supplier=name,
                    name=name.title(),
                    total_rows=result.total_rows,
                    new_matches=result.new_matches,
                    coverage_pct=result.coverage_pct,
                    qc_rate=result.qc_rate,
                ))
                summary.total_rows += result.total_rows

        if summary.total_rows > 0:
            filled = sum(s.new_matches for s in summary.suppliers)
            summary.total_coverage_pct = round(filled / summary.total_rows * 100, 1)

        tracker = HistoryTracker()
        tracker.record_run(summary, duration_seconds=elapsed)
        print("\nRun recorded to history")
    except ImportError:
        pass


def main():
    """Main entry point"""
    print_header()

    args = sys.argv[1:]

    if not args or '--help' in args or '-h' in args:
        print_help()
        return

    if '--status' in args or '-s' in args:
        show_status()
        return

    # Check for --all flag
    run_all = '--all' in args or '-a' in args
    parallel = '--parallel' in args or '-p' in args

    # Remove flags from args
    suppliers = [a for a in args if not a.startswith('-')]

    if run_all:
        run_supplier('all', parallel=parallel)
    elif suppliers:
        run_supplier(','.join(suppliers), parallel=parallel)
    else:
        print_help()


if __name__ == '__main__':
    main()
