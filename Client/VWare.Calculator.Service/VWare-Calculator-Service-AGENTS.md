# Repository Guidelines

## Project Structure & Module Organization
- `VWare.Calculator.Service` hosts the worker entry point (`Program.cs`, `Worker.cs`) and wires DI for calculator, crawler, and scraper services coming from the shared `Viravin.sln` solution.
- Use feature folders already present (`Domain`, `Infrastructure`, `Helper`, `Mapper`, `Interfaces`, `Base`) to keep pricing rules, DTOs, cache helpers, and mappings isolated; limit cross-folder dependencies to interfaces.
- Shared logic lives in sibling solutions such as `Domains/` and `Services/`; reference them through the existing project references rather than copying code.
- Configuration and secrets sit under `appsettings*.json` and `client_secrets.json`; never commit user secrets—load them through `dotnet user-secrets` instead.

## Build, Test, and Development Commands
- `dotnet restore Viravin.sln` — ensure all transitive calculator/crawler dependencies are available.
- `dotnet build Viravin.sln --configuration Release` — compile the worker plus the pricing, crawler, and scraper libraries with the Release optimizations used in production.
- `dotnet run --project VWare.Calculator.Service.csproj` — execute the Windows-service friendly worker locally for manual validation of auto-pricing flows.
- `dotnet test Viravin.sln` — run the solution-wide unit suite (create/expand calculator tests in `Services/Calculator.Tests` or similar when absent).

## Coding Style & Naming Conventions
- Target .NET 8+ and nullable-enabled C#; prefer file-scoped namespaces and expression-bodied members for concise helpers.
- Use 4-space indentation, PascalCase for public types/methods, camelCase for locals/private fields, and suffix interfaces with `I` (see `Interfaces/`).
- Encapsulate business rules in services under `Domain` or `Helper`, exposing intent-revealing method names like `CalculateAutoPriceAsync`.
- Keep logging consistent with Serilog (structured keys in `PascalCase`), and centralize retry/backoff policies inside dedicated classes.

## Testing Guidelines
- Standardize on xUnit + FluentAssertions (or MSTest if already referenced) and co-locate tests beside the module they cover (e.g., `Services/Calculator.Tests/PricingSpecs.cs`).
- Name tests using `MethodName_StateUnderTest_ExpectedBehavior` and cover both success and failure paths, especially around crawler retry logic and pricing rule boundaries.
- Aim for high coverage on calculation helpers and retry/backoff utilities; mock external sheets or HTTP dependencies via interfaces in `Interfaces/`.

## Commit & Pull Request Guidelines
- Follow the short, present-tense summaries already in history (e.g., `"improve crawler backoff"`), optionally prefixed with a scope when helpful.
- Each PR should describe the problem, solution approach, and testing evidence (command output or screenshots); link Jira/Azure item IDs when applicable.
- Include checklists for breaking changes, configuration updates, or new secrets, and request reviews from both crawler and pricing owners for cross-cutting changes.
