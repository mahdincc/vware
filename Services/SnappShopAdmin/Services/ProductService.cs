using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using GiliX.Common;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SnappShopAdmin.Base;
using SnappShopAdmin.Enums;
using SnappShopAdmin.Models;
using SnappShopAdmin.Options;

namespace SnappShopAdmin.Services
{
    public class ProductService : SnappShopServiceBase
    {
        public ProductService() { }
        public ProductService(IOptions<SnappShopOptions> options) : base(options) { }
        public ProductService(SnappShopOptions options) : base(options) { }

        // ------------------------- LIST -------------------------
        public async Task<Result<ProductListModel>> ProductListAsync(
            string token, string shopCode, int page, bool? activeStatus = null, string? categoryId = null)
        {
            var result = new FluentResults.Result<ProductListModel>();
            var vendorId = GetVendorId(shopCode);

            string category = string.IsNullOrWhiteSpace(categoryId) ? "" : $"category_id={categoryId}&";
            string active = activeStatus == null ? "" : $"active={(activeStatus == true ? "true" : "false")}&";

            string apiUrl = BuildUrl($"vendors/v1/{vendorId}/inventory/products?{category}{active}page={page}");
            using var client = new HttpClient();

            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, apiUrl);
                request.Headers.Add("Authorization", "Bearer " + token);
                AddSellerHeaders(request, vendorId);

                var response = await client.SendAsync(request);
                var responseBody = await response.Content.ReadAsStringAsync();

                if (response.StatusCode == System.Net.HttpStatusCode.OK)
                {
                    var data = JsonConvert.DeserializeObject<ProductListModel>(responseBody);
                    result.WithValue(data!);
                    result.WithSuccess("Done!");
                }
                else
                {
                    HandleError(response.StatusCode, responseBody, result);
                }
            }
            catch (Exception ex)
            {
                var msg = $"ProductListAsync page={page}: {ex.Message}";
                Serilog.Log.Error(msg);
                result.WithError(msg);
            }

