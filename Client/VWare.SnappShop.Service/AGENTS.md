# Repository Guidelines

## Project Structure & Module Organization
The SnappShop API lives in `Client/VWare.SnappShop.Service`; `Program.cs` wires Serilog, EF Core, and the HTTP pipeline. Endpoints inside `Controllers/` delegate to shared logic in `Services/SnappShopAdmin` (the auto-pricing calculators sit in `Services/SnappShopAdmin/Services/ProductService.cs` and `/Automation`). Crawler and retry helpers are consolidated inside `Services/Crawler`. `Infrastructure/` supplies controller base types plus `DbService`, and `Models/` keeps camelCase DTOs to match SnappShop payloads. Operational drops live in `snappshop_out/`, `exports/`, `logs/`, and `health/`; keep those folders scrubbed so no sensitive data lands in Git.

## Build, Test, and Development Commands
- `dotnet restore Viravin.sln` - restores Domains, Persistence, Crawler, Client, and Admin projects.
- `dotnet build Viravin.sln --configuration Release` - solution build with nullable, analyzers, and EF migrations validated.
- `dotnet run --project Client/VWare.SnappShop.Service/VWare.SnappShop.Service.csproj` - runs the API on `http://localhost:1360`.
- `pwsh ./snappshop_run_and_load.ps1` - orchestrates crawl -> pricing -> DB load; use `snappshop_crawl.ps1` or `snappshop_load_to_db.ps1` when isolating a phase.

## Coding Style & Naming Conventions
Target `net9.0` preview with four-space indentation, PascalCase members, and `Async` suffixes (see `ProductController.ListAsync`). Prefer guard clauses over nested conditionals, resolve HTTP clients via `IHttpClientFactory`, and log with `ILogger<T>` plus Serilog sinks. Configuration belongs in `appsettings*.json` plus environment variables; no secrets or connection strings in source. Keep request models camelCase and return operation status through `FluentResults`.

## Testing Guidelines
Look at `Client/Viravin.TapsiShop.Service.Tests` for the current xUnit plus Moq pattern (`Method_underCondition_expectedResult`). New SnappShop work should add a dedicated tests project under `/Client` or `/tests`, mock crawler and admin transports, and cover auto-pricing calculators as well as retry/backoff logic with sanitized fixtures from `snappshop_out/`. Run `dotnet test Viravin.sln --filter FullyQualifiedName~SnappShop` before every pull request.

## Commit & Pull Request Guidelines
Recent history favors short lowercase subjects ("updates"). Prefer `scope: imperative summary`, e.g., `crawler: add exponential backoff jitter`, and keep each commit focused. PRs should explain the problem, mention affected endpoints, link Jira or GitHub issues, and paste `dotnet build --configuration Release` plus the relevant `dotnet test` output. Include sample payloads or screenshots for API changes and highlight any config or scheduling impacts.

## Security & Configuration Tips
Database strings resolve from `appsettings.json` (`DefaultConnection` -> `VWareDB` fallback); override them via environment variables or user secrets instead of editing committed files. Keep raw tokens in the untracked `credentials/` folder and inject them at runtime. `health/last_success.txt` and `last_error.txt` are automation owned, so avoid manual edits. Always scrub PII before committing anything beneath `snappshop_out/` or `logs/`.
