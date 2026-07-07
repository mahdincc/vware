# VWare.Crawler.Service Architecture

## Pipeline Overview

```
[CrawlRunRequest]
      |
      v
+---------------+      +----------------------+      +--------------------+
| Input Source  | ---> | CrawlPipeline        | ---> | Result Sink        |
| (Live/Fixture |      |  - per-shop loops    |      | (DB/QA/JSONL)      |
|  /Seed)       |      |  - summary logging   |      +--------------------+
+---------------+      |  - correlation scope |
                        \n      | per shop
      v
+----------------------+      +-----------------------+
| ShopCrawler           | ---> | MethodExecutor        |
|  - retry/throttle     |      |  Live or Fixture      |
|  - AttemptStart/End   |      |  (uses provider/parser)|
+----------------------+      +-----------------------+
```

## Dependency Rules
- Core contains shared models + interfaces only.
- Sources build CrawlPlan and do not depend on Sinks.
- Execution owns orchestration, retry, throttle, and method execution.
- Shops owns per-shop profiles, method compatibility, and parsers.
- Sinks own persistence + QA export + JSONL output.
- Diagnostics is utility-only; it must not depend on Execution or Sinks.

## Config Model
- Per-shop runtime config is read only from Settings.Calculator.<Shop>.
- CrawlerService.* is reserved for run-level behavior (source, throttling, retry, paths).
- Startup fails if CrawlerService.Shops is present.

## Observability Contract
- CorrelationId is required for each run.
- Logs must include CrawlStart, AttemptStart, AttemptEnd, CrawlEnd.
- Each log must emit Shop, Method, UrlHash, Attempt, DurationMs, Outcome.

## AI-Powered Link Matching (Core/AI)

```
+------------------+      +------------------+      +------------------+
| LinkFillerRunner | ---> | ClaudeLinkMatcher| ---> | ClaudeClient     |
| (Execution)      |      | (ILinkMatcher)   |      | (IClaudeClient)  |
+------------------+      +------------------+      +------------------+
        |                         |                         |
        v                         v                         v
+------------------+      +------------------+      +------------------+
| Robot Data Sheet |      | ProductFeatures  |      | Anthropic.SDK    |
| (GoogleSheets)   |      | Extractor        |      | (External API)   |
+------------------+      +------------------+      +------------------+
```

### Core/AI Components
| Component | Responsibility |
|-----------|----------------|
| `IClaudeClient` | Interface for Claude AI operations (feature extraction, comparison) |
| `ClaudeClient` | Implementation using Anthropic.SDK with JSON prompts |
| `ILinkMatcher` | Interface for finding matching product links across shops |
| `ClaudeLinkMatcher` | AI-powered link matching with search and scoring |
| `ProductFeatures` | Model for extracted product features (brand, model, storage, etc.) |
| `ProductFeatureExtractor` | Rule-based feature extraction (fallback when AI unavailable) |
| `LinkFillerRunner` | Orchestrates link filling workflow with Google Sheets updates |

### Link Matching Flow
1. **Feature Extraction**: Extract brand, model, storage, RAM, network, color from source product
2. **Query Generation**: Generate search queries optimized for target shop
3. **Candidate Search**: Search target shop and collect candidate URLs
4. **Feature Comparison**: Extract features from candidates and compare with source
5. **Scoring**: Score matches based on feature alignment (0-10 scale)
6. **Hard Rejection**: Reject mismatches on critical features (brand, model, storage)
7. **Sheet Update**: Update link column and mark color column with "byBot"

### Configuration
Claude AI settings in `appsettings.json` under `Claude` section:
- `Enabled`: Master toggle for AI features
- `ApiKey`: Anthropic API key
- `MinMatchConfidence`: Minimum score threshold (default: 7.0)
- `MaxCandidatesPerProduct`: Max candidates to evaluate per product

## Trained Link Matcher (Core/AI/Training)

A pattern-based link matching system that learns from verified mappings and provides fast, consistent matching without API calls.

```
+----------------------+      +----------------------+      +----------------------+
| TrainingDataLoader   | ---> | LinkMatcherTrainer   | ---> | TrainedLinkModel     |
| (CSV/Robot Sheet)    |      | (Pattern Learning)   |      | (Patterns + Lookups) |
+----------------------+      +----------------------+      +----------------------+
                                                                     |
                                                                     v
+----------------------+      +----------------------+      +----------------------+
| LinkMatchRequest     | ---> | TrainedLinkMatcher   | ---> | LinkMatchResult      |
| (Source Product)     |      | (Pattern Matching)   |      | (Matched URL/Score)  |
+----------------------+      +----------------------+      +----------------------+
                                       |
                                       v (fallback)
                              +----------------------+
                              | ClaudeLinkMatcher    |
                              | (AI-based Matching)  |
                              +----------------------+
```

### Core/AI/Training Components
| Component | Responsibility |
|-----------|----------------|
| `ILinkMatcher` | Interface for all link matchers (AI and trained) |
| `TrainedLinkMatcher` | Pattern-based matching using trained models |
| `LinkMatcherTrainer` | Learns patterns from verified CSV mappings |
| `TrainedLinkModel` | Stores exact matches, slug patterns, and token maps |
| `TrainingDataLoader` | Loads verified mappings from CSV files |
| `ComplianceValidator` | Validates matcher accuracy against ground truth |
| `LinkMatcherTrainingRunner` | Orchestrates training workflow |

### Training Data Model
| Class | Purpose |
|-------|---------|
| `TrainingDataSet` | Container for all verified mappings |
| `VerifiedProductMapping` | Single product with verified links per shop |
| `LearnedSlugPattern` | Pattern linking tokens to URL slugs |
| `SlugScore` | Token-to-slug mapping with frequency count |
| `TrainingDataStats` | Statistics about training data coverage |

