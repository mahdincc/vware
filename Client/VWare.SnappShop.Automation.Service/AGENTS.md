# Repository Guidelines

## Project Structure & Module Organization
- `Viravin.sln` at the repo root stitches together crawlers, scrapers, and auto-pricing services. Run all solution-wide commands from the repository root.
- `Client/VWare.SnappShop.Automation.Service` hosts the Windows worker that runs `Program.cs`, `SnappShopMakeAllUnavailableHostedService`, and the automation job/option classes. Configuration lives beside the project (`appsettings*.json`), while runtime logs land in `logs/`.
- `Client/VWare.SnappShop.Client` contains HTTP clients, DTOs, and auth providers used by the automation service; keep shared contracts there instead of duplicating models.
- Tests live in sibling `*.Tests` projects (for example `Client/Viravin.TapsiShop.Service.Tests`) and should mirror the namespace of the code they cover in a parallel folder tree.

## Build, Test, and Development Commands
- `dotnet restore Viravin.sln` – restore NuGet packages for every project, including the shared client and worker services.
- `dotnet build Viravin.sln --configuration Release` – compile all services and tests with nullable reference checks and analyzer warnings enabled.
- `dotnet run --project Client/VWare.SnappShop.Automation.Service --configuration Debug` – run the automation worker locally; pass `-- --DryRun=true` overrides through `appsettings.Development.json`.
- `dotnet test Viravin.sln --configuration Release` – execute every xUnit test suite; add `--filter FullyQualifiedName~SnappShop` when iterating on specific scenarios.

## Coding Style & Naming Conventions
- Projects target `net9.0` with `LangVersion=preview`, nullable reference types, and implicit usings. Use `async`/`await`, cancellation tokens, and dependency injection patterns already present in `Program.cs`.
- Follow 4-space indentation, braces on new lines, and PascalCase for public members. Private readonly fields use `_camelCase` (e.g., `_logger`), matching the existing automation job.
- Prefer expression-bodied members for trivial accessors, guard clauses for null checks, and structured logging via `ILogger`/Serilog with message templates.
- Run `dotnet format Viravin.sln` before opening a PR if analyzers or whitespace changes appear.

## Testing Guidelines
- Use xUnit with Moq (see `Viravin.TapsiShop.Service.Tests.csproj`) for new suites; colocate helper builders under a `TestAssets` namespace.
- Name test files `{TypeUnderTest}Tests.cs` and methods `Method_Scenario_Expectation`. Cover retry/backoff logic, pricing calculations, and edge-case pagination (timeouts, rate limits).
- Keep tests fast and deterministic: mock HTTP clients and inject `IOptions<T>` snapshots instead of hitting live services. Ensure any new calculator logic includes boundary tests for rounding, currency handling, and zero-stock flows.

## Commit & Pull Request Guidelines
- Follow the existing short, imperative message style (`updates`, `improvements`). Summaries should be under ~50 characters; add detail in the body when changing multiple services.
- Every PR should describe the feature/fix, reference related issues, and list the commands run (`dotnet test`, `dotnet format`, etc.). Attach scrubbed logs or screenshots when UI dashboards or external portals are affected.
- Highlight configuration or secret changes explicitly so reviewers can sync their `appsettings.Development.json` or user-secrets before testing.

## Security & Configuration Tips
- Never commit real tokens, OTP secrets, or vendor identifiers. Use `dotnet user-secrets set Snappshop:Token "<value>"` or environment variables for sensitive keys referenced in `appsettings.Development.json`.
- Keep production configuration in `appsettings.Production.json` on deployment hosts only; local overrides belong in the Development file or `Options/*.cs` defaults. Review the generated `logs/snappshop-automation-*.log` for troubleshooting instead of scattering ad-hoc console writes.
