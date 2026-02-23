---
name: link-matcher
description: Run and manage VWare Link Matcher for product URL matching across 23 Iranian e-commerce suppliers. Use when running link matcher, updating Google Sheets, managing suppliers, analyzing QC results, or troubleshooting matching issues.
allowed-tools: Read, Edit, Grep, Glob, Bash, Write, WebFetch
---

# VWare Link Matcher Service

Expert assistance for the VWare Link Matcher - a product URL matching system that links VWare product catalog entries to supplier websites across 23 Iranian e-commerce platforms.

## System Overview

The Link Matcher system:
1. **Index** - Build searchable product indexes from supplier sitemaps
2. **Match** - Token-based matching with multi-gate scoring
3. **QC** - Quality control validation of matches
4. **Export** - Update Google Sheets with results

## Project Location

```
D:\Games\V Ware\codex\VWare\Data\Link Matcher\
```

## Quick Commands

### Run All Suppliers
```bash
cd "D:\Games\V Ware\codex\VWare\Data\Link Matcher"
python run.py --all
```

### Run Single Supplier
```bash
python run.py technolife
python run.py farnaa
python run.py digikala
```

### Run and Export to Google Sheets
```bash
python run_and_export_to_gsheet.py
```

### Show Status
```bash
python run.py --status
```

### Run Multiple Suppliers
```bash
python run.py technolife,farnaa,lipak
```

## Enabled Suppliers (23 Total)

| Supplier | Domain | Link Column |
|----------|--------|-------------|
| mobile140 | mobile140.com | 21-Mobile140 Links |
| gooshishop | gooshishop.com | 25-Gooshi Shop Links |
| lipak | lipak.com | 30-Lipak Link |
| farnaa | farnaa.com | 34-Farnaa Link |
| technolife | technolife.com | 37-Technolife Link |
| hamrahtel | hamrahtel.com | 40-Hamrahtel Link |
| avaneed | avaneed.com | 45-Avaneed Link |
| barsamgd | barsamgd.com | Barsam Links |
| ctelecom | ctelecom.ir | 51-Ctelecom Links |
| gooshionline | gooshi.online | 54-Gooshi Online Links |
| gooshiplaza | gooshiplaza.com | 59-Gooshi Plaza Links |
| persiamobile | persiamobile.com | 64-Pershia mobile Links |
| tellstar | tellstar.ir | 67-Tellstar Links |
| hamrahseeb | hamrahseeb.net | 71-Hamrahseeb Links |
| kalamik | kalamik.com | 74-Kalamik Links |
| digikala | digikala.com | 77-Digikala Links |
| sanahamrah | sanahamrah.com | sanahamrah Link |
| zitro | zitro.ir | Zitro Links |
| ttaria | ttaria.com | 81-TTAria Link |
| ubile | ubile.ir | 85-ubile Link |
| 19kala | 19kala.com | 19kala.com Link |
| sadraland | sadraland.com | Sadraland Link |
| kalatik | kalatik.com | kalatik link |

## Core Components

### Tokenizer (`link_matcher/core/tokenizer.py`)
Extracts tokens from product names with support for:
- Brand extraction (Samsung, Xiaomi, Apple, etc.)
- Model extraction (Galaxy S24, iPhone 15, etc.)
- Storage/RAM extraction (128GB, 8GB RAM)
- Persian text normalization
- Distinctive token extraction (Pro, Plus, Max, etc.)
- Second-hand/used product detection
- Category detection
- Network type extraction (WiFi, 5G, LTE)

### Scorer (`link_matcher/core/scorer.py`)
Multi-gate scoring system with:
- **Brand Gate**: +30 points for exact brand match
- **Token Matching**: +40 max for model tokens
- **Storage Gate**: Must match for mobile/tablet
- **RAM Gate**: Must match for mobile/tablet
- **Category Gate**: Blocks cross-category matches
- **Network Gate**: Blocks WiFi vs Cellular mismatches
- **Second-hand Gate**: Blocks used product matches
- **Distinctive Token Penalty**: -50 for missing Pro/Plus/etc.
- **Model Number Penalty**: -100 for number mismatches

