# CLI Reference

This document describes all CLI commands and options for the VWare Link Matcher.

## Installation

The CLI requires the `click` package:

```bash
pip install click
```

## Quick Start

```bash
# Show help
python cli.py --help

# Run matcher for single supplier
python cli.py run -s technolife

# Run all suppliers
python cli.py run --all

# Generate dashboard
python cli.py dashboard --open
```

## Commands

### run

Run link matcher for one or more suppliers.

```bash
python cli.py run [OPTIONS]
```

**Options:**

| Option | Short | Description |
|--------|-------|-------------|
| `--supplier` | `-s` | Supplier name (or "all") |
| `--all` | | Run all enabled suppliers |
| `--parallel` | `-p` | Run suppliers in parallel |
| `--input` | `-i` | Input CSV file path |
| `--output` | `-o` | Output directory |
| `--dry-run` | | Show what would be done |

**Examples:**

```bash
# Single supplier
python cli.py run -s technolife

# Multiple suppliers
python cli.py run -s technolife,farnaa,lipak

# All suppliers
python cli.py run --all

# Parallel execution
python cli.py run --all --parallel

# Custom input/output
python cli.py run -s technolife -i data/input.csv -o output/results/

# Dry run
python cli.py run --all --dry-run
```

**Output:**

```
Link Matcher - Running 3 supplier(s)
==================================================
  [1/3] technolife: started
  [1/3] technolife: completed
  [2/3] farnaa: started
  [2/3] farnaa: completed
  [3/3] lipak: started
  [3/3] lipak: completed

==================================================
RESULTS SUMMARY
==================================================
  technolife: OK
    New matches: 150
    Coverage: 85.2%
  farnaa: OK
    New matches: 80
    Coverage: 78.5%
  lipak: OK
    New matches: 65
    Coverage: 72.1%

Total new matches: 295
```

---

### fetch-sitemap

Fetch fresh sitemaps from supplier websites.

```bash
python cli.py fetch-sitemap [OPTIONS]
```

**Options:**

| Option | Short | Description |
|--------|-------|-------------|
| `--supplier` | `-s` | Supplier name (or "all") |
| `--all` | | Fetch all suppliers |
| `--stale-only` | | Only fetch stale sitemaps |
| `--output` | `-o` | Output directory |
| `--format` | | Output format: xml, json, txt |

**Examples:**

```bash
# Single supplier
python cli.py fetch-sitemap -s technolife

# All suppliers
python cli.py fetch-sitemap --all

# Only stale sitemaps
python cli.py fetch-sitemap --stale-only

# Save as JSON
python cli.py fetch-sitemap -s technolife --format json
```

**Output:**

```
Fetching sitemaps for 3 supplier(s)
==================================================
  technolife: OK (12,664 URLs)
    Saved to: sitemaps/technolife_urls_20260207_120000.xml
  farnaa: OK (8,432 URLs)
    Saved to: sitemaps/farnaa_urls_20260207_120005.xml
  lipak: FAIL
    Error: Connection timeout
```

---

### dashboard

Generate HTML dashboard from latest results.

```bash
python cli.py dashboard [OPTIONS]
```

**Options:**

| Option | Short | Description |
|--------|-------|-------------|
| `--output` | `-o` | Output path for HTML |
| `--open` | | Open dashboard in browser |
| `--json` | | Output JSON data only |

**Examples:**

```bash
# Generate dashboard
python cli.py dashboard

# Generate and open
python cli.py dashboard --open

# Custom output path
python cli.py dashboard -o reports/dashboard.html

# JSON data only
python cli.py dashboard --json
```

**Output:**

```
Generating dashboard...
Dashboard generated: output/reports/dashboard.html
```

---

### status

Show status of all suppliers and system.

```bash
python cli.py status [OPTIONS]
```

**Options:**

| Option | Short | Description |
|--------|-------|-------------|
| `--verbose` | `-v` | Show detailed status |

**Examples:**

```bash
# Basic status
python cli.py status

# Verbose status
python cli.py status -v
```

**Output:**

```
Link Matcher Status
============================================================

Configured suppliers: 23
Enabled: 20

Sitemap Status:
  Stale (need refresh): 5

Run History:
  Total runs: 15
  Last run: 2026-02-07T10:30:00
  Current coverage: 82.5%
  Coverage improvement: +3.2%
```

