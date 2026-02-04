# TapsiShop API & V-Ware Integration Notes

This document summarizes the TapsiShop vendor APIs and how **Viravin.TapsiShop.Service** is intended to use them, together with the Google Sheet structure used for pricing and item matching.

The content below is based on the available code and the Persian “Tapsi shop webhook” document referenced in the repository.

---

## 1. Webhook test endpoint

- **URL**  
  `POST https://vendorgw.tapsi.shop/Web/Hub/vendors/v1/webhook-test`

- **Headers**
  - `TapsiShop.Hub.Webhook-Authorization: {token}`
    - `{token}` is the vendor access token (see section 4 for current configuration and refresh flow).

- **Payload (conceptual)**  
  The test webhook payload mirrors real order webhooks:
  - `orderDetail`: core order info (id, date, customer, totals).
  - `items[]`: list of order line items.
  - For each item:
    - `hsin` (Tapsi product HSIN)
    - `sku` (vendor SKU / product id)
    - `quantity`
    - `originalPrice`, `finalPrice`
    - `inventoryChangeType` / `inventoryChangeTypeEnum`
  - `inventoryChangeTypeEnum` describes how inventory for the item changed:
    - e.g. **Reserve**, **Release**, **Decrease**, **Increase**.
    - This is used to understand whether stock should be reduced, restored, or otherwise adjusted.

Webhook handling is implemented in `TapsiWebhookListener` (`Services/TapsiWebhookListener.cs`):

- Listens on a configurable HTTP prefix (default `http://+:5090/tapsi/webhook/`).
- Validates `TapsiShop.Hub.Webhook-Authorization` against the configured token.
- Parses `orderDetail` and `items[]`.
- Deduplicates requests via `requestId` with a configurable TTL.
- Responds with `{ "succeed": true }` per Tapsi specification.
- Enable via `TapsiWebhookOptions.Enabled = true` in config.

**DTO models** for the full webhook payload are in `Models/TapsiShop/TapsiWebhookModels.cs`:
- `TapsiWebhookRequest`, `WebhookOrderDetail`, `WebhookOrderItem`
- `InventoryChangeType` enum: `DeductedDueToPurchase = 1`, `AddedDueToCancellation = 2`

---

## 2. Auth / refresh token endpoint

- **URL**  
  `POST https://vendorgw.tapsi.shop/Web/Hub/vendors/v1/refresh-token`

- **Request body fields**
  - `token` (string)  
    Current vendor access token.
  - `name` (string)  
    Logical token name; for this vendor it is `"5"`.
  - `revokeCurrentToken` (bool)  
    Whether the current token should be revoked immediately.
  - `expiredAt` (DateTime)  
    Desired expiration timestamp for the refreshed token.

- **Response body (simplified)**
  - `success` (bool)
  - `data`:
    - `token` (string) – new vendor token.
    - `expireDate` (DateTime) – new token expiry.

### 2.1. How the current service uses /refresh-token

Code reference:  
`Client/Viravin.TapsiShop.Service/Core/TapsiTokenManager.cs`

- Constant endpoint:  
  `private const string RefreshEndpoint = "https://vendorgw.tapsi.shop/Web/Hub/vendors/v1/refresh-token";`
- Request contract:
  - `Token` is taken from the in-memory `_currentToken` or, if null, from configuration (`SettingsViewModel.TapsiShopAuthorization`).
  - `Name` comes from `TapsiPricingOptions.TokenName` (see section 4).
  - `RevokeCurrentToken` is currently sent as `false`.
  - `ExpiredAt` is set to one month from “now”.
- The manager:
  - Caches the current token and expiry.
  - Calls `/refresh-token` when:
    - There is no token, or
    - No expiry is known, or
    - Expiry is within 1 day.
  - Updates `_currentToken` and `_currentExpiry` from the response.
  - Exposes `GetValidTokenAsync()` to callers, and `HandleUnauthorizedAsync()` to force a refresh when a 401 is seen.

### 2.2. Configuration and persistence guidance

- The **initial** Tapsi token is configured in `appsettings.json` under `Settings.TapsiShopAuthorization`.
- In the long run, tokens **must not** be hard-coded:
  - The app should treat `TapsiShopAuthorization` as the *bootstrap* token.
  - The refreshed token from `/refresh-token` should be stored in a secure store or configuration provider (e.g. user secrets, Key Vault, or a local encrypted file) and reused on restart.
  - Direct editing of `appsettings.json` to paste tokens by hand should be avoided in production.

