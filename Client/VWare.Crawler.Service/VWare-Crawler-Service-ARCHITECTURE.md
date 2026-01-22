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
