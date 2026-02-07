# System Architecture

This document describes the architecture of the VWare Link Matcher system.

## Overview

The Link Matcher is a modular Python system for matching SnappShop products to supplier product pages. It uses a combination of direct matching (token comparison) and cross-supplier correlation (leveraging existing matches) to achieve high accuracy.

## Architecture Diagram

```
┌─────────────────────────────────────────────────────────────────────┐
│                         LINK MATCHER SYSTEM                          │
└─────────────────────────────────────────────────────────────────────┘

                              ┌─────────────┐
                              │   CLI/API   │
                              │  (cli.py)   │
                              └──────┬──────┘
                                     │
                    ┌────────────────┼────────────────┐
                    │                │                │
                    ▼                ▼                ▼
           ┌───────────────┐ ┌─────────────┐ ┌───────────────┐
           │  BatchRunner  │ │  Dashboard  │ │   Sitemap     │
           │  (automation) │ │  (reports)  │ │   Fetcher     │
           └───────┬───────┘ └──────┬──────┘ └───────┬───────┘
                   │                │                │
                   └────────────────┼────────────────┘
                                    │
                                    ▼
                          ┌─────────────────┐
                          │   LinkMatcher   │
                          │    (core)       │
                          └────────┬────────┘
                                   │
              ┌────────────────────┼────────────────────┐
              │                    │                    │
              ▼                    ▼                    ▼
     ┌─────────────────┐  ┌─────────────────┐  ┌─────────────────┐
     │    Indexer      │  │  HybridMatcher  │  │   QC Checker    │
     │  (build index)  │  │  (match logic)  │  │  (validation)   │
     └────────┬────────┘  └────────┬────────┘  └────────┬────────┘
              │                    │                    │
              │           ┌───────┴───────┐            │
              │           │               │            │
              │           ▼               ▼            │
              │   ┌─────────────┐ ┌─────────────┐     │
              │   │   Direct    │ │   Cross-    │     │
              │   │   Matcher   │ │  Supplier   │     │
              │   └──────┬──────┘ └──────┬──────┘     │
              │          │               │            │
              │          ▼               ▼            │
              │   ┌─────────────────────────────┐    │
              │   │         Scorer              │    │
              │   │  (multi-gate scoring)       │    │
              │   └─────────────────────────────┘    │
              │                    │                 │
              └────────────────────┼─────────────────┘
                                   │
                                   ▼
                          ┌─────────────────┐
                          │    Tokenizer    │
                          │ (token extract) │
                          └─────────────────┘
```

## Core Components

### 1. Tokenizer (`core/tokenizer.py`)

Extracts meaningful tokens from URLs and text.

**Responsibilities:**
- Extract brand, model, storage, RAM from URLs
- Normalize Persian text to ASCII equivalents
- Handle compound tokens (e.g., "galaxy-s24")
- Filter noise tokens

**Key Classes:**
- `Tokenizer`: Main tokenizer class
- `TokenResult`: Result of tokenization

### 2. Scorer (`core/scorer.py`)

Multi-gate scoring system for ranking matches.

**Score Components:**
| Component | Points | Description |
|-----------|--------|-------------|
| Brand exact | +30 | Exact brand name match |
| Brand subbrand | +25 | Subbrand match (Poco→Xiaomi) |
| Token match | +40 max | Model/variant token overlap |
| Storage match | +15 | Storage specification match |
| RAM match | +10 | RAM specification match |
| Category match | +5 | Category hint match |
| Persian penalty | -5 | Persian-only slugs |

**Reject Gates:**
- Brand mismatch
- Category cross-match
- Storage mismatch (Mobile/Tablet)
- RAM mismatch (Mobile/Tablet)
- Compound conflict

### 3. Indexer (`core/indexer.py`)

Builds searchable index from sitemap URLs.

**Index Structure:**
```python
{
    'by_brand': {
        'samsung': [url1, url2, ...],
        'apple': [url3, url4, ...],
    },
    'by_token': {
        'galaxy': [url1, url5, ...],
        's24': [url1, url6, ...],
    },
    'by_storage': {
        256: [url1, url7, ...],
    },
    'products': {
        url: {
            'tokens': [...],
            'brand': 'samsung',
            'storage_gb': 256,
            'ram_gb': 12,
        }
    }
}
```

### 4. Cross-Supplier Correlation (`core/cross_supplier.py`)

Leverages existing matches to find/validate new matches.

**Concept:**
```
If:   SnappShop ID → Mobile140 Link (already matched)
And:  Mobile140 Link ≈ Technolife Link (same tokens)
Then: SnappShop ID → Technolife Link (inferred)
```

**Key Classes:**
- `CrossSupplierIndex`: Index of tokens from existing links
- `CrossSupplierMatcher`: Find matches via correlation

### 5. Hybrid Matcher (`core/hybrid_matcher.py`)

Combines direct matching with cross-supplier correlation.

**Strategy:**
1. Try direct matching first
2. If direct match found, validate with cross-supplier
3. If no direct match, try cross-supplier inference
4. Combine scores for final decision

**Confidence Levels:**
- `VERY_HIGH`: Direct and cross-supplier agree
- `HIGH`: Cross-supplier with 3+ supplier agreement
- `MEDIUM`: Direct only or single cross-supplier
- `LOW`: Weak match

### 6. Quality Control (`core/qc.py`)

Validates matches and detects issues.

