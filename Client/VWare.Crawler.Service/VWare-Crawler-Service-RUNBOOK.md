# VWare.Crawler.Service Runbook

## Quick Start
- Live crawl (Robot sheet):
  `dotnet run --project Client/VWare.Crawler.Service -- --source Live --max 50`
- Fixture crawl:
  `dotnet run --project Client/VWare.Crawler.Service -- --source Fixtures --shop GooshiOnline --fixturesPath ..\\..\\Test\\VWare.Crawler.Lab\\Fixtures`
- Seed crawl:
  `dotnet run --project Client/VWare.Crawler.Service -- --source Seeds --shop Digikala --seeds https://example.com/p/123`
- Smoke run (no DB writes, defaults to 5 attempts if `--max` omitted):
  `dotnet run --project Client/VWare.Crawler.Service -- --source Live --smoke`

## Startup Failures
- "CrawlerService.Shops is no longer supported": remove the `CrawlerService:Shops` block from appsettings.
- "Unsupported crawler method": update Settings:Calculator:<Shop>:Method or Shops/ShopMethodSupport.cs.

## Common Runtime Issues
- No attempts resolved:
  - Ensure Robot sheet is reachable and column indices are correct.
  - Confirm shop is active in Settings:Calculator.<Shop>.
- Timeouts:
  - Increase `CrawlerService:AttemptTimeoutSeconds` or reduce per-shop concurrency.
- QA export failures:
  - Verify `CrawlersQA:CredentialJsonPath` and spreadsheet permissions.

## CrawlersQA Columns
- Legacy columns remain at the left; new QA columns are appended to the right in a fixed order.
- Key diagnostics: RecordedAt, CorrelationId, RunId, Source, Shop, Method, Url, UrlHash, AttemptNo, DurationMs, Outcome, PriceRaw, PriceType, Stock, ErrorType.
- ErrorType meanings: Timeout, Http429, Http403, Http5xx, Http4xxOther, RedirectLoop, DnsOrNetwork, AuthRequired, TokenExpired, ParseMiss, NoPriceOnPage, BlockedByCaptcha, Unknown.

## Logs & Correlation
- Logs are written to `logs\\crawler-service-*.log`.
- Each run includes a CorrelationId in structured logs.
- Key events: CrawlStart, AttemptStart, AttemptEnd, CrawlEnd.

## Configuration
- Per-shop behavior: `Settings:Calculator:<Shop>`.
- Run-level controls: `CrawlerService` (source, retry, throttling, max, output paths).
