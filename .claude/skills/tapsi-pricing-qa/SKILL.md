---
name: tapsi-pricing-qa
description: Trace and validate the full TapsiShop pricing chain from supplier cost through the net-of-fees solver, category profiles, API updates, and webhook inventory changes. Use when auditing TapsiShop prices, debugging the pricing engine, verifying margin constraints, investigating ItemCreator markup, or diagnosing token/API failures.
allowed-tools:
  - Read
  - Grep
  - Glob
  - Bash(dotnet:*)
  - WebSearch
---

# TapsiShop Pricing QA — Supplier Cost -> Pricing Engine -> API Update -> Verification

## Purpose

End-to-end quality control of the VWare TapsiShop pricing pipeline. Traces a product's price from the raw supplier cost (VWare DB or Google Sheet) through the net-of-fees algebraic solver, validates category-specific commission/margin constraints, and confirms the correct price reaches the TapsiShop API. Also covers the ItemCreator markup pipeline for product cloning.

## When to Use

- Auditing why a specific product has a certain price on TapsiShop
- Verifying that minimum/maximum profit margins are being respected
- Debugging the `TapsiPricingEngine` net-of-fees formula
- Investigating why a SKU was skipped (negative profit, margin violation)
- Validating category profile resolution (commission, infra fee, target margin)
- Checking token refresh lifecycle and API retry behavior
- Diagnosing ItemCreator markup pricing for cloned products
- Reviewing price discrepancies between computed and live TapsiShop prices
- Investigating webhook inventory change notifications

---

## The Pricing Chain (6 Stages)

```
Stage 1: SOURCE            Stage 2: RESOLVE           Stage 3: CALCULATE
Google Sheet / VWare DB -> Category Profile       ->  Net-of-fees solver
(supplier cost in Rial)    (commission, infra,        P = (C*(1+M) + F) / (1-R)
                            margin targets)            Round down, fallback up
                                                            |
Stage 6: VERIFY       <-  Stage 5: API UPDATE    <-  Stage 4: QA GUARD
Reconcile computed vs      TapsiShopApiClient          TapsiApiGuard blocks
live TapsiShop prices      PUT /web/hub/vendors/       writes in QA mode
                           v1/products
```

---

## Stage 1: Supplier Cost Sourcing

### What to check
The Worker reads supplier costs from the Google Robot Sheet or VWare DB. Costs are in mixed units (Toman/Rial) depending on the source.

### Key files
- `Client/Viravin.TapsiShop.Service/Worker.cs` -- main orchestrator, reads sheet rows
- `Client/Viravin.TapsiShop.Service/Options/SupplierPriceColumnsOptions.cs` -- column indices for supplier price sourcing
- `Client/Viravin.TapsiShop.Service/Options/TapsiPricingOptions.cs` -- `SupplierPriceMultiplier` (default 10, converts Toman -> Rial)

### Unit conversion
```
SupplierPriceRial = SupplierPriceToman * SupplierPriceMultiplier
```
Default `SupplierPriceMultiplier = 10` (1 Toman = 10 Rial).

