---
name: supplier-sitemap
description: Manage supplier sitemaps, product indexes, and URL extraction for VWare Link Matcher. Use when fetching sitemaps, building indexes, adding suppliers, or troubleshooting sitemap issues.
allowed-tools: Read, Edit, Grep, Glob, Bash, Write, WebFetch
---

# Supplier Sitemap Management

Expert assistance for managing supplier sitemaps and product indexes in the VWare Link Matcher system.

## Overview

Each supplier requires:
1. **Sitemap Source** - XML sitemap or URL list from supplier website
2. **Product Index** - Tokenized, searchable index built from sitemap
3. **Configuration** - URL patterns, column mappings, matching settings

## Directory Structure

```
D:\Games\V Ware\codex\VWare\Data\Link Matcher\
├── config/
│   ├── suppliers.json     # Supplier configurations
│   └── sitemaps.json      # Sitemap URLs and settings
├── fixtures/
│   ├── technolife/
│   │   └── sitemap/
│   │       └── sitemap-pdp-*.xml
│   ├── farnaa/
│   │   └── Sitemap/
│   │       └── products_links.txt
│   └── {supplier}/
│       └── sitemap/
└── {supplier}_index.json  # Built product indexes
```

## Sitemap Formats

### XML Sitemap (Standard)
```xml
<?xml version="1.0" encoding="UTF-8"?>
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
  <url>
    <loc>https://example.com/product-123-samsung-galaxy-s24</loc>
    <lastmod>2026-02-20</lastmod>
  </url>
</urlset>
```

### Sitemap Index (Multiple Files)
```xml
<?xml version="1.0" encoding="UTF-8"?>
<sitemapindex xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
  <sitemap>
    <loc>https://example.com/sitemap-products-1.xml</loc>
  </sitemap>
  <sitemap>
    <loc>https://example.com/sitemap-products-2.xml</loc>
  </sitemap>
</sitemapindex>
```

### Plain URL List
```
https://farnaa.com/product/samsung-galaxy-s24-ultra-256gb
https://farnaa.com/product/xiaomi-redmi-note-13-pro-plus
https://farnaa.com/product/apple-iphone-15-pro-max-512gb
```

## Supplier Configuration

### `config/suppliers.json` Entry
```json
{
  "technolife": {
    "name": "Technolife",
    "enabled": true,
    "columns": {
      "link": "37-Technolife Link",
      "color": "38-Technolife Color"
    },
    "url_config": {
      "domain": "technolife.com",
      "prefix": "https://www.technolife.com/product-",
      "product_pattern": "/product-\\d+/"
    },
    "sitemap": {
      "fixture_dir": "technolife/sitemap",
      "files": ["sitemap-pdp-*.xml"],
      "format": "xml"
    },
    "filters": {
      "include_hints": ["گوشی", "موبایل", "تبلت", "ساعت", "هندزفری"],
      "exclude_patterns": ["laptop", "تلویزیون", "یخچال"]
    },
    "matching": {
      "use_cross_supplier": true,
      "min_score": 35.0
    }
  }
}
```

### `config/sitemaps.json` Entry
```json
{
  "technolife": {
    "url": "https://www.technolife.com/sitemap-index.xml",
    "enabled": true,
    "update_interval_days": 7,
    "product_patterns": ["product-"],
    "timeout_seconds": 30,
    "max_retries": 3
  }
}
```

## Sitemap Fetching

### Fetch Single Supplier
```bash
cd "D:\Games\V Ware\codex\VWare\Data\Link Matcher"
python cli.py fetch-sitemap -s technolife
```

### Fetch Stale Sitemaps
```bash
python cli.py fetch-sitemap --stale-only
```

### Fetch All Sitemaps
```bash
python cli.py fetch-sitemap --all
```

## Index Building

