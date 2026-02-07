# Python API Reference

This document describes the Python API for the VWare Link Matcher.

## Installation

```python
import sys
sys.path.insert(0, 'path/to/link_matcher')

from link_matcher.core import *
from link_matcher.sitemap import *
from link_matcher.reports import *
from link_matcher.automation import *
```

## Core Module

### Tokenizer

Extract tokens from URLs and text.

```python
from link_matcher.core import Tokenizer

tokenizer = Tokenizer()

# Tokenize a URL
result = tokenizer.tokenize_url(
    "https://technolife.com/product-12345/samsung-galaxy-s24-256gb"
)

print(result.brand)       # 'Samsung'
print(result.tokens)      # ['samsung', 'galaxy', 's24', '256gb']
print(result.storage_gb)  # 256
print(result.ram_gb)      # None
```

#### TokenResult

```python
@dataclass
class TokenResult:
    brand: Optional[str]
    tokens: List[str]
    storage_gb: Optional[int]
    ram_gb: Optional[int]
    category: Optional[str]
    raw_slug: str
```

### Scorer

Score matches using multi-gate system.

```python
from link_matcher.core import ProductScorer

scorer = ProductScorer()

# Score a candidate match
score = scorer.score(
    query_tokens=['samsung', 'galaxy', 's24', '256gb'],
    candidate_tokens=['samsung', 'galaxy', 's24', 'ultra', '256gb'],
    query_brand='Samsung',
    candidate_brand='Samsung',
    query_storage=256,
    candidate_storage=256,
    query_category='Mobile',
    candidate_category='Mobile'
)

print(score.total)      # 85
print(score.passed)     # True
print(score.breakdown)  # {'brand': 30, 'tokens': 35, 'storage': 15, ...}
print(score.rejections) # []
```

#### Score Constants

```python
ProductScorer.MIN_SCORE = 36
ProductScorer.SCORES = {
    'brand_exact': 30,
    'brand_subbrand': 25,
    'token_max': 40,
    'storage_exact': 15,
    'ram_exact': 10,
    'category_match': 5,
}
```

### Indexer

Build searchable product index.

```python
from link_matcher.core import ProductIndexer
from link_matcher.suppliers import SupplierRegistry

# Get supplier config
registry = SupplierRegistry()
config = registry.get_config('technolife')

# Build index
indexer = ProductIndexer(config)
index = indexer.build_index()

print(f"Products: {index.product_count}")
print(f"Unique tokens: {index.token_count}")

# Search by brand
samsung_urls = index.by_brand.get('Samsung', [])

# Search by token
galaxy_urls = index.by_token.get('galaxy', [])

# Get product info
info = index.products.get(url)
print(info['tokens'])
print(info['storage_gb'])
```

### LinkMatcher

Main matching orchestrator.

```python
from link_matcher.core import LinkMatcher
from link_matcher.suppliers import SupplierRegistry

registry = SupplierRegistry()
config = registry.get_config('technolife')

matcher = LinkMatcher(config)

# Run full pipeline
result = matcher.run(
    input_csv=Path('data/input.csv'),
    output_path=Path('output/filled.csv')
)

print(f"Total rows: {result.total_rows}")
print(f"New matches: {result.new_matches}")
print(f"Already filled: {result.already_filled}")
print(f"No match: {result.no_match}")
print(f"Coverage: {result.coverage_pct}%")
```

### QualityChecker

Validate matches and detect issues.

```python
from link_matcher.core import QualityChecker

qc = QualityChecker()

# Validate matches
result = qc.validate(matches)

print(f"Passed: {result.passed}")
print(f"Failed: {result.failed}")
print(f"Total checked: {result.total_checked}")
print(f"Issues: {len(result.issues)}")

# Get issues by type
for issue in result.issues:
    print(f"[{issue.severity}] {issue.issue_type}: {issue.message}")
```

#### QCIssue

```python
@dataclass
class QCIssue:
    snappshop_id: str
    issue_type: str
    severity: str  # 'ERROR', 'WARNING', 'INFO'
    message: str
    url: Optional[str]
    expected: Optional[str]
    actual: Optional[str]
```

### Cross-Supplier Correlation

```python
from link_matcher.core import CrossSupplierIndex, CorrelationScorer

# Build cross-supplier index from existing matches
cross_index = CrossSupplierIndex()
cross_index.build_from_csv(rows)

print(f"Products indexed: {len(cross_index.by_snappshop_id)}")

# Score using correlation
scorer = CorrelationScorer(cross_index)
result = scorer.score(
    snappshop_id='abc123',
    candidate_url='https://technolife.com/product/...',
    target_supplier='technolife'
)

print(f"Score: {result.score}")
print(f"Confidence: {result.confidence}")
print(f"Reasons: {result.reasons}")
```

