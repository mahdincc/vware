"""
VWare Link Matcher CLI

Command-line interface for running link matchers,
fetching sitemaps, generating reports, and more.

Usage:
    python cli.py run -s technolife
    python cli.py run --all --parallel
    python cli.py fetch-sitemap --all
    python cli.py dashboard
    python cli.py status
"""

import sys
import os
from pathlib import Path
from datetime import datetime
from typing import List, Optional
import json

# Add package to path
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

# Optional click import
try:
    import click
    HAS_CLICK = True
except ImportError:
    HAS_CLICK = False


def require_click():
    """Check if click is available"""
    if not HAS_CLICK:
        print("Error: click package is required for CLI")
        print("Install with: pip install click")
        sys.exit(1)


# Only define CLI if click is available
if HAS_CLICK:

    @click.group()
    @click.version_option(version='2.0.0', prog_name='link-matcher')
    def cli():
        """VWare Link Matcher CLI

        Run link matchers, fetch sitemaps, generate reports, and more.
        """
        pass

    @cli.command()
    @click.option('--supplier', '-s', help='Supplier name (or "all" for all suppliers)')
    @click.option('--all', 'run_all', is_flag=True, help='Run all enabled suppliers')
    @click.option('--parallel', '-p', is_flag=True, help='Run suppliers in parallel')
    @click.option('--input', '-i', 'input_file', type=click.Path(exists=True),
                  help='Input CSV file (default: auto-detect)')
    @click.option('--output', '-o', 'output_dir', type=click.Path(),
                  help='Output directory (default: output/)')
    @click.option('--dry-run', is_flag=True, help='Show what would be done without executing')
    def run(supplier: str, run_all: bool, parallel: bool,
            input_file: str, output_dir: str, dry_run: bool):
        """Run link matcher for supplier(s).

        Examples:

            python cli.py run -s technolife

            python cli.py run --all --parallel

            python cli.py run -s farnaa -i data/input.csv -o output/
        """
        from link_matcher.automation.runner import BatchRunner

        runner = BatchRunner()

        # Determine suppliers
        if run_all:
            suppliers = runner.get_enabled_suppliers()
        elif supplier:
            if supplier.lower() == 'all':
                suppliers = runner.get_enabled_suppliers()
            else:
                suppliers = [s.strip() for s in supplier.split(',')]
        else:
            click.echo("Error: Specify --supplier or --all")
            sys.exit(1)

        click.echo(f"\nLink Matcher - Running {len(suppliers)} supplier(s)")
        click.echo("=" * 50)

        if dry_run:
            click.echo("\n[DRY RUN] Would run:")
            for s in suppliers:
                click.echo(f"  - {s}")
            return

        # Run matching
        input_path = Path(input_file) if input_file else None
        out_path = Path(output_dir) if output_dir else Path('output')

        results = runner.run(
            suppliers=suppliers,
            input_file=input_path,
            output_dir=out_path,
            parallel=parallel
        )

        # Print summary
        click.echo("\n" + "=" * 50)
        click.echo("RESULTS SUMMARY")
        click.echo("=" * 50)

        total_new = 0
        for name, result in results.items():
            status = click.style("OK", fg='green') if result.success else click.style("FAIL", fg='red')
            click.echo(f"  {name}: {status}")
            if result.success:
                click.echo(f"    New matches: {result.new_matches}")
                click.echo(f"    Coverage: {result.coverage_pct}%")
                total_new += result.new_matches
            else:
                click.echo(f"    Error: {result.error}")

        click.echo(f"\nTotal new matches: {total_new}")

    @cli.command()
    @click.option('--supplier', '-s', help='Supplier name (or "all")')
    @click.option('--all', 'fetch_all', is_flag=True, help='Fetch all suppliers')
    @click.option('--stale-only', is_flag=True, help='Only fetch stale sitemaps')
    @click.option('--output', '-o', 'output_dir', type=click.Path(),
                  help='Output directory for sitemaps')
    @click.option('--format', 'out_format', type=click.Choice(['xml', 'json', 'txt']),
                  default='xml', help='Output format')
    def fetch_sitemap(supplier: str, fetch_all: bool, stale_only: bool,
                      output_dir: str, out_format: str):
        """Fetch fresh sitemaps from supplier websites.

        Examples:

            python cli.py fetch-sitemap -s technolife

            python cli.py fetch-sitemap --all

            python cli.py fetch-sitemap --stale-only
        """
        from link_matcher.sitemap import SitemapFetcher, SitemapScheduler

        fetcher = SitemapFetcher()
        scheduler = SitemapScheduler()

        # Determine suppliers
        if stale_only:
            suppliers = scheduler.get_stale_suppliers()
            if not suppliers:
                click.echo("No stale sitemaps found.")
                return
        elif fetch_all:
            suppliers = list(fetcher.sources.keys())
        elif supplier:
            if supplier.lower() == 'all':
                suppliers = list(fetcher.sources.keys())
            else:
                suppliers = [s.strip() for s in supplier.split(',')]
        else:
            click.echo("Error: Specify --supplier, --all, or --stale-only")
            sys.exit(1)

        click.echo(f"\nFetching sitemaps for {len(suppliers)} supplier(s)")
        click.echo("=" * 50)

        # Use sync fetching
        results = fetcher.fetch_sync(suppliers)

        out_path = Path(output_dir) if output_dir else Path('sitemaps')
        out_path.mkdir(parents=True, exist_ok=True)

        for name, result in results.items():
            if result.success:
                status = click.style(f"OK ({result.url_count} URLs)", fg='green')
                click.echo(f"  {name}: {status}")

                # Save result
                saved_path = fetcher.save_result(result, out_path, format=out_format)
                click.echo(f"    Saved to: {saved_path}")

                # Record update
                scheduler.record_update(
                    name,
                    url_count=result.url_count,
                    fetch_time=result.fetch_time
                )
            else:
                status = click.style("FAIL", fg='red')
                click.echo(f"  {name}: {status}")
                click.echo(f"    Error: {result.error}")

    @cli.command()
    @click.option('--output', '-o', 'output_path', type=click.Path(),
                  help='Output path for dashboard HTML')
    @click.option('--open', 'open_browser', is_flag=True, help='Open dashboard in browser')
    @click.option('--json', 'json_only', is_flag=True, help='Output JSON data only')
    def dashboard(output_path: str, open_browser: bool, json_only: bool):
        """Generate HTML dashboard from latest results.

        Examples:

            python cli.py dashboard

            python cli.py dashboard --open

            python cli.py dashboard -o reports/dashboard.html
        """
        from link_matcher.reports import ReportGenerator, DashboardBuilder, HistoryTracker

        click.echo("\nGenerating dashboard...")

        # Load latest results (from history or generate mock)
        tracker = HistoryTracker()
        latest = tracker.get_latest_run()

        if not latest:
            click.echo("No run history found. Run matching first.")
            click.echo("  python cli.py run --all")
            return

        # Get trends
        trends = tracker.get_all_trends(days=30)

        if json_only:
            # Output JSON data
            data = {
                'generated_at': datetime.now().isoformat(),
                'latest_run': latest.to_dict(),
                'trends': trends,
                'statistics': tracker.get_statistics(),
            }
            click.echo(json.dumps(data, indent=2, ensure_ascii=False))
            return

        # Build dashboard
        from link_matcher.reports import ReportSummary, SupplierStats

        # Reconstruct summary from latest run
        summary = ReportSummary(
            generated_at=latest.timestamp,
            total_suppliers=latest.supplier_count,
            total_rows=latest.total_rows,
            total_filled=latest.total_filled,
            total_new_fills=latest.total_new_fills,
            total_coverage_pct=latest.coverage_pct,
            avg_qc_rate=latest.avg_qc_rate,
        )

        # Add supplier stats
        for key, data in latest.suppliers.items():
            summary.suppliers.append(SupplierStats(
                supplier=key,
                name=data.get('name', key.title()),
                total_rows=data.get('total_rows', 0),
                new_matches=data.get('new_matches', 0),
                coverage_pct=data.get('coverage_pct', 0),
                qc_rate=data.get('qc_rate', 0),
                avg_score=data.get('avg_score', 0),
            ))

        builder = DashboardBuilder()
        out = Path(output_path) if output_path else Path('output/reports/dashboard.html')

        result_path = builder.build(summary, trends=trends, output_path=out)
        click.echo(f"Dashboard generated: {result_path}")

        if open_browser:
            import webbrowser
            webbrowser.open(f'file://{result_path.absolute()}')

    @cli.command()
    @click.option('--verbose', '-v', is_flag=True, help='Show detailed status')
    def status(verbose: bool):
        """Show status of all suppliers.

        Examples:

            python cli.py status

            python cli.py status -v
        """
        from link_matcher.sitemap import SitemapScheduler
        from link_matcher.config import ConfigLoader

        click.echo("\nLink Matcher Status")
        click.echo("=" * 60)

        # Load config
        config_path = Path('config/suppliers.json')
        if config_path.exists():
            loader = ConfigLoader(Path('config'))
            suppliers = loader.load_suppliers()
            enabled = [k for k, v in suppliers.items() if v.get('enabled', True)]
            click.echo(f"\nConfigured suppliers: {len(suppliers)}")
            click.echo(f"Enabled: {len(enabled)}")
        else:
            click.echo("\nNo config/suppliers.json found")
            enabled = []

        # Sitemap status
        scheduler = SitemapScheduler()
        stale = scheduler.get_stale_suppliers()

        click.echo(f"\nSitemap Status:")
        click.echo(f"  Stale (need refresh): {len(stale)}")

        if verbose and stale:
            click.echo("  Stale suppliers:")
            for s in stale[:10]:
                click.echo(f"    - {s}")
            if len(stale) > 10:
                click.echo(f"    ... and {len(stale) - 10} more")

        # History status
        from link_matcher.reports import HistoryTracker
        tracker = HistoryTracker()
        stats = tracker.get_statistics()

        if stats.get('run_count', 0) > 0:
            click.echo(f"\nRun History:")
            click.echo(f"  Total runs: {stats['run_count']}")
            click.echo(f"  Last run: {stats['last_run']}")
            click.echo(f"  Current coverage: {stats['coverage']['current']}%")
            click.echo(f"  Coverage improvement: {stats['coverage']['improvement']:+.1f}%")
        else:
            click.echo("\nNo run history found")

        if verbose:
            click.echo("\n" + scheduler.get_update_report())

    @cli.command()
    @click.option('--output', '-o', 'output_dir', type=click.Path(),
                  help='Output directory for merged file')
    @click.option('--format', 'out_format', type=click.Choice(['csv', 'xlsx']),
                  default='csv', help='Output format')
    def merge(output_dir: str, out_format: str):
        """Merge all supplier results into one file.

        Examples:

            python cli.py merge

            python cli.py merge -o output/merged/
        """
        click.echo("\nMerging results...")

        from link_matcher.automation.runner import ResultMerger

        merger = ResultMerger()
        out_path = Path(output_dir) if output_dir else Path('output/merged')

        result = merger.merge_all(
            output_dir=out_path,
            format=out_format
        )

        if result.success:
            click.echo(f"Merged {result.supplier_count} suppliers")
            click.echo(f"Total rows: {result.total_rows}")
            click.echo(f"Output: {result.output_path}")
        else:
            click.echo(f"Merge failed: {result.error}")

    @cli.command()
    @click.option('--format', 'out_format', type=click.Choice(['text', 'json']),
                  default='text', help='Output format')
    @click.option('--days', type=int, default=30, help='Number of days for trends')
    def report(out_format: str, days: int):
        """Generate summary report from run history.

        Examples:

            python cli.py report

            python cli.py report --format json --days 7
        """
        from link_matcher.reports import HistoryTracker

        tracker = HistoryTracker()

        if out_format == 'json':
            data = {
                'statistics': tracker.get_statistics(),
                'trends': tracker.get_all_trends(days=days),
                'recent_runs': [r.to_dict() for r in tracker.get_runs(limit=10)],
            }
            click.echo(json.dumps(data, indent=2, ensure_ascii=False))
        else:
            click.echo(tracker.generate_report())

    @cli.command('list-suppliers')
    def list_suppliers():
        """List all configured suppliers."""
        from link_matcher.config import ConfigLoader

        config_path = Path('config')
        if not config_path.exists():
            click.echo("No config directory found")
            return

        loader = ConfigLoader(config_path)

        try:
            suppliers = loader.load_suppliers()
        except FileNotFoundError:
            click.echo("No suppliers.json found")
            return

        click.echo("\nConfigured Suppliers")
        click.echo("=" * 60)

        for key, config in sorted(suppliers.items()):
            enabled = config.get('enabled', True)
            status = click.style("enabled", fg='green') if enabled else click.style("disabled", fg='red')
            name = config.get('name', key.title())
            click.echo(f"  {key}: {name} [{status}]")

        click.echo(f"\nTotal: {len(suppliers)} suppliers")

    @cli.command('validate-config')
    def validate_config():
        """Validate all configuration files."""
        from link_matcher.config import ConfigLoader

        click.echo("\nValidating configuration...")
        click.echo("=" * 50)

        config_path = Path('config')
        if not config_path.exists():
            click.echo(click.style("Error: config directory not found", fg='red'))
            return

        loader = ConfigLoader(config_path)
        errors = []

        # Check suppliers.json
        try:
            suppliers = loader.load_suppliers()
            click.echo(f"  suppliers.json: {click.style('OK', fg='green')} ({len(suppliers)} suppliers)")
        except Exception as e:
            click.echo(f"  suppliers.json: {click.style('ERROR', fg='red')}")
            errors.append(f"suppliers.json: {e}")

        # Check brands.json
        try:
            brands = loader.load_brands()
            click.echo(f"  brands.json: {click.style('OK', fg='green')} ({len(brands.aliases)} aliases)")
        except Exception as e:
            click.echo(f"  brands.json: {click.style('ERROR', fg='red')}")
            errors.append(f"brands.json: {e}")

        # Check categories.json
        try:
            categories = loader.load_categories()
            click.echo(f"  categories.json: {click.style('OK', fg='green')} ({len(categories.major_categories)} categories)")
        except Exception as e:
            click.echo(f"  categories.json: {click.style('ERROR', fg='red')}")
            errors.append(f"categories.json: {e}")

        # Check filters.json
        try:
            filters = loader.load_filters()
            click.echo(f"  filters.json: {click.style('OK', fg='green')} ({len(filters.noise_tokens)} noise tokens)")
        except Exception as e:
            click.echo(f"  filters.json: {click.style('ERROR', fg='red')}")
            errors.append(f"filters.json: {e}")

        # Check sitemaps.json
        try:
            sitemaps_path = config_path / 'sitemaps.json'
            if sitemaps_path.exists():
                with open(sitemaps_path, 'r', encoding='utf-8') as f:
                    sitemaps = json.load(f)
                sources = sitemaps.get('sources', {})
                click.echo(f"  sitemaps.json: {click.style('OK', fg='green')} ({len(sources)} sources)")
            else:
                click.echo(f"  sitemaps.json: {click.style('MISSING', fg='yellow')}")
        except Exception as e:
            click.echo(f"  sitemaps.json: {click.style('ERROR', fg='red')}")
            errors.append(f"sitemaps.json: {e}")

        if errors:
            click.echo(f"\n{len(errors)} error(s) found:")
            for err in errors:
                click.echo(f"  - {err}")
        else:
            click.echo(f"\n{click.style('All configurations valid!', fg='green')}")


def main():
    """Main entry point"""
    require_click()
    cli()


if __name__ == '__main__':
    main()