### Index Structure
```json
{
  "supplier": "technolife",
  "built_at": "2026-02-23T12:00:00Z",
  "total_products": 1500,
  "products": [
    {
      "url": "https://www.technolife.com/product-12345-samsung-galaxy-s24",
      "tokens": ["samsung", "galaxy", "s24", "256gb"],
      "brand": "Samsung",
      "model": "galaxy s24",
      "storage_gb": 256,
      "category": "mobile"
    }
  ]
}
```

### Build Index Programmatically
```python
from link_matcher.core import ProductIndex
from link_matcher.suppliers import SupplierRegistry
from pathlib import Path

registry = SupplierRegistry()
config = registry.get_config('technolife')

index = ProductIndex(config)
index.build_from_sitemap(Path('fixtures/technolife/sitemap'))
index.save(Path('technolife_index.json'))
```

## Adding New Supplier

### Step 1: Create Directory
```bash
mkdir -p fixtures/{supplier}/sitemap
```

### Step 2: Add Sitemap Files
- Download or fetch sitemap XML files
- Or create `products_links.txt` with one URL per line

### Step 3: Add Configuration
```json
// In config/suppliers.json
"{supplier}": {
  "name": "Supplier Name",
  "enabled": true,
  "columns": {
    "link": "XX-Supplier Link",
    "color": "XX-Supplier Color"
  },
  "url_config": {
    "domain": "supplier.com",
    "prefix": "https://supplier.com/product/",
    "product_pattern": "/product/"
  },
  "sitemap": {
    "fixture_dir": "{supplier}/sitemap",
    "format": "xml"
  },
  "matching": {
    "use_cross_supplier": true,
    "min_score": 35.0
  }
}
```

### Step 4: Test Index Build
```bash
python run.py {supplier} --dry-run
```

## URL Filtering

### Include Patterns
Only index URLs containing these hints:
```json
"include_hints": ["گوشی", "موبایل", "تبلت", "ساعت", "هندزفری"]
```

### Exclude Patterns
Skip URLs containing these patterns:
```json
"exclude_patterns": ["laptop", "تلویزیون", "یخچال", "پرینتر", "accessory"]
```

### Product URL Patterns
Match only product pages:
```json
"product_pattern": "/product-\\d+/"
"product_pattern": "/gsp-\\d+/"
"product_pattern": "/dkp-\\d+/"
```

## Common Issues

### Issue: Sitemap Too Large
**Symptom**: Memory errors or slow loading
**Solution**: Use streaming parser, filter by product pattern

### Issue: Persian URLs Not Decoded
**Symptom**: URLs with encoded Persian characters
**Solution**: URL decode before tokenization

### Issue: Duplicate Products
**Symptom**: Same product appears multiple times
**Solution**: Deduplicate by URL in index building

### Issue: Category Products Mixed
**Symptom**: Laptop products appearing in mobile index
**Solution**: Add exclude_patterns, verify include_hints

## Index Statistics

```python
import json

with open('technolife_index.json') as f:
    index = json.load(f)

print(f"Total products: {len(index['products'])}")

# Brand distribution
from collections import Counter
brands = Counter(p.get('brand') for p in index['products'])
for brand, count in brands.most_common(10):
    print(f"  {brand}: {count}")
```

## Sitemap Health Check

```python
import json
from pathlib import Path
from datetime import datetime, timedelta

def check_sitemap_health():
    for index_file in Path('.').glob('*_index.json'):
        with open(index_file) as f:
            data = json.load(f)

        supplier = data['supplier']
        built_at = datetime.fromisoformat(data['built_at'])
        age_days = (datetime.now() - built_at).days
        total = len(data['products'])

        status = 'OK' if age_days < 7 else 'STALE'
        print(f"{supplier}: {total} products, {age_days} days old [{status}]")

check_sitemap_health()
```

## Best Practices

1. **Regular Updates**: Refresh sitemaps weekly to catch new products
2. **URL Normalization**: Strip query params, lowercase domains
3. **Category Hints**: Use Persian keywords for Iranian suppliers
4. **Error Handling**: Log failed URL fetches for review
5. **Index Versioning**: Keep previous index for rollback
6. **Size Limits**: For large sitemaps (>50K URLs), sample or filter
