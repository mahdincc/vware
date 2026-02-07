# Configuration Reference

This document describes all configuration files used by the Link Matcher system.

## Configuration Files

All configuration files are located in the `config/` directory:

| File | Description |
|------|-------------|
| `suppliers.json` | Supplier configurations (23 suppliers) |
| `brands.json` | Brand aliases and mappings |
| `categories.json` | Category hints and mappings |
| `filters.json` | Noise tokens and exclusions |
| `sitemaps.json` | Sitemap URLs and update intervals |

## suppliers.json

Defines configuration for each supplier.

### Schema

```json
{
  "version": "2.0",
  "suppliers": {
    "<supplier_key>": {
      "name": "Display Name",
      "enabled": true,
      "columns": {
        "link": "Column name for link",
        "color": "Column name for color/status"
      },
      "sitemap": {
        "fixture_dir": "path/to/sitemap",
        "files": ["pattern*.xml"],
        "format": "xml|text|alternating",
        "url_pattern": "https://..."
      },
      "url_config": {
        "prefix": "https://...",
        "slug_extraction": "split_after_prefix|three_part_path",
        "strip_numeric_id": true,
        "strip_category": false
      },
      "filters": {
        "include_hints": ["keyword1", "keyword2"],
        "exclude_patterns": ["pattern1", "pattern2"]
      },
      "notes": "Optional notes"
    }
  }
}
```

### Example

```json
{
  "version": "2.0",
  "suppliers": {
    "technolife": {
      "name": "Technolife",
      "enabled": true,
      "columns": {
        "link": "37-Technolife Link",
        "color": "38-Technolife Color"
      },
      "sitemap": {
        "fixture_dir": "technolife/sitemap",
        "files": ["sitemap-pdp-*.xml"],
        "format": "xml",
        "url_pattern": "https://www.technolife.com/product-{id}/{slug}"
      },
      "url_config": {
        "prefix": "https://www.technolife.com/product-",
        "slug_extraction": "split_after_prefix",
        "strip_numeric_id": true
      },
      "filters": {
        "include_hints": ["گوشی", "موبایل", "تبلت", "ساعت"],
        "exclude_patterns": ["laptop", "تلویزیون", "یخچال"]
      },
      "notes": "Large sitemap (300K+ URLs), Persian slugs"
    }
  }
}
```

### Field Reference

| Field | Type | Required | Description |
|-------|------|----------|-------------|
| `name` | string | Yes | Display name for reports |
| `enabled` | boolean | No | Whether supplier is active (default: true) |
| `columns.link` | string | Yes | CSV column name for supplier link |
| `columns.color` | string | Yes | CSV column name for status/color |
| `sitemap.fixture_dir` | string | Yes | Directory containing sitemap files |
| `sitemap.files` | array | Yes | Glob patterns for sitemap files |
| `sitemap.format` | string | Yes | Format: xml, text, alternating |
| `sitemap.url_pattern` | string | No | URL template with placeholders |
| `url_config.prefix` | string | Yes | URL prefix for this supplier |
| `url_config.slug_extraction` | string | Yes | How to extract slug from URL |
| `url_config.strip_numeric_id` | boolean | No | Remove numeric ID from slug |
| `url_config.strip_category` | boolean | No | Remove category from URL path |
| `filters.include_hints` | array | No | Keywords that indicate SnappShop products |
| `filters.exclude_patterns` | array | No | Patterns to exclude from matching |

## brands.json

Defines brand aliases, Persian mappings, and typo corrections.

### Schema

```json
{
  "aliases": {
    "<lowercase_alias>": "CanonicalBrandName"
  },
  "persian_map": {
    "<persian_name>": "EnglishName"
  },
  "subbrands": {
    "<parent_brand>": ["subbrand1", "subbrand2"]
  },
  "typos": {
    "<common_typo>": "CorrectSpelling"
  }
}
```

### Example

```json
{
  "aliases": {
    "samsung": "Samsung",
    "apple": "Apple",
    "xiaomi": "Xiaomi",
    "poco": "Xiaomi",
    "redmi": "Xiaomi",
    "amazfit": "Amazfit",
    "soundcore": "Anker"
  },
  "persian_map": {
    "سامسونگ": "Samsung",
    "اپل": "Apple",
    "شیائومی": "Xiaomi",
    "آنر": "Honor",
    "هواوی": "Huawei"
  },
  "subbrands": {
    "xiaomi": ["poco", "redmi", "amazfit", "mibro", "haylou"],
    "anker": ["soundcore"]
  },
  "typos": {
    "aamsung": "Samsung",
    "samsang": "Samsung",
    "appel": "Apple",
    "xioami": "Xiaomi"
  }
}
```

### Usage

The tokenizer uses this configuration to:
1. Normalize brand names to canonical form
2. Map Persian brand names to English
3. Handle common typos in supplier sitemaps
4. Recognize subbrands as belonging to parent brands

## categories.json

Defines category detection hints and mappings.

### Schema

```json
{
  "major_categories": ["Category1", "Category2"],
  "persian_map": {
    "<persian_category>": "EnglishCategory"
  },
  "hints_ordered": [
    {"hint": "keyword", "category": "Category"}
  ],
  "phone_patterns": ["pattern1", "pattern2"],
  "cross_category_conflicts": {
    "Category1": ["Category2", "Category3"]
  }
}
```

### Example