---

### merge

Merge all supplier results into one file.

```bash
python cli.py merge [OPTIONS]
```

**Options:**

| Option | Short | Description |
|--------|-------|-------------|
| `--output` | `-o` | Output directory |
| `--format` | | Output format: csv, xlsx |

**Examples:**

```bash
# Merge to CSV
python cli.py merge

# Merge to Excel
python cli.py merge --format xlsx

# Custom output directory
python cli.py merge -o output/merged/
```

**Output:**

```
Merging results...
Merged 15 suppliers
Total rows: 5,487
Output: output/merged/merged_results_20260207_120000.csv
```

---

### report

Generate summary report from run history.

```bash
python cli.py report [OPTIONS]
```

**Options:**

| Option | Short | Description |
|--------|-------|-------------|
| `--format` | | Output format: text, json |
| `--days` | | Number of days for trends (default: 30) |

**Examples:**

```bash
# Text report
python cli.py report

# JSON report
python cli.py report --format json

# Last 7 days
python cli.py report --days 7
```

**Output (text):**

```
============================================================
Run History Report
============================================================
Total Runs: 15
First Run: 2026-01-08T10:00:00
Last Run: 2026-02-07T10:30:00

COVERAGE
----------------------------------------
  Current: 82.5%
  Min: 75.2%
  Max: 85.1%
  Average: 80.3%
  Improvement: +7.3%

QC RATE
----------------------------------------
  Current: 96.5%
  Min: 94.2%
  Max: 98.1%
  Average: 96.0%
  Improvement: +2.3%
```

---

### list-suppliers

List all configured suppliers.

```bash
python cli.py list-suppliers
```

**Output:**

```
Configured Suppliers
============================================================
  19kala: 19kala [enabled]
  avaneed: Avaneed [enabled]
  barsamgd: Barsamgd [enabled]
  digikala: Digikala [enabled]
  farnaa: Farnaa [enabled]
  gooshiplaza: Gooshiplaza [enabled]
  gooshishop: Gooshishop [enabled]
  hamrahseeb: Hamrahseeb [enabled]
  kalamik: Kalamik [enabled]
  kalatik: Kalatik [enabled]
  lipak: Lipak [enabled]
  mobile140: Mobile140 [enabled]
  technolife: Technolife [enabled]
  zitro: Zitro [enabled]
  ...

Total: 23 suppliers
```

---

### validate-config

Validate all configuration files.

```bash
python cli.py validate-config
```

**Output:**

```
Validating configuration...
==================================================
  suppliers.json: OK (23 suppliers)
  brands.json: OK (47 aliases)
  categories.json: OK (8 categories)
  filters.json: OK (61 noise tokens)
  sitemaps.json: OK (23 sources)

All configurations valid!
```

---

## Simple Entry Point (run.py)

For quick usage without full CLI:

```bash
# Show help
python run.py

# Run single supplier
python run.py technolife

# Run all suppliers
python run.py --all

# Run in parallel
python run.py --all --parallel

# Show status
python run.py --status
```

## Exit Codes

| Code | Description |
|------|-------------|
| 0 | Success |
| 1 | Error (check output for details) |

## Common Workflows

### Daily Matching

```bash
# 1. Check if sitemaps need refresh
python cli.py fetch-sitemap --stale-only

# 2. Run all matchers
python cli.py run --all --parallel

# 3. Generate dashboard
python cli.py dashboard --open

# 4. Merge results
python cli.py merge
```

### Adding a New Supplier

```bash
# 1. Add to config/suppliers.json
# 2. Add sitemap URL to config/sitemaps.json

# 3. Fetch sitemap
python cli.py fetch-sitemap -s new_supplier

# 4. Test matching
python cli.py run -s new_supplier --dry-run
python cli.py run -s new_supplier

# 5. Validate
python cli.py validate-config
```

### Debugging

```bash
# Check status
python cli.py status -v

# Validate config
python cli.py validate-config

# Run single supplier with verbose output
python cli.py run -s technolife
```

## Environment Variables

| Variable | Description |
|----------|-------------|
| `LINK_MATCHER_CONFIG_DIR` | Override config directory |
| `LINK_MATCHER_OUTPUT_DIR` | Override output directory |
