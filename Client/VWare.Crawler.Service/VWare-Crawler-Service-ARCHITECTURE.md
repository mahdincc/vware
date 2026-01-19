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
