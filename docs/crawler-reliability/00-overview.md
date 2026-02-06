# Crawler Service Reliability Plan - Master Overview

## Goal
Eliminate the need for manual QA by building automated verification layers that ensure the crawler service produces correct, complete data on every run.

## Architecture Principle
The crawler already has solid infrastructure (retry policies, circuit breakers, structured logging, health checks). What's missing is **automated verification of output correctness** - the service can run without errors but produce wrong data if a shop changes HTML structure, blocks requests silently, or returns partial results.

## Implementation Phases

| Phase | Document | Priority | What It Catches |
|-------|----------|----------|-----------------|
| 1 | [01-fixture-pipeline-tests.md](./01-fixture-pipeline-tests.md) | Critical | Parser regressions, data extraction bugs, pipeline wiring issues |
| 2 | [02-run-summary-assertions.md](./02-run-summary-assertions.md) | Critical | Silent failures, zero-product runs, price anomalies in production |
| 3 | [03-canary-crawl-alerts.md](./03-canary-crawl-alerts.md) | High | Infrastructure issues, shop layout changes, blocking - detected within hours |
| 4 | [04-shop-parser-contract-tests.md](./04-shop-parser-contract-tests.md) | High | Individual parser breakage per shop |
| 5 | [05-enrichment-queue-health.md](./05-enrichment-queue-health.md) | Medium | AI pipeline degradation, queue pressure, stuck handlers |
| 6 | [06-db-consistency-checks.md](./06-db-consistency-checks.md) | Medium | Data integrity, orphaned runs, duplicate records |

## Project Structure (New Files)

```
VWare/
├── Client/
│   └── VWare.Crawler.Service/
│       ├── Core/
│       │   └── Guards/                          ← NEW: Production runtime guards
│       │       ├── IRunGuard.cs
│       │       ├── SuccessRateGuard.cs
│       │       ├── ZeroProductGuard.cs
│       │       ├── PriceSanityGuard.cs
│       │       ├── DurationAnomalyGuard.cs
│       │       └── RunGuardPipeline.cs
│       ├── Canary/                              ← NEW: Canary crawl subsystem
│       │   ├── CanaryCrawlService.cs
│       │   ├── CanaryCrawlOptions.cs
│       │   ├── CanaryAlertSender.cs
│       │   └── ICanaryAlertSink.cs
│       ├── Infrastructure/
│       │   └── TelegramAlertSink.cs             ← NEW: Telegram integration
│       └── Configuration/
│           └── RunGuardOptions.cs               ← NEW: Guard thresholds
│
├── Client/VWare.Crawler.Service.Tests/
│   ├── Pipeline/                                ← NEW: Pipeline integration tests
│   │   ├── FixturePipelineTests.cs
│   │   └── TestResultSink.cs
│   ├── Guards/                                  ← NEW: Guard unit tests
│   │   ├── SuccessRateGuardTests.cs
│   │   ├── ZeroProductGuardTests.cs
│   │   ├── PriceSanityGuardTests.cs
│   │   └── DurationAnomalyGuardTests.cs
│   ├── Parsers/                                 ← NEW: Parser contract tests
│   │   └── ShopParserContractTests.cs
│   ├── Enrichment/                              ← NEW: Queue health tests
│   │   └── LlmEnrichmentQueueTests.cs
│   └── Persistence/                             ← NEW: DB consistency tests
│       └── CrawlerRepositoryConsistencyTests.cs
│
└── Test/VWare.Crawler.Lab/Fixtures/             ← EXISTING: Fixture HTML files
    ├── Snappshop/
    ├── Digikala/
    ├── mobile140/
    ├── Kalamik Pages/
    ├── Gooshi-Online/
    └── ... (20+ shop directories)
```

## Key Interfaces & Classes Referenced

| Component | Namespace | File |
|-----------|-----------|------|
| `CrawlPipeline` | `VWare.Crawler.Service.Execution` | `Execution/CrawlPipeline.cs` |
| `ShopCrawler` / `IShopCrawler` | `VWare.Crawler.Service.Execution` | `Execution/ShopCrawler.cs` |
| `IResultSink` | `VWare.Crawler.Service.Sinks` | `Sinks/IResultSink.cs` |
| `CrawlResultSink` | `VWare.Crawler.Service.Sinks` | `Sinks/CrawlResultSink.cs` |
| `CrawlerRepository` / `ICrawlRepository` | `VWare.Crawler.Service.Sinks` | `Sinks/CrawlerRepository.cs` |
| `CrawlRunSummary` | `VWare.Crawler.Service.Domain` | `Core/Domain/CrawlRunSummary.cs` |
| `CrawlParseResult` | `VWare.Crawler.Service.Domain` | `Core/Domain/CrawlParseResult.cs` |
| `CrawlFetchResult` | `VWare.Crawler.Service.Domain` | `Core/Domain/CrawlFetchResult.cs` |
| `CrawlRunRequest` | `VWare.Crawler.Service.Domain` | `Core/Domain/CrawlRequest.cs` |
| `CrawlPlan` | `VWare.Crawler.Service.Domain` | `Core/Domain/CrawlPlan.cs` |
| `CrawlAttempt` | `VWare.Crawler.Service.Domain` | `Core/Domain/CrawlAttempt.cs` |
| `NormalizedOffer` | `VWare.Crawler.Service.Domain` | `Core/Domain/NormalizedOffer.cs` |
| `ILlmEnrichmentQueue` | `VWare.Crawler.Service.Core.Enrichment` | `Core/Enrichment/ILlmEnrichmentQueue.cs` |
| `LlmEnrichmentQueue` | `VWare.Crawler.Service.Core.Enrichment` | `Core/Enrichment/LlmEnrichmentQueue.cs` |
| `FixtureCatalog` | `VWare.Crawler.Service.Sources` | `Sources/FixtureCatalog.cs` |
| `FixtureInputSource` | `VWare.Crawler.Service.Sources` | `Sources/FixtureInputSource.cs` |
| `ShopParserRegistry` | `VWare.Crawler.Service.Shops` | `Shops/ShopParserRegistry.cs` |
| `IBotService` | `VWare.TelegramBot.Service` | `TelegramBot.Sevice/Services/IBotService.cs` |

## Existing Test Framework
- **Framework:** xUnit
- **Assertions:** FluentAssertions
- **Mocking:** Moq
- **Project:** `Client/VWare.Crawler.Service.Tests/VWare.Crawler.Service.Tests.csproj` (net9.0)

## Configuration Sections (appsettings.json)

New sections to add:
```jsonc
{
  // Phase 2: Run guards
  "RunGuards": {
    "Enabled": true,
    "MinSuccessRate": 0.8,
    "MaxZeroProductShops": 0,
    "PriceFloorIRR": 1000,
    "PriceCeilingIRR": 500000000,
    "MaxDurationMultiplier": 3.0
  },

  // Phase 3: Canary crawl
  "CanaryCrawl": {
    "Enabled": true,
    "IntervalHours": 6,
    "TelegramChatId": "",
    "TelegramBotToken": "",
    "MaxSeedsPerShop": 2,
    "TimeoutSeconds": 120
  }
}
```

## Execution Order

1. Start with Phase 1 (fixture tests) — gives immediate regression safety
2. Phase 2 (run guards) — catches production issues without new infrastructure
3. Phase 3 (canary + Telegram) — early warning system
4. Phases 4-6 — deepen coverage incrementally
