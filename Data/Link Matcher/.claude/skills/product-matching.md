---
name: product-matching
description: Design and implement product matching algorithms for VWare Link Matcher. Use when improving tokenization, scoring gates, brand mapping, or debugging match failures.
allowed-tools: Read, Edit, Grep, Glob, Bash, Write
---

# Product Matching Algorithm Design

Expert assistance for designing and implementing product matching algorithms in the VWare Link Matcher system.

## Matching Architecture

### Multi-Gate Scoring System

The Link Matcher uses a multi-gate scoring approach where candidates must pass sequential gates before final scoring:

```
Candidate URL
    │
    ▼
┌─────────────────┐
│  Brand Gate     │  → Must have exact brand match (+30 points)
└────────┬────────┘
         │ Pass
         ▼
┌─────────────────┐
│ Category Gate   │  → Mobile ≠ Tablet ≠ Earbuds ≠ Watch
└────────┬────────┘
         │ Pass
         ▼
┌─────────────────┐
│ Secondhand Gate │  → Block used/refurbished products
└────────┬────────┘
         │ Pass
         ▼
┌─────────────────┐
│  Network Gate   │  → WiFi ≠ Cellular, 4G ≠ 5G
└────────┬────────┘
         │ Pass
         ▼
┌─────────────────┐
│  Token Scoring  │  → Model + Storage + RAM + Distinctive
└────────┬────────┘
         │
         ▼
    Final Score >= 36 ?
         │
    ┌────┴────┐
   Yes       No
    │         │
  Match    Reject
```

## Token Extraction

### TokenResult Structure
```python
@dataclass
class TokenResult:
    tokens: Set[str]                    # All normalized tokens
    brand: Optional[str] = None         # Detected brand
    model: Optional[str] = None         # Model name (e.g., "galaxy s24")
    model_number: Optional[str] = None  # Numeric model (e.g., "24")
    model_suffix: Optional[str] = None  # Suffix (e.g., "ultra", "plus")
    storage_gb: Optional[int] = None    # Storage in GB
    ram_gb: Optional[int] = None        # RAM in GB
    category: Optional[str] = None      # Product category
    is_persian: bool = False            # Contains Persian text
    is_secondhand: bool = False         # Used/refurbished indicator
    distinctive_tokens: Set[str] = None # Pro, Plus, Max, etc.
    network_type: Optional[str] = None  # WiFi, Cellular, 5G
```

### Extraction Patterns

#### Brand Extraction
```python
BRAND_ALIASES = {
    'samsung': 'Samsung',
    'سامسونگ': 'Samsung',
    'xiaomi': 'Xiaomi',
    'شیائومی': 'Xiaomi',
    'apple': 'Apple',
    'اپل': 'Apple',
    # ... more mappings
}
```

#### Model Extraction
```python
MODEL_PATTERNS = [
    r'galaxy\s*(s|a|z|m|f|note|fold|flip)\s*\d+',
    r'iphone\s*\d+\s*(pro|plus|max)?',
    r'redmi\s*(note|k|pad)?\s*\d+',
    r'pixel\s*\d+\s*(a|pro)?',
]
```

#### Storage/RAM Extraction
```python
STORAGE_PATTERNS = [
    r'(\d+)\s*(gb|گیگ|گیگابایت)',      # 256GB, 256گیگ
    r'(\d+)\s*ترا',                     # 1 ترابایت (TB)
]

RAM_PATTERNS = [
    r'(\d+)\s*(gb|گیگ)\s*ram',          # 8GB RAM
    r'ram\s*(\d+)\s*(gb|گیگ)',          # RAM 8GB
    r'(\d+)/\d+',                        # 8/256 format
]
```

#### Distinctive Tokens
```python
DISTINCTIVE_TOKENS = {
    'fe', 'se', 'pro', 'max', 'plus', 'mini', 'lite', 'ultra',
    'edge', 'note', 'fold', 'flip', 'active', 'classic', 'standard',
    's', '2', '3', '4', '5', '6',
    'wifi', 'cellular', 'lte',
    'upgraded', 'nc', 'anc', 'noisecanceling',
}
```

## Scoring Configuration

```python
@dataclass
class ScoringConfig:
    # Base scores
    brand_match_score: float = 30.0
    token_match_max: float = 40.0
    storage_match_score: float = 15.0
    ram_match_score: float = 10.0

    # Penalties
    distinctive_token_penalty: float = -50.0
    model_number_mismatch_penalty: float = -100.0
    category_mismatch_penalty: float = -100.0
    network_mismatch_penalty: float = -100.0
    secondhand_penalty: float = -100.0

    # Thresholds
    minimum_score: float = 36.0
```

## Gate Implementation

