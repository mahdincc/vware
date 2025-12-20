# Mobile140 API Integration Plan

## Registration
- Register a typed HttpClient for `Mobile140ApiClient` with base address `https://services.mobile140.com/client/`.
- Bind `Mobile140ApiClientOptions` from configuration (headers, timeout, retries, optional Authorization header).
- Inject the typed client into `Mobile140Provider` via DI (avoid newing HttpClient in production).

## Pipeline Wiring
- Ensure `Settings:Calculator:Mobile140:Method` is `Api` across environments.
- Keep `ShopMethodSupport` aligned with API-only execution (optional: remove Selenium for Mobile140).
- Keep crawler throttling conservative (suggestion: 1-2 rps, reuse default retry/backoff).

## Retirement Plan
- Remove/disable the old Selenium Mobile140 flow once API parity is confirmed in staging.
- Keep fixture parser in the fixture pipeline for regression checks.