```json
{
  "major_categories": [
    "Mobile", "Tablet", "Handsfree", "SmartWatch",
    "Speaker", "Charger", "PowerBank", "Cable"
  ],
  "persian_map": {
    "موبایل": "Mobile",
    "تبلت": "Tablet",
    "ساعت هوشمند": "SmartWatch",
    "هدفون، هدست و هندزفری": "Handsfree"
  },
  "hints_ordered": [
    {"hint": "هندزفری", "category": "Handsfree"},
    {"hint": "earbuds", "category": "Handsfree"},
    {"hint": "airpods", "category": "Handsfree"},
    {"hint": "ساعت", "category": "SmartWatch"},
    {"hint": "watch", "category": "SmartWatch"},
    {"hint": "گوشی", "category": "Mobile"},
    {"hint": "تبلت", "category": "Tablet"},
    {"hint": "ipad", "category": "Tablet"}
  ],
  "phone_patterns": [
    "iphone", "galaxy-s", "galaxy-a", "galaxy-z",
    "redmi-", "poco-", "pixel"
  ],
  "cross_category_conflicts": {
    "Mobile": ["Tablet", "SmartWatch"],
    "Tablet": ["Mobile"],
    "Handsfree": ["SmartWatch"]
  }
}
```

### Hint Ordering

Hints are processed in order. More specific hints should come before general ones:

```json
"hints_ordered": [
  {"hint": "هندزفری", "category": "Handsfree"},  // Specific
  {"hint": "ساعت", "category": "SmartWatch"},    // Specific
  {"hint": "گوشی", "category": "Mobile"}          // General
]
```

## filters.json

Defines noise tokens and exclusion patterns.

### Schema

```json
{
  "noise_tokens": ["token1", "token2"],
  "product_line_words": ["word1", "word2"],
  "non_snappshop_global": ["pattern1", "pattern2"],
  "snappshop_hints": ["hint1", "hint2"],
  "accessory_keywords": ["keyword1", "keyword2"]
}
```

### Example

```json
{
  "noise_tokens": [
    "ir", "com", "ir", "https", "http", "www",
    "product", "products", "item", "shop",
    "mobile", "phone", "new", "original",
    "گوشی", "موبایل", "اورجینال", "اصلی"
  ],
  "product_line_words": [
    "pro", "plus", "max", "ultra", "lite", "mini",
    "fe", "note", "edge", "fold", "flip", "neo"
  ],
  "non_snappshop_global": [
    "laptop", "macbook", "console", "playstation",
    "گلس", "screen-protector", "کاور", "قاب",
    "keyboard", "mouse", "ssd", "hdd"
  ],
  "snappshop_hints": [
    "گوشی", "موبایل", "تبلت", "ساعت", "هندزفری",
    "iphone", "galaxy", "xiaomi", "airpods"
  ],
  "accessory_keywords": [
    "کیس شارژ", "کاور ایرپاد", "بند ساعت",
    "سمت چپ", "سمت راست"
  ]
}
```

### Field Descriptions

| Field | Description |
|-------|-------------|
| `noise_tokens` | Tokens to remove from matching (common words) |
| `product_line_words` | Product line names to preserve (Pro, Plus, etc.) |
| `non_snappshop_global` | Patterns indicating non-SnappShop products |
| `snappshop_hints` | Patterns indicating SnappShop products |
| `accessory_keywords` | Keywords for accessories (usually excluded) |

## sitemaps.json

Defines sitemap sources and update schedules.

### Schema

```json
{
  "version": "1.0",
  "defaults": {
    "update_interval_days": 7,
    "timeout_seconds": 30,
    "max_retries": 3
  },
  "sources": {
    "<supplier_key>": {
      "url": "https://...",
      "enabled": true,
      "update_interval_days": 7,
      "format": "xml|text"
    }
  }
}
```

### Example

```json
{
  "version": "1.0",
  "defaults": {
    "update_interval_days": 7,
    "timeout_seconds": 30,
    "max_retries": 3,
    "user_agent": "VWareLinkMatcher/2.0"
  },
  "sources": {
    "technolife": {
      "url": "https://www.technolife.com/sitemap.xml",
      "enabled": true,
      "update_interval_days": 7,
      "format": "xml",
      "product_sitemaps": ["sitemap-pdp"]
    },
    "digikala": {
      "url": "https://www.digikala.com/sitemap.xml",
      "enabled": true,
      "update_interval_days": 3,
      "format": "xml"
    },
    "farnaa": {
      "url": "https://farnaa.com/sitemap.xml",
      "enabled": true,
      "update_interval_days": 5,
      "format": "text"
    }
  }
}
```

### Update Intervals

Recommended intervals based on supplier size:

| Supplier Type | Interval | Reason |
|---------------|----------|--------|
| Large (Digikala) | 3 days | Frequent updates |
| Medium | 5 days | Moderate updates |
| Small | 7 days | Infrequent updates |

## Loading Configuration

### Python API

```python
from link_matcher.config import ConfigLoader

# Load all configs
loader = ConfigLoader(Path('config'))

# Load specific configs
brands = loader.load_brands()
categories = loader.load_categories()
filters = loader.load_filters()
suppliers = loader.load_suppliers()

# Access data
print(brands.aliases)          # {'samsung': 'Samsung', ...}
print(categories.hints_ordered) # [{'hint': '...', 'category': '...'}]
print(filters.noise_tokens)    # ['ir', 'com', ...]
```

### CLI Validation

```bash
# Validate all configuration files
python cli.py validate-config
```

Output:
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

## Environment Variables

The system also respects these environment variables:

| Variable | Default | Description |
|----------|---------|-------------|
| `LINK_MATCHER_CONFIG_DIR` | `config/` | Configuration directory |
| `LINK_MATCHER_OUTPUT_DIR` | `output/` | Output directory |
| `LINK_MATCHER_LOG_LEVEL` | `INFO` | Logging level |

## Best Practices

1. **Version Control**: Keep all config files in version control
2. **Validation**: Run `validate-config` before deploying changes
3. **Documentation**: Add `notes` field to supplier configs
4. **Testing**: Test new suppliers with dry-run first
5. **Backups**: Backup before major config changes