### Validation checklist
- [ ] Supplier price column index matches the actual sheet layout
- [ ] Price value is numeric and positive (not empty, zero, or #N/A)
- [ ] Status column is "ok" (case-insensitive)
- [ ] Unit conversion is correct (Toman -> Rial via `SupplierPriceMultiplier`)
- [ ] Decimal parsing handles Persian decimal separators (`٫` -> `.`)
- [ ] `RequireSupplierPriceFromDb` flag behavior (when true, DB price overrides sheet)

---

## Stage 2: Category Profile Resolution

### What to check
Each product is mapped to a `CategoryPricingProfile` that determines commission rate, infrastructure fee, and margin targets.

### Key files
- `Client/Viravin.TapsiShop.Service/Core/CategoryProfileResolver.cs` -- maps category key to profile
- `Client/Viravin.TapsiShop.Service/Options/TapsiCategoryPricingOptions.cs` -- profile definitions + default
- `Client/Viravin.TapsiShop.Service/ServiceRegistration.cs` -- `ConfigureCategoryPricingServices()` loads category mappings

### Resolution logic
```
1. Read product's category key from sheet/catalog
2. Look up CategoryProfiles list for matching CategoryKey (case-insensitive, trimmed)
3. If found -> use that profile
4. If not found -> use DefaultProfile
```

### Default Profile
```
CategoryKey:           "default"
CommissionRate:        3.0%
InfrastructureFeeRate: 0.3%
TargetMarginPercent:   15%
MinMarginPercent:      10%
MaxMarginPercent:      20%
ExtraBufferPercent:    0%
```

### CategoryPricingProfile fields
| Field | Type | Description |
|-------|------|-------------|
| `CategoryKey` | string | Unique key for matching (from appsettings or sheet) |
| `CategoryName` | string | Human-readable category name |
| `CommissionRate` | decimal | TapsiShop marketplace commission (%) |
| `InfrastructureFeeRate` | decimal | TapsiShop infrastructure fee (%) |
| `TargetMarginPercent` | decimal | Desired profit margin above supplier cost (%) |
| `MinMarginPercent` | decimal | Minimum acceptable profit margin (%) -- SKU rejected if below |
| `MaxMarginPercent` | decimal | Maximum expected margin (%) -- logged as warning if exceeded |
| `ExtraBufferPercent` | decimal | Additional safety buffer (%) |

### Validation checklist
- [ ] Product category key maps to the correct profile
- [ ] Commission rate matches the TapsiShop marketplace agreement
- [ ] Infrastructure fee matches TapsiShop's published rates
- [ ] If no profile matches, default profile is used (not null/crash)
- [ ] Category key comparison is case-insensitive
- [ ] `TapsiCategoryMappings` section in appsettings maps raw keys to profile keys

---

## Stage 3: Net-of-Fees Price Calculation

### What to check
The `TapsiPricingEngine` computes the customer-facing price using the algebraic net-of-fees solver.

### Key files
- `Client/Viravin.TapsiShop.Service/Core/TapsiPricingEngine.cs` -- the solver (L30-157)
- `Client/Viravin.TapsiShop.Service/Core/Models/TapsiPricingInput.cs` -- input DTO
- `Client/Viravin.TapsiShop.Service/Core/Models/TapsiPricingResult.cs` -- output DTO
- `Client/Viravin.TapsiShop.Service/Options/TapsiPricingOptions.cs` -- global pricing config

### The Formula

```
Variables:
  C = Supplier cost (Rial)
  M = TargetMarginPercent / 100          (from category profile)
  F = FixedCostRial                      (from TapsiPricingOptions, default 100,000)
  R = (CommissionRate + InfrastructureFeeRate) / 100  (from category profile)

Raw price:
  P_raw = (C * (1 + M) + F) / (1 - R)

Rounding strategy:
  1. P_down = Floor(P_raw / Step) * Step       (RoundingStepRial, default 10,000)
  2. Compute achieved margin with P_down
  3. If achieved margin < TargetMarginPercent:
     P_up = Ceiling(P_raw / Step) * Step
     Use P_up if it meets target
  4. Final checks on selected price
```

### Margin verification after rounding
```
FeeAmount           = P * R
NetPayment          = P * (1 - R) - F
NetProfit           = NetPayment - C
AchievedProfitPct   = (NetProfit / C) * 100
```

### Rejection rules
| Condition | Action |
|-----------|--------|
| `Enabled = false` | Skip, return null |
| `SupplierPriceRial <= 0` | Skip, return null |
| `R >= 1` | Error, return null (invalid fee config) |
| `NetProfit < 0` | Warning, return null |
| `AchievedProfitPct < MinMarginPercent` | Warning, return null |
| `AchievedProfitPct > MaxMarginPercent` | Warning only (no rejection) |

### Worked Example (Default Profile)

```
C = 5,000,000 Rial (supplier cost)
M = 15 / 100 = 0.15 (target margin)
F = 100,000 Rial (fixed cost)
R = (3.0 + 0.3) / 100 = 0.033 (total fee rate)

P_raw = (5,000,000 * 1.15 + 100,000) / (1 - 0.033)
      = (5,750,000 + 100,000) / 0.967
      = 5,850,000 / 0.967
      = 6,049,638.06

Step  = 10,000
P_down = Floor(6,049,638.06 / 10,000) * 10,000 = 6,040,000

Check P_down:
  FeeAmount  = 6,040,000 * 0.033 = 199,320
  NetPayment = 6,040,000 * 0.967 - 100,000 = 5,740,680
  NetProfit  = 5,740,680 - 5,000,000 = 740,680
  AchievedPct = (740,680 / 5,000,000) * 100 = 14.81%

14.81% < 15% (target), so try P_up:
  P_up = Ceiling(6,049,638.06 / 10,000) * 10,000 = 6,050,000

Check P_up:
  FeeAmount  = 6,050,000 * 0.033 = 199,650
  NetPayment = 6,050,000 * 0.967 - 100,000 = 5,750,350
  NetProfit  = 5,750,350 - 5,000,000 = 750,350
  AchievedPct = (750,350 / 5,000,000) * 100 = 15.01%

15.01% >= 15% -> Use P_up = 6,050,000 Rial
Result: FinalPriceRial = SpecialPriceRial = 6,050,000
```

### Validation checklist
- [ ] Correct category profile is applied (check `input.CategoryProfile`)
- [ ] Commission rate + infra fee rate match the profile
- [ ] TargetMarginPercent matches the profile
- [ ] FixedCostRial comes from `TapsiPricingOptions.FixedCostRial` (default 100,000)
- [ ] RoundingStepRial comes from `TapsiPricingOptions.RoundingStepRial` (default 10,000)
- [ ] Rounding uses `Math.Floor` (round-down-first strategy)
- [ ] Fallback to round-up only when round-down doesn't meet target margin
- [ ] `FinalPriceRial == SpecialPriceRial` (required by business rule)
- [ ] SKU correctly rejected when `NetProfit < 0`
- [ ] SKU correctly rejected when `AchievedProfitPct < MinMarginPercent`

---

## Stage 4: QA Guard & Run Modes

### What to check
The `TapsiApiGuard` prevents live API calls in QA mode. The Worker acquires a file-based run lock to prevent concurrent instances.

### Key files
- `Client/Viravin.TapsiShop.Service/Core/TapsiApiGuard.cs` -- static guard with Live/QA/Verify modes
- `Client/Viravin.TapsiShop.Service/Core/Locking/FileRunLock.cs` -- prevents concurrent runs
- `Client/Viravin.TapsiShop.Service/Options/RunLockOptions.cs` -- lock file path and enabled flag

### Run modes

| Mode | API Calls | QA Export | Description |
|------|-----------|-----------|-------------|
| `Live` | Allowed | No | Production price updates |
| `QA` | Blocked (throws) | Yes | Dry-run, writes to Google Sheets |
| `Verify` | Read-only | No | Compares computed vs live prices |

### Guard behavior
```csharp
// In TapsiShopApiClient.UpdateProductsAsync:
TapsiApiGuard.ValidateApiCall("TapsiShopApiClient.UpdateProductsAsync");
// Throws InvalidOperationException if mode != Live
```

### Validation checklist
- [ ] `TapsiApiGuard.CurrentMode` matches the CLI flag (`--tapsi-auto-update` = Live, `--mode=tapsishopqa` = QA)
- [ ] `DryRun = true` in `TapsiApiOptions` forces QA mode even if Live was requested
- [ ] Run lock prevents concurrent Worker instances
- [ ] QA sink writes expected rows to Google Sheets when in QA mode

---

## Stage 5: API Update & Retry Logic

### What to check
The `TapsiShopApiClient` pushes computed prices to the TapsiShop vendor API with retry/backoff.

### Key files
- `Client/Viravin.TapsiShop.Service/Services/TapsiShopApiClient.cs` -- HTTP client with retry (L173-216)
- `Client/Viravin.TapsiShop.Service/Core/TapsiTokenManager.cs` -- token lifecycle (L57-74)
- `Client/Viravin.TapsiShop.Service/Options/TapsiApiOptions.cs` -- retry configuration

### API endpoints
| Method | Endpoint | Purpose |
|--------|----------|---------|
| `GET` | `/Web/Hub/vendors/v1/products/{page}/{pageSize}` | Read product catalog |
| `PUT` | `/web/hub/vendors/v1/products` | Update product price/stock |
| `POST` | `/Web/Hub/vendors/v1/refresh-token` | Refresh vendor token |

### Authentication
```
Header: TapsiShop.Hub.Authorization: {vendor-token}
```
Token managed by `TapsiTokenManager`:
- Thread-safe via `SemaphoreSlim`
- Persisted to file via `FileTapsiTokenStore`
- Auto-refreshes when token expires within 1 day
- On 401, marks token expired and retries

### Retry configuration (TapsiApiOptions)
| Setting | Default | Description |
|---------|---------|-------------|
| `MaxRetries` | 3 | Maximum retry attempts |
| `RetryBaseDelayMs` | 1,000 | Base delay for exponential backoff |
| `RetryMaxDelayMs` | 10,000 | Maximum delay cap |
| `RetryJitterMs` | 250 | Random jitter added to delay |
| `BatchSize` | 30 | Products per API batch |
| `PushOnlyDiffs` | true | Skip products where price hasn't changed |
| `DiffToleranceRial` | 0 | Tolerance for price diff comparison |

### Retry logic
```
delay = min(RetryMaxDelayMs, RetryBaseDelayMs * 2^attempt + random(0, RetryJitterMs))
```

Transient status codes (retried):
- 408 Request Timeout
- 429 Too Many Requests
- 500 Internal Server Error
- 502 Bad Gateway
- 503 Service Unavailable
- 504 Gateway Timeout

### Validation checklist
- [ ] Token is valid (not expired, not null)
- [ ] `TapsiShop.Hub.Authorization` header is set on every request
- [ ] 401 triggers token refresh and retry (once)
- [ ] Transient errors are retried up to `MaxRetries` times
- [ ] `PushOnlyDiffs` prevents unnecessary API calls
- [ ] Batch size is respected
- [ ] Token is persisted to file for restart resilience

---

## Stage 6: Price Verification & Reconciliation

### What to check
After updating prices, the service can reconcile computed prices against live TapsiShop prices.

### Key files
- `Client/Viravin.TapsiShop.Service/Services/TapsiPriceVerificationService.cs` -- compares computed vs live
- `Client/Viravin.TapsiShop.Service/Options/TapsiApiOptions.cs` -- `ReconcileTopDiffs`, `ReportDirectory`, `ReportPrefix`

### Reconciliation flow
```
1. Compute prices for all products using the pricing engine
2. Fetch current live prices from TapsiShop API (GET products)
3. Compare computed vs live for each SKU
4. Generate diff report (top N discrepancies by magnitude)
5. Save report to ReportDirectory
```

### Validation checklist
- [ ] Live prices are fetched successfully (API returns data)
- [ ] Diff report is generated and saved
- [ ] Top diffs are correctly ranked by magnitude
- [ ] Report captures both price and stock discrepancies
- [ ] `DiffToleranceRial` is applied (minor differences below tolerance are ignored)

---

## ItemCreator Markup Pricing

### What to check
`TapsiShop.ItemCreator` uses a simple percentage markup for cloning products.

### Key files
- `Client/TapsiShop.ItemCreator/Services/TapsiItemCreatorService.cs` -- markup calculation (L57-60)
- `Client/TapsiShop.ItemCreator/Models/TapsiShopOptions.cs` -- `MarkupPercent` (default 30%)

### The Formula
```
MarkupMultiplier    = 1 + (MarkupPercent / 100)         (e.g., 1.3 for 30%)
PriceWithMarkup     = BaseFinalPriceToman * MarkupMultiplier
PriceRialRaw        = PriceWithMarkup * 10               (Toman -> Rial)
PriceRial           = Floor(PriceRialRaw / 10) * 10      (round down to nearest 10 Rial)
```

### Worked Example
```
BaseFinalPriceToman = 500,000 Toman
MarkupPercent       = 30
MarkupMultiplier    = 1.3

PriceWithMarkup     = 500,000 * 1.3 = 650,000 Toman
PriceRialRaw        = 650,000 * 10 = 6,500,000 Rial
PriceRial           = Floor(6,500,000 / 10) * 10 = 6,500,000 Rial

Both OriginalPrice and FinalPrice are set to PriceRial.
```

### Deduplication
- Created product IDs are tracked in a JSON file (`ICreatedItemsStore`)
- Products already tracked are skipped
- Products that fail with "already exists" from API are added to tracking store

### Authentication (Seller Panel)
Unlike the Service which uses Hub tokens, ItemCreator uses:
- Header: `authorization: Bearer {JWT}`
- Login flow: Cookie-based session via Python helper scripts
- JWT obtained from Seller Panel OAuth flow at `ids.tapsi.shop`

### Validation checklist
- [ ] `MarkupPercent` is loaded from `TapsiShop:MarkupPercent` in appsettings
- [ ] Markup multiplier is correct (1 + MarkupPercent/100)
- [ ] Toman-to-Rial conversion uses `* 10`
- [ ] Rounding is `Floor` to nearest 10 Rial
- [ ] `OriginalPrice == FinalPrice` (both set to same value)
- [ ] Deduplication prevents re-creating already-existing products
- [ ] Fixed price override (`--fixed-price`) bypasses markup when set

---

## Token Management Deep Dive

### Key files
- `Client/Viravin.TapsiShop.Service/Core/TapsiTokenManager.cs` -- full lifecycle (L16-238)
- `Client/Viravin.TapsiShop.Service/Core/FileTapsiTokenStore.cs` -- file persistence
- `Client/Viravin.TapsiShop.Service/Options/TapsiTokenStoreOptions.cs` -- file path config

### Lifecycle
```
1. On startup: try load token from FileTapsiTokenStore
   - If found: use stored token + expiry
   - If not: use fallback from Settings.TapsiShopAuthorization
2. Before each API call: check NeedsRefresh()
   - Token is null/empty -> refresh
   - No expiry set -> refresh
   - Expiry within 1 day of now -> refresh
3. Refresh flow:
   - POST /Web/Hub/vendors/v1/refresh-token
   - Body: { token, name, revokeCurrentToken: false, expiredAt: now+1month }
   - Response: { success, data: { token, expireDate } }
4. On 401 from API call:
   - Mark expiry = MinValue (forces refresh)
   - Retry request with new token (once)
```

### Thread safety
- `SemaphoreSlim(1, 1)` ensures only one refresh at a time
- Double-check pattern inside lock (re-check `NeedsRefresh()` after acquiring)

### Validation checklist
- [ ] Token store file exists and is readable
- [ ] Token is refreshed before expiry (1-day buffer)
- [ ] 401 triggers refresh (not infinite loop -- single retry)
- [ ] Fallback to settings token on refresh failure
- [ ] Missing `ExpireDate` in response uses 1-hour conservative fallback
- [ ] Token is persisted after successful refresh

---

## Webhook Inventory Changes

### Key files
- `Client/Viravin.TapsiShop.Service/Services/TapsiWebhookListener.cs` -- HTTP listener (L13-271)
- `Client/Viravin.TapsiShop.Service/Models/TapsiShop/TapsiWebhookModels.cs` -- payload DTOs
- `Client/Viravin.TapsiShop.Service/Options/TapsiWebhookOptions.cs` -- listener config

### Webhook flow
```
1. TapsiShop sends POST to configured ListenPrefix
2. Validate TapsiShop.Hub.Webhook-Authorization header
3. Parse JSON payload -> TapsiWebhookPayload
4. For each item: deduplicate by RequestId (ConcurrentDictionary + TTL)
5. Log processed items
6. Return HTTP 200 with {"succeed": true}
```

### Inventory change types
| Type | Value | Meaning |
|------|-------|---------|
| `DeductedDueToPurchase` | 1 | Stock reduced by customer order |
| `AddedDueToCancellation` | 2 | Stock restored by order cancellation |

### Validation checklist
- [ ] `TapsiWebhook:Enabled` is true
- [ ] `TapsiWebhook:ListenPrefix` is configured (e.g., `http://+:8080/tapsi-webhook/`)
- [ ] Authorization token matches between TapsiShop config and webhook header
- [ ] Duplicate RequestIds are properly detected and skipped
- [ ] TTL cleanup runs periodically (every 5 minutes)
- [ ] Body size limit (`MaxBodyBytes`) prevents oversized payloads

---

## Quick Diagnostic

When a user reports a TapsiShop pricing issue, follow this flow:

### Step 1: Identify the product
Check the Google Robot Sheet for the product row. Find the HSIN (TapsiShop product ID) and SKU.

### Step 2: Check supplier cost
```
1. Read the supplier price from the sheet (column per SupplierPriceColumnsOptions)
2. Verify unit: Toman or Rial? Apply SupplierPriceMultiplier
3. Confirm the price is current (not stale)
```

### Step 3: Verify category profile
```
1. Read the product's category key from the sheet
2. Check TapsiCategoryMappings in appsettings.json
3. Verify the mapped profile's commission/infra/margin values
```

### Step 4: Reproduce the formula
```
C = SupplierPriceRial
M = profile.TargetMarginPercent / 100
F = TapsiPricingOptions.FixedCostRial
R = (profile.CommissionRate + profile.InfrastructureFeeRate) / 100

P_raw = (C * (1 + M) + F) / (1 - R)
P_down = Floor(P_raw / Step) * Step

Check margin with P_down, fallback to P_up if needed.
```

### Step 5: Compare with live price
```
1. Run: dotnet run --project Client/Viravin.TapsiShop.Service -- --reconcile
2. Or fetch directly: GET /Web/Hub/vendors/v1/products/{page}/{pageSize}
3. Compare computed price vs live price
```

### Step 6: Check logs
```
Search Serilog logs for:
- "Tapsi pricing audit: SKU={Sku}" -- full audit trail per SKU
- "Tapsi price calc: achieved profit below MinMarginPercent" -- rejected SKUs
- "Tapsi price calc: computed net profit negative" -- cost too high
- "TapsiApiGuard: BLOCKED" -- QA mode prevented update
```

---

## Common Pitfalls

### Pitfall 1: Rial/Toman confusion
**Symptom:** Price is 10x too high or 10x too low.
**Cause:** Supplier price stored in Toman but used as Rial (or vice versa).
**Diagnosis:** Check `TapsiPricingOptions.SupplierPriceMultiplier` (default 10). Verify `SupplierPriceRial = SupplierPriceToman * 10`.
**Resolution:** Ensure consistent unit handling. The pricing engine works exclusively in Rial.

### Pitfall 2: Category profile not matching
**Symptom:** Commission rate doesn't match expected TapsiShop category.
**Cause:** `TapsiCategoryMappings` key doesn't match the product's category key.
**Diagnosis:** Log the `input.CategoryKey` and check `CategoryProfileResolver.Resolve()` output.
**Resolution:** Add or fix the mapping in `TapsiCategoryMappings` section of appsettings.json.

### Pitfall 3: Token refresh loop
**Symptom:** Repeated 401 errors, token keeps refreshing.
**Cause:** Stale initial token in settings, and refresh endpoint returns another soon-to-expire token.
**Diagnosis:** Check logs for "Tapsi token refresh HTTP response" and inspect the returned `expireDate`.
**Resolution:** Manually set a fresh token in `Settings:TapsiShopAuthorization` or token store file.

### Pitfall 4: QA mode blocking live updates
**Symptom:** Prices are computed but never pushed to TapsiShop.
**Cause:** `TapsiApiOptions.DryRun = true` or `--mode=tapsishopqa` forces QA mode.
**Diagnosis:** Check logs for "TapsiApiGuard: BLOCKED" or "Mode set to QA".
**Resolution:** Set `DryRun = false` in appsettings and use `--tapsi-auto-update` flag.

### Pitfall 5: ItemCreator markup incorrect
**Symptom:** Cloned products have wrong price (not 30% markup).
**Cause:** `TapsiShop:MarkupPercent` not set or overridden.
**Diagnosis:** Check `appsettings.json` for `TapsiShop:MarkupPercent`. Default is 30.
**Resolution:** Set the correct value in appsettings.json `TapsiShop` section.

### Pitfall 6: Run lock prevents execution
**Symptom:** Worker immediately exits with "Failed to acquire run lock".
**Cause:** Previous run crashed without releasing the lock file.
**Diagnosis:** Check lock file path from `RunLock:FilePath` in appsettings. Check if another instance is genuinely running.
**Resolution:** Delete the stale lock file manually.

### Pitfall 7: Original price vs special price mismatch
**Symptom:** TapsiShop shows discount badge unexpectedly.
**Cause:** `FinalPriceRial != SpecialPriceRial` in the API payload.
**Diagnosis:** In `TapsiPricingEngine`, both are set to `selectedP`. Check downstream code.
**Resolution:** Verify `TapsiPricingOptions.OriginalPriceExtraPercent` behavior -- it adds an uplift to `OriginalPrice` for display purposes.

---

## Automated Checks

### Run the service in QA mode (dry-run)
```bash
dotnet run --project Client/Viravin.TapsiShop.Service -- --mode=tapsishopqa
```

### Run the reconciliation report
```bash
dotnet run --project Client/Viravin.TapsiShop.Service -- --reconcile
```

### Check for TapsiApiGuard usage
```bash
grep -rn "TapsiApiGuard" Client/Viravin.TapsiShop.Service/
# Should find ValidateApiCall in TapsiShopApiClient.UpdateProductsAsync
```

### Verify category mappings are loaded
```bash
grep -rn "TapsiCategoryMappings" Client/Viravin.TapsiShop.Service/
# Should find ServiceRegistration.ConfigureCategoryPricingServices
```

### Check token store persistence
```bash
grep -rn "FileTapsiTokenStore" Client/Viravin.TapsiShop.Service/
# Should find ServiceRegistration.AddTapsiTokenManagement
```

### Check ItemCreator markup usage
```bash
grep -rn "_markupMultiplier" Client/TapsiShop.ItemCreator/
# Should find TapsiItemCreatorService constructor and CreateAsync
```

---

## Configuration Reference

### TapsiPricingOptions (appsettings `TapsiPricing` section)
| Setting | Default | Description |
|---------|---------|-------------|
| `Enabled` | true | Enable/disable pricing engine |
| `ProfitPercent` | 20 | Legacy profit target (%) |
| `CommissionPercent` | 1.5 | Legacy commission (%) |
| `MinProfitPercent` | 5 | Legacy minimum profit (%) |
| `FixedCostRial` | 100,000 | Fixed overhead added to cost (Rial) |
| `RoundingStepRial` | 10,000 | Rounding step for final price (Rial) |
| `TokenName` | "VWare" | Name for token refresh requests |
| `RequireSupplierPriceFromDb` | false | If true, DB price overrides sheet |
| `SupplierPriceMultiplier` | 10 | Toman-to-Rial multiplier |
| `OriginalPriceExtraPercent` | 4 | Uplift for non-discounted display price |
| `ResetAllStockBeforeUpdate` | true | Reset stock before each update cycle |
| `UseNetOfFeesFormula` | false | Toggle for new vs legacy formula |

### TapsiApiOptions (appsettings `TapsiApi` section)
| Setting | Default | Description |
|---------|---------|-------------|
| `Enabled` | true | Enable API calls |
| `DryRun` | false | Force QA mode |
| `BatchSize` | 30 | Products per API batch |
| `MaxRetries` | 3 | Retry attempts for transient errors |
| `RetryBaseDelayMs` | 1,000 | Base exponential backoff delay |
| `RetryMaxDelayMs` | 10,000 | Maximum backoff delay |
| `RetryJitterMs` | 250 | Random jitter on delays |
| `PushOnlyDiffs` | true | Skip unchanged prices |
| `DiffToleranceRial` | 0 | Tolerance for diff comparison |
| `ReportEnabled` | true | Generate update reports |
| `ReportDirectory` | Cache\Reports | Report output directory |
| `ReconcileTopDiffs` | 25 | Top N diffs in reconciliation report |

### TapsiWebhookOptions (appsettings `TapsiWebhook` section)
| Setting | Description |
|---------|-------------|
| `Enabled` | Enable/disable webhook listener |
| `ListenPrefix` | HTTP listener prefix (e.g., `http://+:8080/tapsi-webhook/`) |
| `AuthorizationToken` | Expected webhook auth token |
| `RequestIdTtlMinutes` | TTL for dedup tracking (minutes) |
| `MaxBodyBytes` | Maximum webhook payload size |

### ItemCreator TapsiShopOptions (appsettings `TapsiShop` section)
| Setting | Default | Description |
|---------|---------|-------------|
| `BaseUrl` | `https://vendorgw.tapsi.shop` | API gateway base URL |
| `ClientName` | `vendor.dartil.com` | Client identifier header |
| `ClientVersion` | `0.1.142` | Client version header |
| `MarkupPercent` | 30 | Markup percentage on base price |
| `SearchPageSize` | 54 | Products per search page |
| `MaxSearchPages` | 20 | Maximum search pages to fetch |
| `StorePageSize` | 20 | Products per store page |
| `MaxStorePages` | 50 | Maximum store pages to fetch |

---

## Common QC Scenarios

### Scenario A: Price Too High
```
Diagnosis path:
1. Check Stage 2 -> Is the correct category profile used?
2. Check Stage 3 -> Is FixedCostRial correct?
3. Verify commission + infra fee rates match TapsiShop's actual rates
4. Check RoundingStepRial -> larger step rounds up more aggressively
Resolution: Verify category profile, check for stale commission rates
```

### Scenario B: Price Too Low (Margin Below Minimum)
```
Diagnosis path:
1. Check Stage 3 -> Is AchievedProfitPct < MinMarginPercent?
2. If SKU was NOT rejected -> MinMarginPercent may be too low
3. If SKU WAS rejected -> supplier cost is too high for this category
Resolution: Renegotiate supplier cost or adjust MinMarginPercent
```

### Scenario C: Price Not Updated (Stale)
```
Diagnosis path:
1. Check Stage 4 -> Is DryRun = true? Is QA mode active?
2. Check Stage 5 -> Did the API call succeed? Check for 401/retry
3. Check PushOnlyDiffs -> was the price identical to live (within tolerance)?
4. Check run lock -> was the Worker blocked by a stale lock?
Resolution: Check TapsiApiGuard mode, verify token, delete stale lock
```

### Scenario D: ItemCreator Wrong Markup
```
Diagnosis path:
1. Check MarkupPercent in appsettings.json TapsiShop section
2. Verify _markupMultiplier computed correctly (1 + percent/100)
3. Check if --fixed-price was used (overrides markup)
4. Verify base price source (public link vs search URL)
Resolution: Set correct MarkupPercent, check source price
```

### Scenario E: Webhook Not Processing
```
Diagnosis path:
1. Check TapsiWebhook:Enabled is true
2. Check ListenPrefix is accessible from TapsiShop servers
3. Check AuthorizationToken matches TapsiShop's webhook config
4. Check logs for "missing authorization header" or "token mismatch"
Resolution: Fix network/firewall, align auth tokens
```

---

## ServiceRegistration Composition

The DI registration uses composable extension methods. Understanding the composition is critical for QA:

```csharp
// Full pipeline (auto-update mode):
services.AddVWareDatabase(configuration);         // DB context
services.AddCoreTapsiOptions(context);             // 8 IOptions<T> bindings
services.AddTapsiTokenManagement();                // Token store + manager
services.AddTapsiPricingPipeline(context);         // Engine + catalog + pricing
services.AddTapsiWorkerPipeline(configuration);    // Worker + verification + lock

// QA mode omits Worker pipeline, adds QA sink differently
// Sync mode adds TapsiProductsSyncService instead of Worker
```

### Key files
- `Client/Viravin.TapsiShop.Service/ServiceRegistration.cs` -- all DI composition (L24-155)
- `Client/Viravin.TapsiShop.Service/Program.cs` -- run mode routing

---

## Key Files Reference

| File | Path | Role | Key Lines |
|------|------|------|-----------|
| TapsiPricingEngine.cs | `Client/Viravin.TapsiShop.Service/Core/TapsiPricingEngine.cs` | Net-of-fees solver | L56-157 (formula), L161-179 (rounding) |
| CategoryProfileResolver.cs | `Client/Viravin.TapsiShop.Service/Core/CategoryProfileResolver.cs` | Category-to-profile mapping | L17-31 |
| TapsiTokenManager.cs | `Client/Viravin.TapsiShop.Service/Core/TapsiTokenManager.cs` | Token lifecycle (refresh, persist) | L57-74 (GetValidToken), L99-204 (refresh) |
| TapsiApiGuard.cs | `Client/Viravin.TapsiShop.Service/Core/TapsiApiGuard.cs` | QA mode safety guard | L47-56 (ValidateApiCall) |
| TapsiShopApiClient.cs | `Client/Viravin.TapsiShop.Service/Services/TapsiShopApiClient.cs` | HTTP client + retry | L173-216 (SendWithRetry), L239-249 (headers) |
| TapsiWebhookListener.cs | `Client/Viravin.TapsiShop.Service/Services/TapsiWebhookListener.cs` | Webhook HTTP listener | L81-163 (HandleRequest), L166-188 (auth) |
| Worker.cs | `Client/Viravin.TapsiShop.Service/Worker.cs` | Main price/stock orchestrator | L159-199 (StartAsync entry) |
| ServiceRegistration.cs | `Client/Viravin.TapsiShop.Service/ServiceRegistration.cs` | Shared DI composition | L31-51 (DB), L58-71 (options), L90-106 (pipeline) |
| Program.cs | `Client/Viravin.TapsiShop.Service/Program.cs` | Run mode routing | Multiple entry points |
| TapsiPricingInput.cs | `Client/Viravin.TapsiShop.Service/Core/Models/TapsiPricingInput.cs` | Pricing engine input DTO | L8-25 |
| TapsiPricingResult.cs | `Client/Viravin.TapsiShop.Service/Core/Models/TapsiPricingResult.cs` | Pricing engine output DTO | L7-16 |
| TapsiPricingOptions.cs | `Client/Viravin.TapsiShop.Service/Options/TapsiPricingOptions.cs` | Global pricing config | L3-41 |
| TapsiCategoryPricingOptions.cs | `Client/Viravin.TapsiShop.Service/Options/TapsiCategoryPricingOptions.cs` | Category profiles + default | L5-32 |
| TapsiApiOptions.cs | `Client/Viravin.TapsiShop.Service/Options/TapsiApiOptions.cs` | API retry/batch config | L3-33 |
| TapsiWebhookOptions.cs | `Client/Viravin.TapsiShop.Service/Options/TapsiWebhookOptions.cs` | Webhook listener config | - |
| TapsiWebhookModels.cs | `Client/Viravin.TapsiShop.Service/Models/TapsiShop/TapsiWebhookModels.cs` | Webhook payload DTOs | - |
| TapsiCourierModels.cs | `Client/Viravin.TapsiShop.Service/Models/TapsiShop/TapsiCourierModels.cs` | Courier verification DTOs | - |
| FileTapsiTokenStore.cs | `Client/Viravin.TapsiShop.Service/Core/FileTapsiTokenStore.cs` | Token file persistence | - |
| FileRunLock.cs | `Client/Viravin.TapsiShop.Service/Core/Locking/FileRunLock.cs` | Concurrency lock | - |
| TapsiItemCreatorService.cs | `Client/TapsiShop.ItemCreator/Services/TapsiItemCreatorService.cs` | Markup pricing + dedup | L57-60 (markup), L192 (RoundDownTo10) |
| TapsiShopOptions.cs (IC) | `Client/TapsiShop.ItemCreator/Models/TapsiShopOptions.cs` | ItemCreator config | L58-59 (MarkupPercent) |
| ARCHITECTURE.md | `Client/Viravin.TapsiShop.Service/Docs/ARCHITECTURE.md` | System architecture reference | - |
| TapsiShop-API-Notes.md | `Client/Viravin.TapsiShop.Service/Docs/TapsiShop-API-Notes.md` | API endpoint reference | - |
