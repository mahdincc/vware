# Repository Guidelines

## Project Structure & Module Organization
`VWare.SnappShop.Client` is a .NET 9 class library that lives inside the wider `Viravin.sln`. Source files such as `SnappShopClient.cs`, `SnappShopClientOptions.cs`, and the various `ISnappShop*` provider interfaces sit at the repository root, keeping each authentication strategy in its own file. Build artifacts land in `bin/` and `obj/` and should not be committed. Any future unit tests or samples should mirror this layout under a `Tests/` or `Samples/` directory so intent is obvious.

## Build, Test, and Development Commands
- `dotnet restore Viravin.sln` – restores NuGet dependencies for the solution.
- `dotnet build Viravin.sln --configuration Release` – validates the client plus referenced services with production settings.
- `dotnet test Viravin.sln` – runs the test suite once unit projects exist; prefer `--filter` for targeted runs while iterating on auto-pricing work.

## Coding Style & Naming Conventions
Target .NET 9 with nullable reference types enabled. Use four-space indentation, `var` for obvious types, and expression-bodied members when it improves readability. Public classes, records, and enums follow `PascalCase`, private fields `_camelCase`, and async methods should end with `Async`. Keep HTTP, crawler, or pricing constants in dedicated static classes (e.g., `SnappShopRoutes`). Document non-trivial flows with XML comments so downstream SDK consumers can generate API docs.

## Testing Guidelines
Prefer xUnit for new projects and co-locate tests next to their feature folder (e.g., `Tests/SnappShopClientTests.cs`). Name tests using the `MethodName_State_ExpectedBehavior` pattern. Add regression tests for pricing calculations, retry/backoff policies, and scraper error handling before large refactors. Aim for high coverage on business rules and any request-signing logic, even if simple DTOs remain untested.

## Commit & Pull Request Guidelines
Write conventional-style commit subjects (`feat: add otp auth retries`) followed by concise bodies describing motivation. Each PR should reference the relevant issue, describe rollout or migration steps, attach screenshots/log excerpts when UX or crawler output changes, and list manual test commands (build/test). Keep PRs small, with auto-pricing refactors and crawler retries split into separate reviews.

## Architecture & Operational Notes
`SnappShopClient` orchestrates authentication through provider abstractions (`ISnappShopAuthProvider`, `SnappShopCompositeAuthProvider`, OTP/token providers). When extending behaviors—like plugging in exponential backoff or new scraper endpoints—prefer adding strategy implementations rather than branching the client. Keep secrets out of code by wiring configuration through `SnappShopClientOptions` and environment variables.
