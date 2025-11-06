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
