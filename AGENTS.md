# Codex Work Instructions

## Stack
- .NET 8 / C#
- Solution: Viravin.sln (crawler, scraper, and auto-pricing logic)

## Build & Test
- Run: dotnet restore
- Build: dotnet build --configuration Release

## Goals
- Refactor and document auto-pricing logic.
- Add retry/backoff to crawlers.
- Optimize scraping speed and error handling.
- Add unit tests for main calculation functions.

## VWare.Crawler.Service Developer Contract
- Single runtime pipeline: all modes flow through Execution/CrawlPipeline.
- Single per-shop config source: Settings.Calculator.<Shop> only. CrawlerService.Shops is forbidden at runtime.
- Keep provider behavior identical unless fixing a confirmed bug.
- Structured crawl logs are required: CrawlStart/AttemptStart/AttemptEnd/CrawlEnd with correlation id.

## Adding a Shop (Checklist)
1) Add the shop creator in Services/Crawler and wire it into Shops/ShopRuntimeProfileResolver.cs.
2) Add supported methods in Shops/ShopMethodSupport.cs (fail-fast gate depends on this).
3) Add sheet schema + mapping support in Sources/GoogleSheetRobotDataModelReader.cs and Shops/ShopMappingResolver.cs.
4) Add fixture parser in Shops/Parsers if fixture-based tests are used.
5) Add config block under Settings:Calculator:<Shop> in appsettings.
6) Verify crawl run with --shop and --source Seeds/Fixtures before Live.

## Rules
- No duplicate pipelines or parallel orchestrators.
- Do not introduce new per-shop config sources.
- Respect retry/throttle defaults in CrawlerService settings.
- Preserve SupplierColorRaw and sheet-first warranty semantics.
- Update ARCHITECTURE.md and RUNBOOK.md when adding new shops or modes.
