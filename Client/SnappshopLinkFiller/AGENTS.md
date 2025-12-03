# Repository Guidelines

## Project Structure & Module Organization
`Viravin.sln` (two directories up) wires together the Snappshop automation family: crawlers under `VWare.SnappShop.*`, pricing logic inside `VWare.Calculator.Service`, and verification suites under `Viravin.TapsiShop.Service.Tests`. This repository hosts the `SnappshopLinkFiller` console worker that reads spreadsheet rows missing public links, resolves them through `VWare.SnappShop.Client`, and writes them back. `Program.cs` contains the DI bootstrapping, `Config/AppSettings.cs` holds local credentials and API endpoints, `Models/RowModel.cs` captures the sheet schema, and `Services/` provides the Google Sheets gateway plus the Snappshop scraper abstraction. Keep unrelated experiments in sibling folders to avoid contaminating the Release build.

## Build, Test, and Development Commands
- `dotnet restore ..\..\Viravin.sln` – restore all project and test dependencies (run once per clean environment).
- `dotnet build ..\..\Viravin.sln --configuration Release` – compile the automation services with the same settings used in deployment scripts.
- `dotnet run --project SnappshopLinkFiller/SnappshopLinkFiller.csproj` – execute the filler workflow; add an edit URL argument to trigger the manual diagnostics mode shown in `Program.cs`.
- `dotnet test ..\..\Viravin.sln --configuration Release` – execute the xUnit suites (notably `Viravin.TapsiShop.Service.Tests`) before publishing crawler or pricing changes.

## Coding Style & Naming Conventions
Target `net9.0` with nullable references and implicit usings enabled. Use four-space indentation, `PascalCase` for public members, and `camelCase` for locals. Keep async methods suffixed with `Async`, return `Task`/`ValueTask`, and favor constructor or DI registration for dependencies (`ServiceCollection` in `Program.cs` is the single entry point). Guardrail logging should follow the existing `[SnappshopLinkFiller] ...` convention. When touching configuration, pull values from `AppSettings` or injected `IOptions<T>` rather than scattering constants.

## Testing Guidelines
Unit tests live in `Viravin.TapsiShop.Service.Tests` using xUnit + Moq. Follow the `MethodName_State_Result` test naming pattern and assert via `Assert.Equal`/`Assert.ThrowsAsync`. Mock `ISnappShopClient`, Google APIs, and pricing calculators to keep tests hermetic. Any new calculation or retry/backoff logic must gain coverage alongside a negative-path test (timeouts, auth failures). Run `dotnet test` locally and attach console output when filing regressions.

## Commit & Pull Request Guidelines
Recent history shows terse messages (“updates”), so raise the bar: start subjects with an imperative verb (`fix`, `refactor`, `docs`) and mention the touched subsystem (`SnappshopLinkFiller`, `Calculator`, `Crawler`). Each PR should summarize motivation, list key files (`Program.cs`, `Services/*`), link to tracking issues, and include screenshots or sample logs when behavior differs in production. Cross-link to retry/backoff or auto-pricing docs whenever the change impacts those flows.

## Security & Configuration Tips
`Config/AppSettings.cs` currently stores placeholder tokens—do not commit real credentials. Prefer environment variables, user-secrets, or CI key vaults; only keep checked-in examples that are safe to share. Never log full JWTs or Google service-account paths; redact tokens before uploading diagnostics. Rotate Snappshop tokens whenever sharing builds outside the team.