Token persistence is handled by `FileTapsiTokenStore` (`ITapsiTokenStore` implementation). The refreshed token is saved to a local JSON file and reloaded on restart, so the bootstrap token in `appsettings.json` is only used on the very first run.

---

## 3. Products update endpoint

- **URL**  
  `PUT https://vendorgw.tapsi.shop/web/hub/vendors/v1/products`

  > Note: some existing code uses a legacy host (`vendorgw.dartil.com`), but the current Tapsi docs and this document assume the official `vendorgw.tapsi.shop` host.

- **Headers**
  - `accept: text/plain` (or `application/json` depending on API version).
  - `client-name: Swagger on HIT.Hastim.Hub.Endpoints.WebApi` (or similar client identifier).
  - `client-version: 1.0.0.0` (version string).
  - `TapsiShop.Hub.Authorization: {token}` (vendor token from section 4).

- **Request body**

```json
{
  "products": [
    {
      "id": "SKU123",
      "stock": 2,
      "price": 123450,
      "specialprice": 123450,
      "referenceCode": "optional-batch-ref"
    }
  ]
}
```

- `id`  
  - Tapsi product identifier, typically aligned with vendor SKU (see section 6 on sheet mapping).
- `stock`  
  - Integer on-hand quantity.
- `price` / `specialprice`
  - Prices are in **RIAL**, and **must be multiples of 10**.
  - The service is responsible for rounding to valid values.
- `referenceCode`
  - Optional string to tag a particular batch/update run.

- **Response body per product (conceptual)**
  For each product in the request:
  - `id` / `sku`
  - `status` (bool or enum) – success/failure.
  - `messages[]` – error or info messages for this item.
  - `currentOriginalPrice` – Tapsi’s stored original price.
  - `currentFinalPrice` – Tapsi’s stored final/special price.
  - `currentOnHandQuantity` – final on-hand quantity after the update.
  - `referenceCode` – echoed reference code.

**Viravin.TapsiShop.Service** uses this endpoint to:

- Batch products by ~30 rows per call.
- Construct `TapsiProductViewModel` instances (see `Domains.ViewModels.TapsiShop`) with `products[]` containing `{ id, stock, price, specialprice }`.
- Log request/response at information level, including product counts and statuses.

---

## 4. Vendor token configuration for ویراوین (Viravin)

- **Vendor / panel name**: `ویراوین`
- **Tapsi API “name” (token name)**: `"5"`
  - Configured via `TapsiPricingOptions.TokenName`.
- **Current vendor token** (from configuration):

  - Source: `Client/Viravin.TapsiShop.Service/appsettings.json`  
    Section: `Settings.TapsiShopAuthorization`

  - Value currently configured:

    ```text
    GhOfcAlkLePQ4+JiRdx4IiesFHrP9Y1IG3xc6oe86zjcAs5cIaxhIYkLILs3BgYMIxDJ+n+6y/D8G9D99oEEag8LW/GS3xgX1AD4B3nuEFQs4llaUd+Kgi20vDHwraGMB+q+m8pNtNUdP8jY2MILU58thaaGrJQbTbz3KEJnEhRgfgfIUQEiAabEl4wsVlIG3RmxKTD0V9zOdO/TFGZwkTch7r3F0Zx2nPUg+GXAxp8so3lh98VcJMJ0pRq/O1vG8zEpMNZ6kbazN844cfg3dtloBAh72pgGwAaue4snn/2lwsj7CIiZogbE1PJX1WVEu7AO4nvUDv0FDWF4VgPXb2BZJVeDptYITkv/3d3oPSRmkgGrZCfn1zYLUyRqCD8pkIgpnKzDp1OuQ+mMdzE6zocxg+UA6XDTNsMhbi0A9XqUiVFdJyxQqTBG/93HfpNN14VRupVIbDUxpKivaCUmwmmvlt80tpWsBQVpSSq2R5Ss59OBq6MX/awfaoo8ekRqbDVka7CDGiJ5XZEEJc0gVuWNEZbNLPZEgURH16dnkPH0Ha7x8bPAHYNRS86ZDFFD
    ```

### 4.1. How the token should be refreshed

Based on the docs and `TapsiTokenManager`:

