# Crawler Architecture Audit

## Directory Map (Client/VWare.Crawler.Service)
- Core: domain models + interfaces shared across pipeline.
- Configuration: runtime settings and CLI options.
- Sources: input sources (Robot sheet, fixtures, seeds).
- Execution: retry/throttle, method executors, pipeline orchestration.
- Shops: runtime profile mapping + parsers.
- Sinks: persistence, QA export, JSONL output.
- Diagnostics: hashing, error classification, fixture validation.

## Clustering (Responsibilities)
| Cluster | Files/Components |
| --- | --- |
| Hosting / Worker scheduling | Program.cs, CrawlerWorker.cs |
| Input sources | Sources/* |
| Shop mapping & method resolution | Shops/ShopRuntimeProfileResolver.cs, Shops/ShopMappingResolver.cs, Shops/ShopMethodSupport.cs |
| Crawl orchestration & concurrency | Execution/CrawlPipeline.cs, Execution/ShopCrawler.cs, Execution/ShopThrottle.cs |
| Retry & resiliency | Execution/CrawlRetryPolicy.cs, Execution/LiveMethodExecutor.cs |
| Parsing & extraction | Shops/Parsers/*, Execution/FixtureMethodExecutor.cs |
| Persistence & output | Sinks/* |
| Diagnostics/logging | Diagnostics/* |

## Dead Code Paths Removed
- Persistence/CrawlerDataPersister.cs (unreferenced)
- Persistence/CanonicalVariantResolver.cs (unreferenced)
- Orchestration/RobotSheetCrawler.cs (duplicate pipeline)
- Orchestration/CrawlerOrchestrator.cs (duplicate pipeline)

## Duplicates Consolidated
- Single pipeline via Execution/CrawlPipeline.cs (replaces multiple orchestrators).
- Single per-shop runtime config via Settings.Calculator (CrawlerService.Shops removed from runtime).
- Single throttle + retry policy (Execution/ShopThrottle.cs + Execution/CrawlRetryPolicy.cs).

## Config Drift Risks (Mitigations)
- CrawlerService.Shops removed from runtime; startup gate fails if present.
- Shop method compatibility validated at startup via Shops/ShopMethodSupport.cs.