            return result.ConvertToDtxResult();
        }

        // ------------------------- INFO -------------------------
        public async Task<Result<ProductInfoModel_Root>> ProductInfoAsync(string token, string shopCode, string id)
        {
            var result = new FluentResults.Result<ProductInfoModel_Root>();
            var vendorId = GetVendorId(shopCode);
            string apiUrl = BuildUrl($"vendors/v1/{vendorId}/inventory/products/{id}");
            using var client = new HttpClient();

            try
            {
                var request = new HttpRequestMessage(HttpMethod.Get, apiUrl);
                request.Headers.Add("Authorization", "Bearer " + token);
                AddSellerHeaders(request, vendorId);

                var response = await client.SendAsync(request);
                var responseBody = await response.Content.ReadAsStringAsync();

                if (response.StatusCode == System.Net.HttpStatusCode.OK)
                {
                    try
                    {
                        var data = JsonConvert.DeserializeObject<ProductInfoModel_Root>(responseBody);
                        result.WithValue(data!);
                        result.WithSuccess("Done!");
                    }
                    catch (JsonException ex)
                    {
                        var msg = $"ProductInfoAsync id={id}: {ex.Message}";
                        Console.WriteLine($"[SnappShopAdmin] ProductInfoAsync deserialization error for id={id}: {ex.Message}");
                        Serilog.Log.Error(ex, msg);
                        result.WithError(msg);
                    }
                }
                else
                {
                    HandleError(response.StatusCode, responseBody, result);
                }
            }
            catch (Exception ex)
            {
                var msg = $"ProductInfoAsync id={id}: {ex.Message}";
                Serilog.Log.Error(msg);
                result.WithError(msg);
            }

            return result.ConvertToDtxResult();
        }

        // ------------------------- STATUS -------------------------
        public async Task<Result<bool>> ProductChangeStatusAsync(
            string token, Status status, string shopCode, string productId)
        {
            var result = new FluentResults.Result<bool>();
            var vendorId = GetVendorId(shopCode);
            string apiUrl = BuildUrl($"vendors/v1/{vendorId}/inventory/products/{productId}/status");
            using var client = new HttpClient();

            try
            {
                var model = new ProductChangeStatusModel { Status = status.ToString().ToLower() };
                string json = JsonConvert.SerializeObject(model);

                var request = new HttpRequestMessage(HttpMethod.Put, apiUrl);
                request.Headers.Add("Authorization", "Bearer " + token);
                AddSellerHeaders(request, vendorId);
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await client.SendAsync(request);
                var responseBody = await response.Content.ReadAsStringAsync();

                if (response.StatusCode == System.Net.HttpStatusCode.OK)
                {
                    var ok = JsonConvert.DeserializeObject<ApiSuccessResponse<object>>(responseBody);
                    result.WithValue(ok!.Status);
                    result.WithSuccess("Done!");
                }
                else
                {
                    HandleError(response.StatusCode, responseBody, result);
                }
            }
            catch (Exception ex)
            {
                var msg = $"ProductChangeStatusAsync id={productId}: {ex.Message}";
                Serilog.Log.Error(msg);
                result.WithError(msg);
            }

            return result.ConvertToDtxResult();
        }

        // ------------------------- INSERT (IDEMPOTENT) -------------------------
        public async Task<Result<ProductResponseModel>> ProductInsertAsync(
            string token, string shopCode, Product product)
        {
            var result = new FluentResults.Result<ProductResponseModel>();
            var vendorId = GetVendorId(shopCode);
            var sku = product?.Sku?.Trim();

            Console.WriteLine($"[TRACE] ProductInsertAsync -> sku='{sku}' vendor='{vendorId}'");

            // Enforce warranty_id (server requires it)
            if (string.IsNullOrWhiteSpace(product?.WarrantyId))
            {
                var msg = "warranty_id is required (Product.WarrantyId)";
                Console.WriteLine("[TRACE] " + msg);
                result.WithError(msg);
                return result.ConvertToDtxResult();
            }

            // Idempotent guard by SKU
            if (!string.IsNullOrWhiteSpace(sku))
            {
                Console.WriteLine($"[TRACE] Exists check start for sku='{sku}'");
                var exists = await ExistsBySkuAsync(token, shopCode, sku);
                if (exists)
                {
                    var msg = $"[SKIP] Already exists in vendor '{vendorId}' (sku={sku}).";
                    Console.WriteLine(msg);
                    Serilog.Log.Information(msg);
                    result.WithSuccess(msg);
                    return result.ConvertToDtxResult();
                }
                Console.WriteLine($"[TRACE] ExistsBySkuAsync NOT FOUND for sku='{sku}', creating new.");
            }

            // Build EXACT payload (NO guarantee_ids)
            var payload = new
            {
                product_id = product!.ProductId,
                sku = product.Sku,
                price = product.Price,
                stock = product.Stock,
                capacity = product.Capacity,
                lead_time = product.LeadTime,
                packaging_length = product.PackagingLength,
                packaging_width = product.PackagingWidth,
                packaging_height = product.PackagingHeight,
                packaging_weight = product.PackagingWeight,
                has_express_delivery = product.HasExpressDelivery,
                warranty_id = product.WarrantyId,                    // <- REQUIRED
                variations = (product.Variations == null || product.Variations.Count == 0)
                    ? null
                    : product.Variations.Select(v => new
                    {
                        attribute_id = v.AttributeId,
                        attribute_value = v.AttributeValue
                    }).ToList()
            };

            string apiUrl = BuildUrl($"vendors/v1/{vendorId}/inventory/products");
            using var client = new HttpClient();

            try
            {
                string json = JsonConvert.SerializeObject(payload);
                var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                request.Headers.Add("Authorization", "Bearer " + token);
                AddSellerHeaders(request, vendorId);
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await client.SendAsync(request);
                var body = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    Console.WriteLine($"[SnappShop] ERROR {(int)response.StatusCode}: {body}");
                    Serilog.Log.Error($"{GetThis()} INSERT: {body}");
                }

                if (response.StatusCode == System.Net.HttpStatusCode.OK ||
                    response.StatusCode == System.Net.HttpStatusCode.Created)
                {
                    var data = JsonConvert.DeserializeObject<ApiSuccessResponse<ProductResponseModel>>(body);
                    result.WithValue(data!.Data!);
                    result.WithSuccess("Created");

                    var createdId = TryExtractIdFromData(data!.Data!) ?? TryExtractIdFromRaw(body) ?? "-";
                    Console.WriteLine($"[TRACE] Product created -> id={createdId}");
                }
                else
                {
                    HandleError(response.StatusCode, body, result);
                }
            }
            catch (Exception ex)
            {
                var msg = $"ProductInsertAsync error: {ex.Message}";
                Serilog.Log.Error(ex, msg);
                result.WithError(msg);
            }

            return result.ConvertToDtxResult();
        }

        // ------------------------- UPDATE -------------------------
        public async Task<Result<bool>> ProductUpdateAsync(
            string token, string shopCode, string productId, ProductUpdateModel product)
        {
            var result = new FluentResults.Result<bool>();
            var vendorId = GetVendorId(shopCode);
            string apiUrl = BuildUrl($"vendors/v1/{vendorId}/inventory/products/{productId}");
            using var client = new HttpClient();

            try
            {
                string json = JsonConvert.SerializeObject(product);
                var request = new HttpRequestMessage(HttpMethod.Put, apiUrl);
                request.Headers.Add("Authorization", "Bearer " + token);
                AddSellerHeaders(request, vendorId);
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await client.SendAsync(request);
                var body = await response.Content.ReadAsStringAsync();

                if (response.StatusCode == System.Net.HttpStatusCode.OK)
                {
                    var ok = JsonConvert.DeserializeObject<ApiSuccessResponse<object>>(body);
                    result.WithValue(ok!.Status);
                    result.WithSuccess("Done!");
                }
                else
                {
                    HandleError(response.StatusCode, body, result);
                }
            }
            catch (Exception ex)
            {
                var msg = $"ProductUpdateAsync id={productId}: {ex.Message}";
                Serilog.Log.Error(msg);
                result.WithError(msg);
            }

            return result.ConvertToDtxResult();
        }

        // ------------------------- EXISTS (by SKU) -------------------------
        public async Task<bool> ExistsBySkuAsync(
            string token,
            string shopCode,
            string sku,
            bool? activeStatus = null,
            string? categoryId = null,
            int maxPages = 100,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(sku))
                return false;

            var vendorId = GetVendorId(shopCode);
            var page = 1;
            using var client = new HttpClient();

            while (page <= maxPages)
            {
                ct.ThrowIfCancellationRequested();
                var apiUrl = BuildUrl($"vendors/v1/{vendorId}/inventory/products?page={page}");
                try
                {
                    var request = new HttpRequestMessage(HttpMethod.Get, apiUrl);
                    request.Headers.Add("Authorization", "Bearer " + token);
                    AddSellerHeaders(request, vendorId);

                    using var response = await client.SendAsync(request, ct);
                    var body = await response.Content.ReadAsStringAsync(ct);

                    if (response.StatusCode != System.Net.HttpStatusCode.OK)
                    {
                        Console.WriteLine($"[TRACE] ExistsBySkuAsync HTTP {(int)response.StatusCode} -> treat as NOT FOUND");
                        return false;
                    }

                    var root = JObject.Parse(body);
                    var data = root["data"] as JArray;
                    if (data == null || data.Count == 0)
                    {
                        Console.WriteLine($"[TRACE] ExistsBySkuAsync NOT FOUND sku='{sku}' (empty data)");
                        return false;
                    }

                    foreach (var item in data)
                    {
                        var pSku = item?["sku"]?.ToString();
                        if (!string.IsNullOrEmpty(pSku) &&
                            string.Equals(pSku, sku, StringComparison.OrdinalIgnoreCase))
                        {
                            Console.WriteLine($"[TRACE] ExistsBySkuAsync FOUND sku='{sku}' page={page}");
                            return true;
                        }
                    }

                    var next = root["meta"]?["pagination"]?["links"]?["next"]?.ToString();
                    if (string.IsNullOrWhiteSpace(next))
                    {
                        Console.WriteLine($"[TRACE] ExistsBySkuAsync NOT FOUND sku='{sku}' (no more pages)");
                        return false;
                    }

                    page++;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[TRACE] ExistsBySkuAsync ERROR -> {ex.Message}");
                    Serilog.Log.Error(ex, "ExistsBySkuAsync");
                    return false;
                }
            }

            return false;
        }

        // ------------------------- HELPERS -------------------------
        private void AddSellerHeaders(HttpRequestMessage req, string vendorId)
        {
            req.Headers.Add("x-client-type", "seller");
            var ua = GetUserAgent();
            req.Headers.Add("User-Agent", ua);
            req.Headers.Add("referer", "https://seller.snappshop.ir/");
            req.Headers.Add("origin", "https://seller.snappshop.ir");
            req.Headers.Add("x-origin", "https://seller.snappshop.ir");
            req.Headers.Add("priority", "u=1, i");
            req.Headers.Add("snappshop-seller-code", vendorId);
        }

        private static void HandleError<T>(System.Net.HttpStatusCode code, string body, FluentResults.Result<T> result)
        {
            try
            {
                var err = JsonConvert.DeserializeObject<ApiErrorResponse>(body);
                var messages = err!.Errors.SelectMany(e => e.ErrorMessages).ToList();
                messages.Insert(0, err.Message);
                foreach (var m in messages)
                    result.WithError(m);
            }
            catch
            {
                result.WithError($"{(int)code} {code}: {body}");
            }
        }

        // Try to print some ID regardless of model field names
        private static string? TryExtractIdFromData(ProductResponseModel data)
        {
            try
            {
                var t = data.GetType();
                var prop =
                    t.GetProperty("ProductId") ??
                    t.GetProperty("Id") ??
                    t.GetProperty("InventoryProductId") ??
                    t.GetProperty("product_id") ??
                    t.GetProperty("id");
                if (prop != null)
                {
                    var val = prop.GetValue(data);
                    return val?.ToString();
                }
            }
            catch { /* ignore */ }
            return null;
        }

        private static string? TryExtractIdFromRaw(string body)
        {
            try
            {
                var j = JObject.Parse(body);
                var d = j["data"];
                if (d == null) return null;

                var keys = new[] { "product_id", "ProductId", "id", "Id", "inventory_product_id", "InventoryProductId" };
                foreach (var k in keys)
                {
                    var v = d[k]?.ToString();
                    if (!string.IsNullOrWhiteSpace(v))
                        return v;
                }
            }
            catch { /* ignore */ }
            return null;
        }
    }
}