### HybridMatcher

Combine direct and cross-supplier matching.

```python
from link_matcher.core import HybridMatcher

matcher = HybridMatcher(config, cross_index)

result = matcher.find_best_match(row, index)

print(f"Match: {result.match}")
print(f"Score: {result.score}")
print(f"Confidence: {result.confidence}")  # VERY_HIGH, HIGH, MEDIUM, LOW
print(f"Method: {result.method}")  # direct+cross_agree, cross_inferred, etc.
```

## Sitemap Module

### SitemapFetcher

Fetch sitemaps from web.

```python
from link_matcher.sitemap import SitemapFetcher

fetcher = SitemapFetcher()

# Sync fetching
results = fetcher.fetch_sync(['technolife', 'farnaa'])

for supplier, result in results.items():
    if result.success:
        print(f"{supplier}: {result.url_count} URLs")
    else:
        print(f"{supplier}: FAILED - {result.error}")

# Save result
fetcher.save_result(result, Path('sitemaps'), format='xml')
```

### SitemapStandardizer

Convert formats to standard XML.

```python
from link_matcher.sitemap import SitemapStandardizer

standardizer = SitemapStandardizer()

result = standardizer.standardize(
    input_path=Path('sitemap.txt'),
    output_path=Path('sitemap.xml'),
    supplier='farnaa'
)

print(f"Input format: {result.input_format.name}")
print(f"Input count: {result.input_count}")
print(f"Output count: {result.output_count}")
print(f"Filtered: {result.filtered_count}")
```

### SitemapScheduler

Track sitemap update schedules.

```python
from link_matcher.sitemap import SitemapScheduler

scheduler = SitemapScheduler()

# Check stale sitemaps
stale = scheduler.get_stale_suppliers()
print(f"Stale: {stale}")

# Record update
scheduler.record_update('technolife', url_count=12000, fetch_time=5.5)

# Get status
status = scheduler.get_status('technolife')
print(f"Last update: {status.last_update}")
print(f"Next update: {scheduler.get_next_update('technolife')}")

# Generate report
print(scheduler.get_update_report())
```

## Reports Module

### ReportGenerator

Generate text and JSON reports.

```python
from link_matcher.reports import ReportGenerator, ReportSummary, SupplierStats

generator = ReportGenerator()

# Create summary
summary = ReportSummary(
    generated_at=datetime.now().isoformat(),
    total_suppliers=5,
    total_rows=5000,
    total_coverage_pct=82.5,
)

# Add supplier stats
summary.suppliers.append(SupplierStats(
    supplier='technolife',
    name='Technolife',
    total_rows=1000,
    new_matches=150,
    coverage_pct=85.0,
))

# Generate text report
text = generator.generate_text_report(summary)
print(text)

# Generate JSON report
data = generator.generate_json_report(summary, Path('report.json'))

# Get dashboard data
dashboard_data = generator.get_dashboard_data(summary)
```

### DashboardBuilder

Build HTML dashboards.

```python
from link_matcher.reports import DashboardBuilder

builder = DashboardBuilder()

# Build dashboard
path = builder.build(
    summary=summary,
    trends=tracker.get_all_trends(),
    output_path=Path('dashboard.html')
)

print(f"Dashboard: {path}")
```

### HistoryTracker

Track run history and trends.

```python
from link_matcher.reports import HistoryTracker

tracker = HistoryTracker()

# Record run
record = tracker.record_run(summary, duration_seconds=30.0)
print(f"Run ID: {record.run_id}")

# Get trends
coverage_trend = tracker.get_coverage_trend(days=30)
for point in coverage_trend:
    print(f"{point.timestamp}: {point.value}%")

# Get all trends for dashboard
trends = tracker.get_all_trends(days=30)

# Get statistics
stats = tracker.get_statistics()
print(f"Runs: {stats['run_count']}")
print(f"Coverage improvement: {stats['coverage']['improvement']}")

# Compare runs
comparison = tracker.compare_runs(run_id_1, run_id_2)
print(f"Coverage delta: {comparison['deltas']['coverage_pct']}")

# Export to CSV
tracker.export_csv(Path('history.csv'))
```

## Automation Module

### BatchRunner

Run matchers for multiple suppliers.

