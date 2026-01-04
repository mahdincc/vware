# TapsiShop Service Runbook

## Overview

Viravin.TapsiShop.Service calculates prices from VWareDB crawler data, normalizes values to Rial, and pushes price + stock updates to the TapsiShop vendor API. It also supports reconciliation and webhook listening.

## How to Run

### QA mode (no API writes)
```
dotnet run --project Client/Viravin.TapsiShop.Service -- --tapsi-auto-update --qa-mode
```
- Computes pricing and writes a CSV report under `Cache\Reports`.
- API calls are blocked by `TapsiApiGuard`.

### Live mode (push updates)
```
dotnet run --project Client/Viravin.TapsiShop.Service -- --tapsi-auto-update
```

Optional flags:
- `--push-only-diffs` (default on via config)
- `--diff-tolerance-rial 0` (tolerance for drift comparison)

### Reconcile (drift report)
```
dotnet run --project Client/Viravin.TapsiShop.Service -- --reconcile --diff-tolerance-rial 0
```
- Produces JSON drift report in `Cache\Reports`.
- Exit code 1 when mismatches are detected.

### Webhook listener
```
dotnet run --project Client/Viravin.TapsiShop.Service -- --webhook-listener
```
- Starts an HttpListener using `TapsiWebhook:ListenPrefix`.
- Validates `TapsiShop.Hub.Webhook-Authorization` header.
- Responds `{ "succeed": true }` on successful processing.

## Required Configuration

Minimum required keys in `appsettings.json`:
- `Settings:TapsiShopAuthorization`
- `Settings:TapsiShopSkuColumn`
- `Settings:TapsiShopStock`
- `Settings:SheetName`, `Settings:SheetColumnRange`
- `GoogleSheet:CredentialsPath`
- `TapsiPricing:*` (margin + rounding settings)
- `TapsiApi:*` (batching + retries)
- `TapsiShop:BaseUrl`

Token persistence:
- `TapsiTokenStore:Enabled` and `TapsiTokenStore:FilePath`

Webhook:
- `TapsiWebhook:Enabled`, `TapsiWebhook:ListenPrefix`, `TapsiWebhook:AuthorizationToken`

## Safe Defaults

Start in QA mode and enable live updates only after the CSV report looks correct:
```
TapsiApi:Enabled=false
TapsiApi:DryRun=true
TapsiApi:PushOnlyDiffs=true
```

## Common Failures and Remediation

### 401 Unauthorized
- Cause: expired or revoked token.
- Fix: ensure `Settings:TapsiShopAuthorization` is valid and `TapsiTokenStore` is writable; restart the service.

### 400/422 Validation error
- Cause: non-multiple-of-10 price or invalid SKU.
- Fix: verify `TapsiPriceNormalizer` output via the CSV report; correct SKU mapping in the sheet.

### 429/5xx from Tapsi
- Cause: rate limits or transient failures.
- Fix: increase `TapsiApi:DelayBetweenBatchesMs` and `TapsiApi:MaxRetries`.

### Report not generated
- Cause: `TapsiApi:ReportEnabled=false` or no rows processed.
- Fix: enable report output and confirm sheet rows are marked `ok`.

## Operational Notes

- All prices sent to Tapsi are **Rial** and must be multiples of 10.
- Use `PushOnlyDiffs` to minimize side effects and load.
- Reconcile weekly to detect drift.
