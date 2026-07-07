using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Crawler.Models.Shops.SnappshopSeller;
using Newtonsoft.Json;
using Serilog;

namespace Crawler.Providers.SnappshopSeller;

/// <summary>
/// HTTP client for Snappshop Seller Panel API
/// Handles authentication, request signing, and API communication
/// </summary>
public class SnappshopSellerApiClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly HttpClientHandler _handler;
    private string? _bearerToken;
    private string? _vendorCode;
    private readonly string _uuid;
    private bool _disposed;

    private const string BaseApiUrl = "https://apix.snappshop.ir";
    private const string SellerOrigin = "https://seller.snappshop.ir";

    public bool IsAuthenticated => !string.IsNullOrEmpty(_bearerToken);
    public string? CurrentVendorCode => _vendorCode;

    public SnappshopSellerApiClient()
    {
        _uuid = Guid.NewGuid().ToString();

        _handler = new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
            UseCookies = true,
            CookieContainer = new CookieContainer()
        };

        _httpClient = new HttpClient(_handler)
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        ConfigureDefaultHeaders();
    }

    private void ConfigureDefaultHeaders()
    {
        _httpClient.DefaultRequestHeaders.Clear();
        _httpClient.DefaultRequestHeaders.Add("Accept", "application/json");
        _httpClient.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9");
        _httpClient.DefaultRequestHeaders.Add("Origin", SellerOrigin);
        _httpClient.DefaultRequestHeaders.Add("Referer", $"{SellerOrigin}/");
        _httpClient.DefaultRequestHeaders.Add("X-Client-Type", "seller");
        _httpClient.DefaultRequestHeaders.Add("uuid", _uuid);
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36");
    }

    /// <summary>
    /// Set authentication token
    /// </summary>
    public void SetAuthToken(string bearerToken)
    {
        _bearerToken = bearerToken;
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
    }

    /// <summary>
    /// Set current vendor code for requests
    /// </summary>
    public void SetVendorCode(string vendorCode)
    {
        _vendorCode = vendorCode;

        if (_httpClient.DefaultRequestHeaders.Contains("SNAPPSHOP-SELLER-CODE"))
            _httpClient.DefaultRequestHeaders.Remove("SNAPPSHOP-SELLER-CODE");

        _httpClient.DefaultRequestHeaders.Add("SNAPPSHOP-SELLER-CODE", vendorCode);
    }

    /// <summary>
    /// Get seller info and vendor list
    /// </summary>
    public async Task<SnappshopApiResponse<SellerInfoData>?> GetSellerInfoAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"{BaseApiUrl}/vendors/v1/seller-info", ct);
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync(ct);
            return JsonConvert.DeserializeObject<SnappshopApiResponse<SellerInfoData>>(content);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to get seller info");
            return null;
        }
    }

    /// <summary>
    /// Get order counters for vendor
    /// </summary>
    public async Task<SnappshopApiResponse<CountersData>?> GetCountersAsync(
        string vendorCode,
        string[] includes,
        CancellationToken ct = default)
    {
        try
        {
            var queryParams = string.Join("&", includes.Select(i => $"with[]={i}"));
            var response = await _httpClient.GetAsync($"{BaseApiUrl}/vendors/v1/{vendorCode}/counters?{queryParams}", ct);
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync(ct);
            return JsonConvert.DeserializeObject<SnappshopApiResponse<CountersData>>(content);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to get counters for vendor {VendorCode}", vendorCode);
            return null;
        }
    }

    /// <summary>
    /// Get inventory products with pagination
    /// </summary>
    public async Task<SnappshopApiResponse<List<InventoryProduct>>?> GetInventoryProductsAsync(
        string vendorCode,
        int page = 1,
        int perPage = 20,
        string? search = null,
        string? categoryId = null,
        bool? active = null,
        bool? inStock = null,
        CancellationToken ct = default)
    {
        try
        {
            var queryParams = new List<string> { $"page={page}", $"per_page={perPage}" };

            if (!string.IsNullOrEmpty(search))
                queryParams.Add($"search={Uri.EscapeDataString(search)}");
            if (!string.IsNullOrEmpty(categoryId))
                queryParams.Add($"category_id={categoryId}");
            if (active.HasValue)
                queryParams.Add($"active={active.Value.ToString().ToLower()}");
            if (inStock.HasValue)
                queryParams.Add($"in_stock={inStock.Value.ToString().ToLower()}");

            var url = $"{BaseApiUrl}/vendors/v1/{vendorCode}/inventory/products?{string.Join("&", queryParams)}";
            var response = await _httpClient.GetAsync(url, ct);
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync(ct);
            return JsonConvert.DeserializeObject<SnappshopApiResponse<List<InventoryProduct>>>(content);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to get inventory products for vendor {VendorCode}, page {Page}", vendorCode, page);
            return null;
        }
    }

    /// <summary>
    /// Get single inventory product details
    /// </summary>
    public async Task<SnappshopApiResponse<InventoryProduct>?> GetInventoryProductAsync(
        string vendorCode,
        string productId,
        CancellationToken ct = default)
    {
        try
        {
            var response = await _httpClient.GetAsync(
                $"{BaseApiUrl}/vendors/v1/{vendorCode}/inventory/products/{productId}", ct);
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync(ct);
            return JsonConvert.DeserializeObject<SnappshopApiResponse<InventoryProduct>>(content);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to get product {ProductId} for vendor {VendorCode}", productId, vendorCode);
            return null;
        }
    }

    /// <summary>
    /// Get orders by delivery type
    /// </summary>
    public async Task<SnappshopApiResponse<List<Order>>?> GetOrdersAsync(
        string vendorCode,
        string deliveryType,
        int page = 1,
        int perPage = 20,
        string? status = null,
        CancellationToken ct = default)
    {
        try
        {
            var queryParams = new List<string> { $"page={page}", $"per_page={perPage}" };
            if (!string.IsNullOrEmpty(status))
                queryParams.Add($"status={status}");

            var url = $"{BaseApiUrl}/vendors/v1/{vendorCode}/orders/{deliveryType}?{string.Join("&", queryParams)}";
            var response = await _httpClient.GetAsync(url, ct);
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync(ct);
            return JsonConvert.DeserializeObject<SnappshopApiResponse<List<Order>>>(content);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to get {DeliveryType} orders for vendor {VendorCode}", deliveryType, vendorCode);
            return null;
        }
    }

    /// <summary>
    /// Get order history with date range
    /// </summary>
    public async Task<SnappshopApiResponse<List<Order>>?> GetOrderHistoryAsync(
        string vendorCode,
        DateTime startDate,
        DateTime endDate,
        int page = 1,
        int perPage = 20,
        CancellationToken ct = default)
    {
        try
        {
            var queryParams = new List<string>
            {
                $"start_date={startDate:yyyy-MM-dd}",
                $"end_date={endDate:yyyy-MM-dd}",
                $"page={page}",
                $"per_page={perPage}"
            };

            var url = $"{BaseApiUrl}/vendors/v1/{vendorCode}/orders/history?{string.Join("&", queryParams)}";
            var response = await _httpClient.GetAsync(url, ct);
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync(ct);
            return JsonConvert.DeserializeObject<SnappshopApiResponse<List<Order>>>(content);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to get order history for vendor {VendorCode}", vendorCode);
            return null;
        }
    }

    /// <summary>
    /// Get return orders
    /// </summary>
    public async Task<SnappshopApiResponse<List<Order>>?> GetReturnOrdersAsync(
        string vendorCode,
        int page = 1,
        int perPage = 20,
        CancellationToken ct = default)
    {
        try
        {
            var queryParams = new List<string> { $"page={page}", $"per_page={perPage}" };
            var url = $"{BaseApiUrl}/vendors/v1/{vendorCode}/orders/return?{string.Join("&", queryParams)}";
            var response = await _httpClient.GetAsync(url, ct);
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync(ct);
            return JsonConvert.DeserializeObject<SnappshopApiResponse<List<Order>>>(content);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to get return orders for vendor {VendorCode}", vendorCode);
            return null;
        }
    }

    /// <summary>
    /// Get shipments
    /// </summary>
    public async Task<SnappshopApiResponse<List<Shipment>>?> GetShipmentsAsync(
        string vendorCode,
        int page = 1,
        int perPage = 20,
        string? status = null,
        CancellationToken ct = default)
    {
        try
        {
            var queryParams = new List<string> { $"page={page}", $"per_page={perPage}" };
            if (!string.IsNullOrEmpty(status))
                queryParams.Add($"status={status}");

            var url = $"{BaseApiUrl}/vendors/v1/{vendorCode}/shipments?{string.Join("&", queryParams)}";
            var response = await _httpClient.GetAsync(url, ct);
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync(ct);
            return JsonConvert.DeserializeObject<SnappshopApiResponse<List<Shipment>>>(content);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to get shipments for vendor {VendorCode}", vendorCode);
            return null;
        }
    }

    /// <summary>
    /// Get sales report
    /// </summary>
    public async Task<SnappshopApiResponse<List<SalesReport>>?> GetSalesReportAsync(
        string vendorCode,
        DateTime startDate,
        DateTime endDate,
        CancellationToken ct = default)
    {
        try
        {
            var queryParams = new List<string>
            {
                $"start_date={startDate:yyyy-MM-dd}",
                $"end_date={endDate:yyyy-MM-dd}"
            };

            var url = $"{BaseApiUrl}/vendors/v1/{vendorCode}/reports/sales?{string.Join("&", queryParams)}";
            var response = await _httpClient.GetAsync(url, ct);
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync(ct);
            return JsonConvert.DeserializeObject<SnappshopApiResponse<List<SalesReport>>>(content);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to get sales report for vendor {VendorCode}", vendorCode);
            return null;
        }
    }

    /// <summary>
    /// Get inventory report/statistics
    /// </summary>
    public async Task<SnappshopApiResponse<InventoryReport>?> GetInventoryReportAsync(
        string vendorCode,
        CancellationToken ct = default)
    {
        try
        {
            var url = $"{BaseApiUrl}/vendors/v1/{vendorCode}/reports/inventory";
            var response = await _httpClient.GetAsync(url, ct);
            response.EnsureSuccessStatusCode();
            var content = await response.Content.ReadAsStringAsync(ct);
            return JsonConvert.DeserializeObject<SnappshopApiResponse<InventoryReport>>(content);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to get inventory report for vendor {VendorCode}", vendorCode);
            return null;
        }
    }

    /// <summary>
    /// Update product price
    /// </summary>
    public async Task<bool> UpdateProductPriceAsync(
        string vendorCode,
        string productId,
        long price,
        CancellationToken ct = default)
    {
        try
        {
            var payload = new { price };
            var content = new StringContent(
                JsonConvert.SerializeObject(payload),
                Encoding.UTF8,
                "application/json");

            var response = await _httpClient.PatchAsync(
                $"{BaseApiUrl}/vendors/v1/{vendorCode}/inventory/products/{productId}/price",
                content, ct);

            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to update price for product {ProductId}", productId);
            return false;
        }
    }

    /// <summary>
    /// Update product stock
    /// </summary>
    public async Task<bool> UpdateProductStockAsync(
        string vendorCode,
        string productId,
        int stock,
        CancellationToken ct = default)
    {
        try
        {
            var payload = new { stock };
            var content = new StringContent(
                JsonConvert.SerializeObject(payload),
                Encoding.UTF8,
                "application/json");

            var response = await _httpClient.PatchAsync(
                $"{BaseApiUrl}/vendors/v1/{vendorCode}/inventory/products/{productId}/stock",
                content, ct);

            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to update stock for product {ProductId}", productId);
            return false;
        }
    }

    /// <summary>
    /// Batch update products
    /// </summary>
    public async Task<bool> BatchUpdateProductsAsync(
        string vendorCode,
        List<(string ProductId, long? Price, int? Stock)> updates,
        CancellationToken ct = default)
    {
        try
        {
            var payload = new
            {
                products = updates.Select(u => new
                {
                    id = u.ProductId,
                    price = u.Price,
                    stock = u.Stock
                }).ToList()
            };

            var content = new StringContent(
                JsonConvert.SerializeObject(payload),
                Encoding.UTF8,
                "application/json");

            var response = await _httpClient.PostAsync(
                $"{BaseApiUrl}/vendors/v1/{vendorCode}/inventory/products/batch-update",
                content, ct);

            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to batch update products for vendor {VendorCode}", vendorCode);
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _httpClient.Dispose();
        _handler.Dispose();
    }
}