- When a call to a Tapsi endpoint returns 401 (unauthorized), or when the token is close to expiry, the app should:
  1. Call `POST /Web/Hub/vendors/v1/refresh-token` with:
     - `token`: the current Tapsi token.
     - `name`: `"5"`.
     - `revokeCurrentToken`: `false` (or `true` if you want to forcefully revoke).
     - `expiredAt`: one month (or other configured period) from now.
  2. Replace the in-memory token with `data.token` from the response.
  3. Track the new `data.expireDate` and avoid refreshing again until close to that time.
  4. Persist the new token to a secure configuration storage so that restarts don’t fall back to an expired token.

No behavior changes are implemented here yet; this section simply documents the intended pattern.

---

## 5. Vendor information endpoint

- **URL**  
  `GET https://vendorgw.tapsi.shop/Web/Hub/vendors/v1/vendor-information`

- **Headers**
  - `TapsiShop.Hub.Authorization: {token}`.

- **Purpose**
  - Fetch metadata about the vendor account (name, id, configuration).
  - Verify that the current token is valid and mapped to the correct vendor (`ویراوین`).

The Tapsi service can use this endpoint as a health check before running large price/stock updates.

---

## 6. Products listing endpoint (crawl Tapsi items)

- **URL**  
  `GET https://vendorgw.tapsi.shop/Web/Hub/vendors/v1/products/{page}/{pageSize}`

- **Headers**
  - `TapsiShop.Hub.Authorization: {token}`.

- **Key response fields per product**
  - `id`
  - `hsin`
  - `sku`
  - `originalPrice`
  - `finalPrice`
  - `minimalPerOrder`
  - `maximalPerOrder`
  - `onHandQuantity`

**Viravin.TapsiShop.Service** uses this pattern already (see `Core/ClearTapsiStock.cs`) to:

- Page over products with `{page}/{pageSize}`.
- For each item, build a `product` payload:
  - `product.id` from `item.Sku`.
  - `product.stock` from a configured stock value.
  - `product.price` and `product.specialprice` derived from `OriginalPrice`/`FinalPrice` or from independent pricing.

For the new flow, this endpoint will be used to:

- Crawl all Tapsi products.
- Join them with Google Sheet rows (Robot – Data Model) via `hsin`, `id`, and `sku`.
- Prepare updates for only those SKUs that appear in both sides and have valid base purchase prices.

---

## 7. Google Sheet: Robot – Data Model (Tapsi-related columns)

The Google Sheet used by V-Ware and the Tapsi service is:

- **Spreadsheet ID**: `1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0`
- **Sheet name**: `Robot - Data Model`
- **Range used by Tapsi service**: `Robot - Data Model!A:X`

Header definitions come from:  
`VWare/Data/Vware-Robot-DataModel.csv`

The relevant columns (0-based index → sheet column) are:

- `15` → `16-Tapsishop Status`  
  - Mapped to `Settings.StatusColumn` in `appsettings.json`.
  - Used by `Worker` to check whether a row is “OK” for processing.

- `16` → `17-Tapsi Shop HSIN (remove)`  
  - Mapped to `Settings.TapsiShopHsinColumn`.
  - Intended to hold the Tapsi HSIN to match against `hsin` from Tapsi product listing.

- `18` → `19-Tapsishop SKU`  
  - Dedicated **Tapsi SKU / id** column.
  - This is the *only* source of truth for Tapsi SKU now.
  - `Settings.TapsiShopSkuColumn` must point here.
  - In all Tapsi payloads, `product.id` is taken from this column.

- `42` → `43-SKU`  
  - Generic/global SKU used across multiple marketplaces.
  - Still useful for other integrations, but **not** used as Tapsi SKU any more.

Other Tapsi-related configuration fields from `Settings`:

- `SnappshopLinkColumn` (12) → `13-Snappshop Link`
- `SnappshopColorColumn` (13) → `14-Color`
- `TapsiShopStock` → constant stock value to write into Tapsi.

### 7.1. How columns should be used by Viravin.TapsiShop.Service

- **Tapsi status (index 15)**
  - Controls whether a row is eligible for update.
  - `Worker.IsStatusOk` interprets this to skip disabled/invalid rows.

- **HSIN / ID / Name (indices 16–18)**
  - Provide keys to match Tapsi products:
    - `hsin` from Tapsi API ↔ column 16.
  - Column 18 (`19-Tapsishop SKU`) is the **primary** key used for Tapsi joins.

- **Tapsi SKU (index 18)**
  - Primary key for joining:
    - Sheet row ↔ V-Ware DB ↔ Tapsi product (`sku` / `id`).
  - In the Tapsi API payloads, `product.id` must be set from this column.

### 7.2. Cost source – DB only, not sheet

