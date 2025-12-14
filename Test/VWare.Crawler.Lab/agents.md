# VWare.Crawler.Lab

## What this service is
VWare.Crawler.Lab is the single-run crawler harness that mirrors the VWare.Calculator.Service execution pipeline, but isolates a single shop/provider so engineers can exercise warm-up/list/product flows, telemetry, and throttling in a controlled environment. Each run spins up one provider, reuses the same crawler profiles as Calculator (method, attempt counts, pacing), and emits JSONL telemetry plus an end-of-run summary so tuning can be validated before promoting changes to production.

## Why Crawler.Lab exists (vs Calculator)
- **Lab**: on-demand, single-shop execution meant for debugging, fixture replay, and policy tuning. It is CLI-driven, never fan-outs to other shops, and can point at fixtures or Google Sheets without touching production services.
- **Calculator**: orchestrates all active shops concurrently on schedules and writes results back to downstream systems. Its runs cannot be easily stopped/resumed for iterative testing.
- Crawler.Lab therefore mirrors Calculator’s settings (`Settings:GoogleSheet`, `Settings:Calculator:*`) but adds CLI/env overrides, offline fixture mode, and richer telemetry to quickly detect captcha/circuit issues before Calculator deployments.

## Supported sources
- `GoogleSheet` (default): pulls rows from the configured sheet using the same column indexes as Calculator (`Settings:GoogleSheet:ColumnIndex`).
- `Urls`: accepts raw URLs provided via one or more `--url` arguments (helpful for tight repro cases).
- `Fixtures`: loads saved HTML from `Fixtures\Kalamik Pages` (or a custom path via `--fixture`) so parsing can be validated offline without hitting the real site. Currently restricted to Kalamik.

## How to run
All commands must be executed from `Test\VWare.Crawler.Lab`.

### PowerShell examples
```
cd "D:\Games\V Ware\codex\VWare\Test\VWare.Crawler.Lab"

# Run a single shop from Google Sheet
dotnet run --configuration Release -- `
  --shop Kalamik `
  --source GoogleSheet `
  --sheet "Robot - Data Model" `
  --max 50 `
  --output "logs\kalamik-run.jsonl"

# Run a single shop from direct URLs
dotnet run --configuration Release -- `
  --shop Zitro `
  --source Urls `
  --url https://example.com/product123 `
  --url https://example.com/product456 `
  --output "logs\zitro-run.jsonl"

# Run fixture/offline parsing mode (Kalamik only)
dotnet run --configuration Release -- `
  --shop Kalamik `
  --source Fixtures `
  --fixture ".\Fixtures\Kalamik Pages" `
  --output "logs\kalamik-fixtures.jsonl"