### Brand Gate
```python
def _check_brand_gate(self, row_tokens, candidate_tokens, result):
    if row_tokens.brand and candidate_tokens.brand:
        if row_tokens.brand.lower() == candidate_tokens.brand.lower():
            result.add_score(self.config.brand_match_score, 'brand_match')
            return True
    return False
```

### Category Gate
```python
CATEGORY_INCOMPATIBLE = {
    'mobile': {'tablet', 'laptop', 'accessory', 'earbuds'},
    'tablet': {'mobile', 'laptop', 'earbuds'},
    'watch': {'mobile', 'tablet', 'laptop', 'earbuds'},
    'earbuds': {'mobile', 'tablet', 'laptop', 'watch'},
    'laptop': {'mobile', 'tablet', 'watch', 'earbuds'},
}

def _check_category_gate(self, row_tokens, candidate_tokens, result):
    row_cat = row_tokens.category or row_tokens.detected_category
    cand_cat = candidate_tokens.category or candidate_tokens.detected_category

    if row_cat and cand_cat:
        if cand_cat in CATEGORY_INCOMPATIBLE.get(row_cat, set()):
            result.add_penalty(self.config.category_mismatch_penalty)
            return False
    return True
```

### Secondhand Gate
```python
SECONDHAND_INDICATORS = {
    'used', 'secondhand', 'second-hand', 'refurbished', 'renewed',
    'pre-owned', 'preowned', 'open-box', 'openbox',
    'کارکرده', 'دست‌دوم', 'دست دوم', 'استوک', 'stock',
}

def _check_secondhand_gate(self, candidate_tokens, result):
    if candidate_tokens.is_secondhand:
        result.add_penalty(self.config.secondhand_penalty)
        return False
    return True
```

## Token Similarity Scoring

### Jaccard Similarity
```python
def _score_token_overlap(self, row_tokens, candidate_tokens, result):
    row_set = row_tokens.tokens
    cand_set = candidate_tokens.tokens

    intersection = row_set & cand_set
    union = row_set | cand_set

    if union:
        jaccard = len(intersection) / len(union)
        score = jaccard * self.config.token_match_max
        result.add_score(score, 'token_overlap')
```

### Distinctive Token Matching
```python
def _score_distinctive_tokens(self, row_tokens, candidate_tokens, result):
    row_distinctive = row_tokens.distinctive_tokens or set()
    cand_distinctive = candidate_tokens.distinctive_tokens or set()

    important_extras = {'pro', 'max', 'plus', 'ultra', 'lite',
                       'mini', 'se', 'fe', 'anc'}

    # Check for missing important tokens
    missing = (row_distinctive & important_extras) - cand_distinctive
    extra = (cand_distinctive & important_extras) - row_distinctive

    if missing or extra:
        result.add_penalty(self.config.distinctive_token_penalty)
```

## Debugging Tools

### Score Breakdown
```python
from link_matcher.core import Tokenizer, ProductScorer

def debug_match(product_name, candidate_url):
    tokenizer = Tokenizer()
    scorer = ProductScorer()

    row_tokens = tokenizer.tokenize(product_name)
    cand_tokens = tokenizer.tokenize(candidate_url)

    result = scorer.score(row_tokens, cand_tokens)

    print(f"Product: {product_name}")
    print(f"Candidate: {candidate_url}")
    print(f"")
    print(f"Row Tokens: {row_tokens}")
    print(f"Candidate Tokens: {cand_tokens}")
    print(f"")
    print(f"Score Breakdown:")
    for component, score in result.score_breakdown.items():
        print(f"  {component}: {score:+.1f}")
    print(f"")
    print(f"Total Score: {result.total_score:.1f}")
    print(f"Gates Passed: {result.gates_passed}")
    print(f"Match: {'Yes' if result.total_score >= 36 else 'No'}")
```

## Common Issues

### Issue: Model Suffix Not Matched
**Symptom**: Galaxy S24 matches S24 Ultra
**Solution**: Add suffix to distinctive tokens, apply penalty

### Issue: Persian Brand Not Recognized
**Symptom**: سامسونگ not matching Samsung
**Solution**: Add to `config/brands.json` persian_map

### Issue: Storage Format Mismatch
**Symptom**: 256GB not matching 256گیگ
**Solution**: Normalize storage to numeric GB value

### Issue: Category Cross-Match
**Symptom**: Mobile matching Tablet product
**Solution**: Enable category gate, verify category detection

## Best Practices

1. **Token Normalization**: Always lowercase and strip whitespace
2. **Persian Handling**: Convert Persian numbers and normalize Arabic characters
3. **Gate Order**: Check cheap gates (brand) before expensive (semantic)
4. **Penalty Design**: Make penalties significant enough to reject bad matches
5. **Score Tuning**: Adjust weights based on QC feedback loops
6. **Debug Logging**: Log gate failures for analysis
