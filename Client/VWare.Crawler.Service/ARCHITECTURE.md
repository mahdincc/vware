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
