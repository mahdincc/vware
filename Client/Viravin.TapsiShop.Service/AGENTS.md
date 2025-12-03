# Repository Guidelines

## Project Structure & Module Organization
Viravin.sln contains the .NET 8 services. Core source lives under `src/` with crawler, scraper, and pricing logic grouped per feature. Shared utilities and config files (such as `appsettings.*.json`) sit beside their consuming projects. Tests are placed under `tests/`, mirroring the structure of their target modules, and fixtures for crawler simulations live in `tests/Resources`.

## Build, Test, and Development Commands
- `dotnet restore`: downloads NuGet dependencies for every project before builds or CI.
- `dotnet build --configuration Release`: compiles all projects with production-ready optimizations.
- `dotnet test`: runs the xUnit suites; add `--filter FullyQualifiedName~Calculator` when focusing on auto-pricing helpers.

## Coding Style & Naming Conventions
Use 4-space indentation, PascalCase for public types/methods, camelCase for locals and private fields, and prefix interfaces with `I`. Keep crawlers and scrapers loosely coupled via dependency injection. Document non-obvious pricing formulas with XML comments, and reserve expression-bodied members for trivial logic. Run `dotnet format` before a PR to keep the style consistent.

## Testing Guidelines
Tests rely on xUnit. Name test classes `<UnitUnderTest>Tests` and methods `Method_State_Expectation`. Cover auto-pricing calculations, retry/backoff behavior, and scraper error handling. Supply representative fixtures to emulate API throttling and price anomalies. Run `dotnet test --collect:"XPlat Code Coverage"` to verify critical regions maintain coverage.

## Commit & Pull Request Guidelines
Write imperative, descriptive commit messages (e.g., `Add exponential backoff to crawler`). Each PR should include the problem statement, summary of changes, linked issues, and any logs or screenshots that help reviewers verify crawler behavior. Ensure `dotnet restore`, `dotnet build --configuration Release`, and `dotnet test` all succeed locally before requesting review.
