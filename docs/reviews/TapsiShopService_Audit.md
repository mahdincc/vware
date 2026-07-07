# TapsiShop Service Audit Report

Date: 2026-01-01  
Service: Viravin.TapsiShop.Service  
Baseline: VWare.Calculator.Service (SnappShop patterns)

## Executive Verdict

Can we use it in production today? **YES, with conditions.**

Conditions to proceed safely:
- Run one QA/dry-run and review the CSV report output for pricing anomalies and missing supplier data.
- Enable `PushOnlyDiffs` in config (default) and keep `DiffToleranceRial` at 0 until drift is understood.
- Confirm token refresh works in the target environment and that the token store path is writable.

## 1) Architecture Map

**Entrypoints**
- CLI/interactive runner with modes: auto-update, reconcile, webhook listener, sync: `Program.cs#L46`, `Program.cs#L62`, `Program.cs#L81`
- Price update worker: `Worker.cs#L186`
- Reconciliation: `Core/TapsiPriceVerificationService.cs#L154`
- Webhook listener: `Services/TapsiWebhookListener.cs#L29`
- Product sync (sheet updates): `Program.cs#L487`

**End-to-end flow**
```
CLI/Service Host
  |
  v
Worker (reads sheet) ------------------------------+
  |                                               |
  |-> TapsiPricingInputMapper -> SupplierPriceProvider -> VWareDB.Products
  |      (SKU mapping)           (buy price in Toman)
  |                                               |
  |-> TapsiPricingEngine (Rial) -> TapsiPriceNormalizer (multiple of 10)
  |                                               |
  |-> Batch updates -> TapsiShopApiClient (PUT /products)
                      |-> TokenManager -> refresh-token -> File token store
                      |-> Retry/backoff + 401 refresh
  |
  +-> ReportWriter (CSV) + per-run summary logs

Reconcile mode:
  TapsiPriceVerificationService -> TapsiShopApiClient (GET /products/{page}/{size})
  -> drift report (JSON)

Webhook mode:
  HttpListener -> validate header -> dedupe requestId -> 200 {succeed:true}
```

**Config sources**
- `Settings`: Google Sheet, SKU/HSIN columns, auth token, stock defaults: `appsettings.json#L6`
- `TapsiPricing`: margin/rounding/currency conversion: `appsettings.json#L108`
- `TapsiApi`: batching, retries, reports: `appsettings.json#L147`
- `TapsiTokenStore`: persisted token cache: `appsettings.json#L163`
- `TapsiWebhook`: listener settings: `appsettings.json#L167`
- `TapsiShop`: base URL + page size: `appsettings.json#L173`

## 2) Parity Checklist vs VWare.Calculator.Service

### Deterministic pricing pipeline
| Item | TapsiShop | Calculator | Evidence |
| --- | --- | --- | --- |
| Consistent rounding rules | PASS | PASS | `Core/TapsiPricingEngine.cs#L251`, `VWare.Calculator.Service/Infrastructure/SnappShopPricingEngine.cs#L74` |
| Currency conversion explicit | PASS | PASS | `Core/TapsiSupplierPriceProvider.cs#L207`, `Options/TapsiPricingOptions.cs#L22` |
| Min margin guard | PASS | PASS | `Core/TapsiPricingEngine.cs#L120`, `VWare.Calculator.Service/Infrastructure/SnappShopPricingEngine.cs#L36` |
| Max margin guard | PASS | PASS | `Core/TapsiPricingEngine.cs#L139`, `VWare.Calculator.Service/Infrastructure/SnappShopPricingEngine.cs#L38` |
| Min/max price guard | FAIL | PASS | `VWare.Calculator.Service/Infrastructure/SnappShopPricingEngine.cs#L67` |
| Competitor rules | FAIL | PASS | Calculator rules in `VWare.Calculator.Service/Infrastructure/Core.cs#L1411` |

### Batch & throughput
| Item | TapsiShop | Calculator | Evidence |
| --- | --- | --- | --- |
| Batching strategy | PASS | PASS | `Worker.cs#L338`, `VWare.Calculator.Service/Infrastructure/Core.cs#L710` |
| Backoff/retry | PASS | PASS | `Services/TapsiShopApiClient.cs#L173` |
| Throttling between batches | PASS | PARTIAL | `Worker.cs#L484` |

### Idempotency
| Item | TapsiShop | Calculator | Evidence |
| --- | --- | --- | --- |
| Stable referenceCode per SKU | PASS | N/A | `Worker.cs#L401` |
| Dedup repeated SKU updates | PASS | PARTIAL | `Worker.cs#L359` |