```python
from link_matcher.automation import BatchRunner

runner = BatchRunner()

# Get enabled suppliers
suppliers = runner.get_enabled_suppliers()

# Run with progress callback
def progress(name, current, total, status):
    print(f"[{current}/{total}] {name}: {status}")

results = runner.run(
    suppliers=['technolife', 'farnaa'],
    parallel=True,
    progress_callback=progress
)

for name, result in results.items():
    print(f"{name}: {result.new_matches} new matches")

# Run batch with aggregation
batch = runner.run_batch(parallel=True)
print(f"Total new: {batch.total_new_matches}")
print(f"Avg coverage: {batch.avg_coverage}%")
```

### ResultMerger

Merge results from multiple suppliers.

```python
from link_matcher.automation import ResultMerger

merger = ResultMerger(results_dir=Path('output/filled'))

result = merger.merge_all(
    output_dir=Path('output/merged'),
    format='csv'
)

print(f"Suppliers: {result.supplier_count}")
print(f"Rows: {result.total_rows}")
print(f"Output: {result.output_path}")
```

### TaskScheduler

Schedule automated tasks.

```python
from link_matcher.automation import TaskScheduler, create_default_scheduler

# Create scheduler with defaults
scheduler = create_default_scheduler()

# Add custom task
scheduler.add_task(
    task_id='my_task',
    name='My Custom Task',
    func=my_function,
    schedule='0 3 * * *',  # 3 AM daily
    enabled=True
)

# Run task manually
result = scheduler.run_task('my_task')
print(f"Status: {result.status.value}")

# Start scheduler
scheduler.start()

# Stop scheduler
scheduler.stop()

# Get status
status = scheduler.get_status()
```

### TaskRunner

Simple task execution with tracking.

```python
from link_matcher.automation import TaskRunner

runner = TaskRunner()

# Run task
result = runner.run('my_task', my_function, arg1, arg2)

print(f"Status: {result.status.value}")
print(f"Duration: {result.duration_seconds}s")
print(f"Result: {result.result}")

# Get history
history = runner.get_history(limit=10)
```

## Configuration Module

### ConfigLoader

Load configuration from JSON files.

```python
from link_matcher.config import ConfigLoader

loader = ConfigLoader(Path('config'))

# Load all configs
brands = loader.load_brands()
categories = loader.load_categories()
filters = loader.load_filters()
suppliers = loader.load_suppliers()

# Access brand data
print(brands.aliases)       # {'samsung': 'Samsung', ...}
print(brands.persian_map)   # {'سامسونگ': 'Samsung', ...}
print(brands.subbrands)     # {'xiaomi': ['poco', 'redmi'], ...}

# Access category data
print(categories.major_categories)  # ['Mobile', 'Tablet', ...]
print(categories.hints_ordered)     # [{'hint': '...', 'category': '...'}]

# Access filter data
print(filters.noise_tokens)         # ['ir', 'com', ...]
print(filters.product_line_words)   # ['pro', 'plus', ...]
```

## Suppliers Module

### SupplierRegistry

Manage supplier configurations.

```python
from link_matcher.suppliers import SupplierRegistry

registry = SupplierRegistry()

# Get all suppliers
all_suppliers = registry.get_all()

# Get single supplier
config = registry.get_config('technolife')

print(f"Name: {config.name}")
print(f"Prefix: {config.url_prefix}")
print(f"Link column: {config.link_col}")
print(f"Color column: {config.color_col}")
```

### SupplierConfig

```python
@dataclass
class SupplierConfig:
    key: str
    name: str
    url_prefix: str
    link_col: str
    color_col: str
    sitemap_dir: str
    sitemap_pattern: str
    sitemap_format: str
    enabled: bool
```

## Error Handling

All modules use consistent error handling:

```python
from link_matcher.core import LinkMatcher

try:
    matcher = LinkMatcher(config)
    result = matcher.run(input_csv, output_path)
except FileNotFoundError as e:
    print(f"File not found: {e}")
except ValueError as e:
    print(f"Invalid data: {e}")
except Exception as e:
    print(f"Unexpected error: {e}")
```

## Type Hints

All public APIs use type hints:

```python
def run(
    self,
    input_csv: Path,
    output_path: Path,
    options: Optional[MatchOptions] = None
) -> MatchResult:
    ...
```

## Thread Safety

- `BatchRunner` uses `ThreadPoolExecutor` for parallel execution
- `HistoryTracker` uses file locking for concurrent access
- `TaskScheduler` is thread-safe when using APScheduler