### Matcher (`link_matcher/core/matcher.py`)
Main orchestrator that:
- Loads product indexes
- Processes CSV rows
- Coordinates scoring
- Writes output files
- Supports URL exclusion system

### Indexer (`link_matcher/core/indexer.py`)
Builds searchable product indexes from sitemap URLs with:
- Token extraction and storage
- Brand/model/category indexing
- JSON serialization for caching

## Configuration Files

### `config/suppliers.json`
Supplier configurations including:
- URL prefixes and patterns
- Link/color column names
- Sitemap directories
- Matching parameters

### `config/brands.json`
Brand mappings:
- Aliases (lowercase → canonical)
- Persian → English mappings
- Sub-brands (Xiaomi → Redmi, Poco)
- Common typos

### `config/categories.json`
Category hints and mappings for Persian/English

### `config/filters.json`
Noise tokens and exclusion patterns

## Google Sheets Integration

**Sheet ID**: `1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0`
**Sheet Name**: `link_matcher_result`

Credentials location:
```
D:\Games\V Ware\codex\VWare\Client\VWare.Crawler.Service\credentials\client_secrets.json
```

## Output Files

- `Result_Template_{supplier}_filled.csv` - Filled CSV per supplier
- `{supplier}_stats.json` - Statistics per run
- `{supplier}_qc_all.json` - All QC results
- `{supplier}_qc_issues.json` - Issues found
- `output/filled/` - Archived filled CSVs
- `output/reports/` - HTML dashboards

## Matching Algorithm

**Minimum Score**: 36 points

1. **Brand Match** (Required): +30 points
2. **Token Overlap**: +40 max based on Jaccard similarity
3. **Storage Match**: Required for Mobile/Tablet categories
4. **RAM Match**: Required for Mobile/Tablet categories
5. **Gate Checks**: Category, Network, Second-hand
6. **Penalties**: Missing distinctive tokens, model numbers

## Common Tasks

### Add New Supplier
1. Add entry to `config/suppliers.json`
2. Create sitemap directory in `fixtures/{supplier}/sitemap/`
3. Add sitemap URL to `config/sitemaps.json`
4. Fetch sitemap: `python cli.py fetch-sitemap -s {supplier}`
5. Build index: Will be built on first run

### Analyze QC Issues
```python
import pandas as pd
qc_df = pd.read_csv('QCed_link_matcher_result.csv')
issues = qc_df[qc_df['QC Notes'].notna()]
print(issues['QC Notes'].value_counts())
```

### Debug Match Failure
```python
from link_matcher.core import Tokenizer, ProductScorer

tokenizer = Tokenizer()
row_tokens = tokenizer.tokenize("Samsung Galaxy S24 Ultra 256GB")
candidate_tokens = tokenizer.tokenize("گوشی سامسونگ Galaxy S24 Ultra 256گیگ")

scorer = ProductScorer()
result = scorer.score(row_tokens, candidate_tokens)
print(f"Score: {result.total_score}")
print(f"Gates passed: {result.gates_passed}")
```

## Troubleshooting

### No Matches Found
1. Check if supplier index exists
2. Verify brand mappings in `config/brands.json`
3. Check minimum score threshold (36)
4. Review gate failures in debug logs

### Wrong Model Matched
1. Check distinctive tokens (Pro, Plus, Max)
2. Verify model number extraction
3. Review storage/RAM extraction

### Google Sheets Not Updating
1. Verify credentials file exists
2. Check sheet permissions
3. Confirm sheet ID and name

## Performance

- Large sitemaps (>10K URLs) load from cached indexes
- Parallel supplier processing available
- Batch updates to Google Sheets (500 rows/batch)