### Safety modes
| Item | TapsiShop | Calculator | Evidence |
| --- | --- | --- | --- |
| QA/DryRun mode blocks API | PASS | PASS | `Core/TapsiApiGuard.cs#L9`, `VWare.Calculator.Service/Infrastructure/Qa/SnappShopApiSink.cs#L94` |
| QA report sink | PASS (CSV) | PASS (Sheets) | `Core/TapsiReportWriter.cs#L8`, `VWare.Calculator.Service/Infrastructure/Qa/GoogleSheetsQaSink.cs#L30` |

### Observability
| Item | TapsiShop | Calculator | Evidence |
| --- | --- | --- | --- |
| Structured logs + run correlation | PASS | PARTIAL | `Worker.cs#L189`, `VWare.Calculator.Service/Infrastructure/Core.cs#L1837` |
| Per-item failure logs | PASS | PASS | `Worker.cs#L1135` |
| Per-run summary counters | PASS | PASS | `Worker.cs#L619` |

### Data integrity
| Item | TapsiShop | Calculator | Evidence |
| --- | --- | --- | --- |
| Uses stable SKU identity | PASS | PASS | `Core/TapsiPricingInputMapper.cs#L48` |
| Missing crawler data handled | PASS | PASS | `Core/TapsiSupplierPriceProvider.cs#L192` |

### Operational robustness
| Item | TapsiShop | Calculator | Evidence |
| --- | --- | --- | --- |
| Retries avoid duplicate effects | FAIL | PARTIAL | Retry has no external idempotency store |
| Partial success handling | PASS | PARTIAL | `Core/TapsiUpdateResponseParser.cs#L9`, `Worker.cs#L1290` |
| Replay/resume after crash | FAIL | PARTIAL | No state store in Tapsi; Calculator keeps state in Core pipeline |

## 3) Tapsi API Compliance Checklist

| Requirement | Status | Evidence |
| --- | --- | --- |
| PUT /web/hub/vendors/v1/products | PASS | `Services/TapsiShopApiClient.cs#L96` |
| Header `TapsiShop.Hub.Authorization` | PASS | `Services/TapsiShopApiClient.cs#L239` |
| Payload `specialprice` lowercase | PASS | `Domains/Domains/ViewModels/TapsiShop/TapsiProductViewModel.cs#L19` |
| Price in Rial + multiple of 10 | PASS | `Core/TapsiPriceNormalizer.cs#L27`, `Worker.cs#L381` |
| Per-item response parsing | PASS | `Core/TapsiUpdateResponseParser.cs#L9`, `Worker.cs#L1290` |

## 4) Token Lifecycle

- Refresh endpoint + body fields: `Core/TapsiTokenManager.cs#L99`
- 401 handling and retry-once: `Services/TapsiShopApiClient.cs#L173`
- Token persistence (file store): `Core/FileTapsiTokenStore.cs#L12`

## 5) Reconciliation + Drift Detection

- Reconcile mode: `Program.cs#L771`
- Drift report builder: `Core/TapsiPriceVerificationService.cs#L154`
- Report output: `Core/TapsiReportWriter.cs#L43`

## 6) Webhook Handling Readiness

- Listener + auth header check: `Services/TapsiWebhookListener.cs#L174`
- RequestId dedupe (TTL): `Services/TapsiWebhookListener.cs#L117`
- Response contract `{succeed:true}`: `Services/TapsiWebhookListener.cs#L220`

## 7) Risk List (P0/P1/P2)

P0:
- None identified after the patch set, assuming config is set correctly.

P1:
- No cross-run idempotency or resume; crash mid-run may re-send updates (mitigated by PushOnlyDiffs).  
- Token persistence is a local file (not encrypted); production should move to a secure secrets store.

P2:
- Webhook dedupe is in-memory only; duplicates possible after restart.  
- QA output is CSV only (no sheet/DB sink).

## 8) Minimal Patch Plan (Ordered PRs)

1) **API compliance + token lifecycle**
   - Normalize price/specialprice to Rial multiple-of-10.
   - Implement 401 refresh + retry once.
   - Persist token to file store.

2) **Safety + throughput**
   - QA guard + DryRun mode.
   - Batch sizing + delay between batches.
   - Per-item response parsing and logging.

3) **Operational tooling**
   - Reconcile mode + drift report.
   - Webhook listener + requestId dedupe.
   - Unit + integration tests.