**Issue Types:**
- `brand_mismatch`: Brand doesn't match
- `storage_mismatch`: Storage spec differs
- `ram_mismatch`: RAM spec differs
- `category_cross`: Wrong category
- `broken_link`: URL format invalid
- `low_score`: Below threshold
- `duplicate`: Same URL matched twice

## Data Flow

```
┌─────────────┐     ┌─────────────┐     ┌─────────────┐
│  Sitemaps   │────▶│  Indexer    │────▶│   Index     │
│  (XML/Text) │     │             │     │  (in-memory)│
└─────────────┘     └─────────────┘     └──────┬──────┘
                                               │
┌─────────────┐     ┌─────────────┐            │
│ Master CSV  │────▶│ Cross-Index │            │
│ (existing   │     │ (tokens from│            │
│  links)     │     │  matches)   │            │
└─────────────┘     └──────┬──────┘            │
                           │                   │
                           ▼                   ▼
                    ┌─────────────────────────────┐
                    │       HYBRID MATCHER        │
                    │  ┌─────────┐  ┌─────────┐   │
                    │  │ Direct  │  │ Cross-  │   │
                    │  │ Match   │  │ Supplier│   │
                    │  └────┬────┘  └────┬────┘   │
                    │       └─────┬──────┘        │
                    │             ▼               │
                    │      ┌───────────┐          │
                    │      │  Scorer   │          │
                    │      └─────┬─────┘          │
                    └────────────┼────────────────┘
                                 │
                                 ▼
                    ┌─────────────────────────────┐
                    │        QC VALIDATION        │
                    │  • Brand check              │
                    │  • Spec validation          │
                    │  • Category check           │
                    └────────────┬────────────────┘
                                 │
                    ┌────────────┼────────────────┐
                    │            │                │
                    ▼            ▼                ▼
           ┌─────────────┐ ┌─────────────┐ ┌─────────────┐
           │ Filled CSV  │ │  QC Report  │ │  Dashboard  │
           │ (byBot tag) │ │   (JSON)    │ │   (HTML)    │
           └─────────────┘ └─────────────┘ └─────────────┘
```

## Module Dependencies

```
link_matcher/
│
├── core/
│   ├── tokenizer.py      ← utils/persian.py, utils/constants.py
│   ├── scorer.py         ← tokenizer.py
│   ├── indexer.py        ← tokenizer.py, sitemap/loader.py
│   ├── matcher.py        ← indexer.py, scorer.py, qc.py
│   ├── cross_supplier.py ← tokenizer.py
│   ├── correlation_scorer.py ← cross_supplier.py
│   └── hybrid_matcher.py ← matcher.py, correlation_scorer.py
│
├── sitemap/
│   ├── parser.py         ← (standalone)
│   ├── loader.py         ← parser.py
│   ├── fetcher.py        ← parser.py
│   ├── standardizer.py   ← parser.py
│   └── scheduler.py      ← (standalone)
│
├── suppliers/
│   └── base.py           ← config/loader.py
│
├── reports/
│   ├── generator.py      ← core/matcher.py, core/qc.py
│   ├── dashboard.py      ← generator.py
│   └── tracker.py        ← generator.py
│
├── automation/
│   ├── runner.py         ← core/matcher.py, suppliers/base.py
│   └── scheduler.py      ← runner.py, sitemap/fetcher.py
│
└── config/
    └── loader.py         ← (standalone)
```

## Configuration System

All configuration is externalized to JSON files:

```
config/
├── suppliers.json    # 23 supplier configurations
├── brands.json       # Brand aliases, Persian mappings
├── categories.json   # Category hints
├── filters.json      # Noise tokens, exclusions
└── sitemaps.json     # Sitemap URLs, intervals
```

Benefits:
- No code changes for configuration updates
- Easy to add new suppliers
- Version-controlled settings

## Extension Points

### Adding a New Supplier

1. **Configuration**: Add to `config/suppliers.json`
2. **Sitemap**: Add URL to `config/sitemaps.json`
3. **Brand Typos**: Add to `config/brands.json` if needed
4. **Test**: Run `python cli.py run -s new_supplier`

### Adding a New Scoring Gate

1. **Define gate** in `core/scorer.py`:
   ```python
   REJECT_GATES.append('new_gate')
   ```
2. **Implement check** in `score()` method
3. **Add QC issue** in `core/qc.py` if needed

### Adding a New Report Type

1. **Create generator** in `reports/`:
   ```python
   class NewReportGenerator:
       def generate(self, summary): ...
   ```
2. **Add CLI command** in `cli.py`
3. **Update exports** in `reports/__init__.py`

## Performance Considerations

### Index Building
- Indexes are built once per run
- Stored in memory (fast lookups)
- Typical size: 10K-100K products per supplier

### Matching
- O(n) for each row in CSV
- Index lookup is O(1) for brand/token
- Cross-supplier adds O(m) where m = existing matches

### Parallel Execution
- `--parallel` flag enables ThreadPoolExecutor
- Default 4 workers
- I/O bound, so parallelism helps

## Error Handling

### Graceful Degradation
- Missing sitemap → Skip supplier
- Invalid URL → Log and continue
- QC failure → Mark issue, don't revert

### Logging
- All operations logged
- QC issues recorded to JSON
- Dashboard shows aggregated issues

## Security Considerations

- No external API calls (except sitemap fetching)
- SSL verification can be disabled for testing
- No credentials stored in config files
- CSV data stays local
