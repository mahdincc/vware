# VWare Link Matcher

A production-grade system for matching SnappShop products to supplier product pages across 23+ Iranian e-commerce suppliers.

## Features

- **Cross-Supplier Correlation**: Match products using tokens from existing matched links
- **Multi-Gate Scoring**: Brand, storage, RAM, and category validation gates
- **Automated Sitemap Management**: Fetch, standardize, and schedule sitemap updates
- **Quality Control**: Automated QC with issue detection and reporting
- **HTML Dashboards**: Interactive dashboards with trend charts
- **CLI & Automation**: Full CLI with scheduling support

## Quick Start

### Installation

```bash
# Clone or navigate to the project
cd "D:\Games\V Ware\codex\VWare\Data\Link Matcher"

# Install dependencies
pip install -r requirements.txt

# Optional: Install click for full CLI
pip install click

# Optional: Install aiohttp for async sitemap fetching
pip install aiohttp
```

### Basic Usage

```bash
# Run matcher for a single supplier
python run.py technolife

# Run all suppliers
python run.py --all

# Run in parallel
python run.py --all --parallel

# Check status
python run.py --status
```

### CLI Usage

```bash
# Show all commands
python cli.py --help

# Run matcher
python cli.py run -s technolife
python cli.py run --all --parallel

# Fetch fresh sitemaps
python cli.py fetch-sitemap -s technolife
python cli.py fetch-sitemap --stale-only

# Generate dashboard
python cli.py dashboard
python cli.py dashboard --open

# Show status
python cli.py status -v

# Merge results
python cli.py merge

# Validate configuration
python cli.py validate-config
```

### Python API

```python
from link_matcher.core import LinkMatcher
from link_matcher.suppliers import SupplierRegistry

# Get supplier config
registry = SupplierRegistry()
config = registry.get_config('technolife')

# Run matcher
matcher = LinkMatcher(config)
result = matcher.run(input_csv, output_path)

print(f"New matches: {result.new_matches}")
print(f"Coverage: {result.coverage_pct}%")
```

## Project Structure

```
link_matcher/
├── core/                    # Core matching algorithms
│   ├── tokenizer.py         # Token extraction
│   ├── scorer.py            # Multi-gate scoring
│   ├── indexer.py           # Product index building
│   ├── matcher.py           # Main matching orchestrator
│   ├── qc.py                # Quality control
│   ├── cross_supplier.py    # Cross-supplier correlation
│   ├── correlation_scorer.py # Correlation scoring
│   └── hybrid_matcher.py    # Hybrid matching strategy
│
├── sitemap/                 # Sitemap management
│   ├── fetcher.py           # Fetch sitemaps from web
│   ├── standardizer.py      # Convert to standard format
│   ├── scheduler.py         # Update scheduling
│   ├── parser.py            # Format detection
│   └── loader.py            # File loading
│
├── suppliers/               # Supplier configurations
│   └── base.py              # SupplierConfig, SupplierRegistry
│
├── reports/                 # Reporting system
│   ├── generator.py         # Report generation
│   ├── dashboard.py         # HTML dashboard builder
│   └── tracker.py           # Historical tracking
│
├── automation/              # CLI & automation
│   ├── runner.py            # Batch runner
│   └── scheduler.py         # Task scheduler
│
├── config/                  # Configuration loader
│   └── loader.py            # ConfigLoader
│
└── utils/                   # Utilities
    ├── constants.py         # Shared constants
    ├── persian.py           # Persian text utilities
    └── csv_handler.py       # CSV handling

config/                      # JSON configuration files
├── suppliers.json           # Supplier configurations
├── brands.json              # Brand aliases and mappings
├── categories.json          # Category hints and mappings
├── filters.json             # Product filters
└── sitemaps.json            # Sitemap sources

docs/                        # Documentation
├── README.md                # This file
├── ARCHITECTURE.md          # System architecture
├── CONFIGURATION.md         # Configuration reference
├── CLI.md                   # CLI reference
└── API.md                   # Python API reference
```

## Supported Suppliers

| Supplier | Sitemap Format | Update Interval |
|----------|---------------|-----------------|
| Technolife | XML | 7 days |
| Digikala | XML | 3 days |
| Farnaa | Text | 5 days |
| Lipak | XML Index | 7 days |
| Zitro | XML | 7 days |
| Mobile140 | Text | 5 days |
| Gooshishop | XML | 7 days |
| Kalamik | XML | 7 days |
| Avaneed | XML | 7 days |
| Hamrahseeb | Text | 5 days |
| Gooshiplaza | XML | 7 days |
| 19kala | XML | 7 days |
| Kalatik | XML | 7 days |
| Barsamgd | Text | 7 days |
| ... | ... | ... |

## Configuration

All configuration is in JSON files under `config/`:

- **suppliers.json**: Supplier settings (columns, URL patterns, filters)
- **brands.json**: Brand aliases, Persian mappings, typo corrections
- **categories.json**: Category hints and mappings
- **filters.json**: Noise tokens, exclusion patterns
- **sitemaps.json**: Sitemap URLs and update intervals

See [CONFIGURATION.md](CONFIGURATION.md) for detailed reference.

## Scoring Algorithm

The matcher uses a multi-gate scoring system:

1. **Brand Gate**: Exact brand match required (+30 points)
2. **Token Matching**: Model, series, variant tokens (+40 max)
3. **Storage Gate**: Must match for Mobile/Tablet (+15 points)
4. **RAM Gate**: Must match for Mobile/Tablet (+10 points)
5. **Category Gate**: Cross-category matches rejected
6. **Cross-Supplier**: Correlation with existing links (+50 max)

Minimum score: 36 points

## Quality Control

Automated QC checks:

- Brand mismatch detection
- Storage/RAM specification validation
- Category cross-match detection
- URL format validation
- Duplicate detection
- Low score flagging

## Reports & Dashboards

```bash
# Generate HTML dashboard
python cli.py dashboard --open

# Generate text report
python cli.py report

# Generate JSON report
python cli.py report --format json
```

Dashboard includes:
- Overall coverage and QC metrics
- Per-supplier cards with trends
- Issue breakdown table
- Coverage trend charts

## Development

### Running Tests

```bash
# Test all phases
python test_phase0.py
python test_phase1.py
python test_phase2.py
python test_phase3.py
python test_phase4.py
python test_phase5.py
```

### Adding a New Supplier

1. Add configuration to `config/suppliers.json`
2. Add sitemap URL to `config/sitemaps.json`
3. Add any brand typos to `config/brands.json`
4. Test with: `python cli.py run -s new_supplier`

## License

Internal VWare tool. Not for public distribution.

## Related Skills

- **crawler-qa**: For validating crawler prices
- **data-quality-frameworks**: Data validation patterns
- **web-scraping**: Anti-bot handling for sitemap fetching
- **ecommerce-operations**: E-commerce data workflows