```

### CLI override precedence
For every setting, Crawler.Lab resolves values in this order: **command-line arguments > environment variables > appsettings files**. CLI arguments such as `--shop`, `--source`, `--sheet`, `--output`, `--warmup`, `--list`, and `--variants` always win. Env vars use the `VWARE_LAB_*` prefix for general settings and specific `KALAMIK_*` vars for policy tiers; anything not overridden falls back to `appsettings.{Environment}.json`.

## Configuration model
- Lab reads layered configs exactly like Calculator: `appsettings.json`, then `appsettings.{DOTNET_ENVIRONMENT}.json` (Development/Production), then environment variables, then CLI overrides.
- Keys mirror Calculator:
  - `Settings:CredentialsPath` and `Settings:GoogleSheet` (SpreadId, Name, StartIndex, ColumnRange, ColumnIndex map).
  - `Settings:Calculator:<ShopName>` (Method, ShowChrome, NumberCrawlAttempts, TaskDelay, BatchSizeForRunTasks) are reused as per-shop profiles.
  - `Lab` section adds per-shop overrides (warm-up/list URLs, variant mode defaults, circuit tier hints).
- Environment overrides:
  - `VWARE_LAB_Settings__GoogleSheet__SpreadId`, `VWARE_LAB_Settings__CredentialsPath`, etc., to align with Microsoft configuration binding.
  - Kalamik policy tiers respect `KALAMIK_DELAY_MIN_SECONDS`, `KALAMIK_DELAY_MAX_SECONDS`, `KALAMIK_TIER1_MINUTES`, `KALAMIK_TIER2_MINUTES`, `KALAMIK_TIER3_MIN_HOURS`, `KALAMIK_TIER3_MAX_HOURS`.

## Google Sheet ingestion
- The lab sheet reader uses the same column indexes as Calculator to map rows to `CrawlSeed` objects (`<Shop>NameLink`, `<Shop>NameColor`, `<Shop>NameWarranty`).
- Rows are read in row order starting from `Settings:GoogleSheet:StartIndex`, ensuring deterministic ordering.
- Empty or malformed URLs are skipped with telemetry entries of `Outcome=skipped` and `Message=invalid-url`. Valid rows include hints (Color/Warranty) if columns exist; they are trimmed and passed to the provider for variant selection.
- `--max` caps the number of seeds per run. Source metadata (`sheet`, `cli`, `fixture`) is stored alongside the row for traceability.

## Outputs
- Each request/variant produces a JSON Lines entry at the chosen `--output` path (default `logs\lab-run.jsonl`). Fields include: `shop`, `rowIndex`, `url`, `urlKind` (warmup/list/product/ajax/fixture), `outcome` (success/captcha/network/parsefail/skipped), pricing data, SKU/MPN, hints, `selectedColor`, `selectedWarranty`, `elapsedMs`, `attempt`, `httpStatus`, `cookieReuse`, circuit state snapshot (`hostState`, `hostPauseMs`, `circuitUntil`, `circuitReason`, `inflight`), and optional telemetry like `message` or `variantId`.
- After the run, a summary line (`type=summary`) captures: total entries, successes, captcha hits, average duration (ms), observed requests/minute, run duration (seconds), number of circuit trips, captcha hits counted by the policy, success rate, and captcha rate.
- Use any JSONL viewer or `Get-Content` to inspect outputs; downstream automation can stream these files for regression tracking.

## Kalamik-specific behavior
- **Warm-up/list traversal**: `KalamikProviderBehavior` enforces a warm-up URL list (e.g., `/fa/`, category pages) and optional listing URLs before hitting product pages. CLI flags `--warmup`/`--list` append to defaults.
- **CAPTCHA handling**: CAPTCHA detections emit `Outcome=captcha` with host state info, are never retried immediately, and feed into the shared `KalamikPolicy` circuit breaker (tiered: ~5 min, 30 min, 2–6 hours). No “abort entire run” logic remains.
- **Variant crawling**: default mode only fetches the page’s default selection to reduce AJAX amplification. Use `--variants all` (or `Lab:Shops:Kalamik:VariantMode`) to crawl every color/variant; variant AJAX calls inherit the same pacing window (`VariantDelayMin/MaxSeconds`) and are skipped if the first AJAX request gets CAPTCHA’d.
- **Circuit tuning**: durations can be overridden via `Lab:Shops:Kalamik:Policy` or `KALAMIK_*` env vars. Host snapshots are emitted in telemetry so throttling behavior can be verified.
- **AJAX pacing**: product variant price calls respect the same delay window with jitter and bail out when the host state is open but warmed to avoid bursts.

## Testing
- Run the lab project build/tests before committing:
  - `dotnet build D:\Games\V Ware\codex\VWare\Test\VWare.Crawler.Lab\VWare.Crawler.Lab.csproj`
  - `dotnet test D:\Games\V Ware\codex\VWare\Services\Crawler.Tests\Crawler.Tests.csproj`
- `Services\Crawler.Tests` contains policy tests (`KalamikPolicyTests.cs`) and provider parsing tests (`KalamikProviderTests.cs`). Add fixture-driven tests referencing `Fixtures\Kalamik Pages` when updating parsing logic.
- Current builds emit NU1603 warnings from Google Sheets API version mismatches; these are tracked and tolerated in Lab until the shared dependency is pinned.