### Matching Strategies (Priority Order)
1. **Exact Match**: Normalized product name → verified URL lookup
2. **Slug Pattern**: All required tokens present → learned URL pattern
3. **Token Scoring**: Sum token→slug scores → best scoring slug
4. **AI Fallback**: If no pattern match, delegate to `ClaudeLinkMatcher`

### Token Extraction
The trainer extracts key identifying tokens from product names:

**Model Tokens:**
- Samsung Galaxy: `galaxy`, `s24ultra`, `a55`, `zfold6`
- iPhone: `iphone`, `16promax`, `15pro`
- Xiaomi Redmi: `redmi`, `note13pro`
- AirPods: `airpods`, `pro2`, `max`
- Galaxy Buds: `buds`, `3pro`, `fe`

**Spec Tokens:**
- Storage: `128gb`, `256gb`, `512gb`, `1024gb`
- RAM: `4ram`, `8ram`, `12ram`
- Network: `5g`, `4g`

**Variant Tokens:** `pro`, `plus`, `ultra`, `max`, `lite`, `fe`

### Persian/Arabic Support
- Converts Persian digits (۰-۹) to ASCII (0-9)
- Normalizes Arabic digits (٠-٩) to ASCII
- Handles Persian storage notation: `۱۲۸ گیگ` → `128gb`

### Compliance Validation
The `ComplianceValidator` measures matcher accuracy:

| Metric | Description |
|--------|-------------|
| Accuracy | Correct / Total samples |
| Precision | Correct / (Correct + Incorrect) |
| Recall | Correct / (Correct + NoMatch) |
| HighConfidenceErrors | Wrong matches with score ≥ 8.0 |

### Explanation Reports
The training workflow generates detailed reports:
- **SUMMARY.md**: Overall accuracy, metrics, recommendations
- **items/row_NNNNN.md**: Per-item match explanations
- **ExplainLevel**: `None`, `ErrorsOnly`, `All`

## Mobile140 Reference Indexing (Core/AI/Indexing)

```
+----------------------+      +--------------------+      +------------------+
| Mobile140 Live API   | ---> | Mobile140Reference | ---> | FeaturePackFactory|
| (ProductSearch/      |      | Indexer            |      | (Converts to     |
|  Category)           |      +--------------------+      |  FeaturePacks)   |
+----------------------+             |                    +------------------+
                                     v                            |
+----------------------+      +--------------------+              v
| JSON Index Files     | <--- | ProductMatcher     | <--- +------------------+
| (mobile140_*.json)   |      | (FindAllMatches)   |      | HeadphoneFeature |
+----------------------+      +--------------------+      | Pack, MobileF... |
                                     |                    +------------------+
                                     v
                              +--------------------+
                              | CSV Link Filler    |
                              | (fill-mobile140)   |
                              +--------------------+
```

### Core/AI/Indexing Components
| Component | Responsibility |
|-----------|----------------|
| `Mobile140ReferenceIndexer` | Fetches products from Mobile140 API, extracts features, builds JSON index |
| `Mobile140ReferenceProduct` | Data model for indexed products (brand, model, storage, RAM, variants) |
| `Mobile140ReferenceIndex` | Container for products per category with metadata |
| `FeaturePackFactory` | Converts products to category-specific FeaturePacks for matching |
| `HeadphoneFeaturePack` | Headphone-specific matching fields (AudioDeviceKind, HasANC, Model) |
| `ProductMatcher` | FeaturePack-based matching with hard/soft field scoring |

### Indexing Flow
1. **API Fetch**: POST to `services.mobile140.com/client/ProductSearch/Category` with category slug
2. **Parse Response**: Extract products from `data.products.items[]` with variants
3. **Feature Extraction**: Extract brand, model, storage, RAM, etc. from Persian titles
4. **Category Detection**: Map slug to standard category code (mobile → Mobile)
5. **Confidence Scoring**: Rate extraction confidence (95% for complete, 45% for partial)
6. **JSON Export**: Save indexed products to `mobile140_{category}_reference.json`

### Link Matching Flow
1. **Load Indexes**: Read all `mobile140_*_reference.json` files
2. **Build Matchers**: Create `ProductMatcher` per category from FeaturePacks
3. **Process CSV**: For each SnappShop product row:
   - Extract features from title (brand, model, storage, etc.)
   - Convert to FeaturePack via `FeaturePackFactory.FromSnappShopProduct()`
   - For headphones: Use title-based matching with `ExtractHeadphoneModelKey()`
   - For others: Use FeaturePack matching with score threshold (80+)
4. **Fill Links**: Write matched Mobile140 URL to CSV, mark color column as "byBot"

### Headphone Model Matching
Special title-based matching for headphones due to variant complexity:
- Extracts model key from both source and target titles
- Uses specific patterns: AirPods Pro 2, Galaxy Buds 3 Pro, JBL Tune 520, etc.
- Persian normalization: ایرپاد پرو ۲ → AirPods Pro 2
- Scores based on model match + connector type (Type-C/Lightning)

### CLI Entry Points
| Command | Handler | Purpose |
|---------|---------|---------|
| `--index-mobile140-live` | `RunIndexMobile140LiveAsync()` | Fetch and index from Mobile140 API |
| `--fill-mobile140-links` | `RunFillMobile140LinksAsync()` | Match CSV products and fill links |
| `--build-mobile140-ref` | `RunBuildMobile140ReferenceAsync()` | Build index from fixture files |