- No Google Sheet column is used as “base purchase price” for Tapsi.
- The **true base cost** comes from V-Ware DB via the same logic that calculator and SnappShop services use to compute minimum supplier purchase price.
- `TapsiIndependentPriceOptions.BasePriceColumnIndex` must **not** be used to read any sheet column as cost.

This document now treats the sheet purely as a metadata and mapping source (status, Tapsi SKU, links), not as the source of purchase cost.

---

## 8. Summary of desired independent pricing flow (high level)

At a high level, the intended flow for Tapsi price updates is:

1. Crawl current Tapsi products using `GET /web/hub/vendors/v1/products/{page}/{pageSize}`.
2. Join each Tapsi product with:
   - Google Sheet row (Robot – Data Model) by SKU/HSIN/id.
   - VWareDB / calculator data for suppliers, to determine **MinPurchasePriceRial**.
3. Use the independent pricing formula for each SKU:
   - `Base = MinPurchasePriceRial` (from column 81 or DB).
   - Commission: `1.5%` (`commission = 0.015`).
   - Minimum profit: `5%` (`minProfit = 0.05`).
   - Fixed cost: `1,000,000` RIAL.
   - Formula:

     ```text
     FinalPriceRial = (Base * (1 + minProfit) + fixedCost) / (1 - commission)
     ```

   - Round the result to a multiple of 10 (or 1000/10000) as required by Tapsi API and configuration.
4. Build `products[]` payload with:
   - `id` = Tapsi SKU (from sheet).
   - `stock` = configured or calculated stock.
   - `price` / `specialprice` = rounded final price in RIAL.
5. Send batches via `PUT /web/hub/vendors/v1/products`.
6. Log per-SKU calculations and per-batch results using Serilog.

This flow is fully wired into `Worker.StartAsync` and the auto-update loop in `Program.cs`.

---

## 9. Courier verification endpoints

These endpoints allow the vendor to verify courier identity before handing over packages.
DTO models are in `Models/TapsiShop/TapsiCourierModels.cs`.

### 9.1. Get courier info

- **URL**: `GET /Web/Hub/vendors/v1/courier/{pickupCode}`
- **Headers**: `TapsiShop.Hub.Authorization: {token}`
- **Response**: `CourierInfoResponse` with courier name, phone, national code, and shipment details.

### 9.2. Review courier (approve/reject)

- **URL**: `POST /Web/Hub/vendors/v1/review-courier`
- **Headers**: `TapsiShop.Hub.Authorization: {token}`
- **Request body**: `CourierReviewRequest`
  - `pickupCode` (string)
  - `isAcceptableCourier` (bool)
  - `includeShippingBundleProductDetails` (bool)
- **Response**: Same `CourierInfoResponse` with shipment product details if requested.

> **Status**: Not yet implemented in the service. DTOs are ready for integration.

---

## 10. Product cloning endpoint (wants-sell-too)

Used by **TapsiShop.ItemCreator** to clone catalog products into the vendor's store.

- **URL**: `POST https://vendorgw.tapsi.shop/Web/Catalog/vendors/wants-sell-too`
- **Headers**:
  - `authorization: Bearer {JWT}`
  - `client-name: vendor.dartil.com`
  - `client-version: 0.1.0`
- **Request body**:

```json
{
  "items": [
    {
      "sourceSimpleProductId": "1422897593126854656",
      "originalPrice": 300000000,
      "finalPrice": 300000000,
      "onHandQty": 1,
      "preparationTimeOnHourlyBasis": 59,
      "newMultiplicationEffectiveAttributesValues": {},
      "clientProductId": ""
    }
  ]
}
```

- **Response**:

```json
{
  "data": {
    "failedToCloneProductsIdList": [],
    "successfullyCloneProductsIdList": ["1468634112291631104"],
    "exceptionsMessages": ""
  },
  "success": true,
  "messages": []
}
```

Note: This endpoint uses standard `Bearer` JWT auth (from the Seller Panel login flow), **not** the `TapsiShop.Hub.Authorization` header used by the Hub API.

---

## 11. Vendor information endpoint

- **URL**: `GET /Web/Hub/vendors/v1/vendor-information`
- **Headers**: `TapsiShop.Hub.Authorization: {token}`
- **Response**: `VendorInfoResponse` with vendor id, name, store name, active status.
- **Purpose**: Health check / token validation before bulk operations.

> **Status**: DTO ready in `Models/TapsiShop/TapsiCourierModels.cs`. Not yet called by any service method.
