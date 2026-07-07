using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Models.Shops.TapsiShopSeller;
using Newtonsoft.Json;
using Serilog;

namespace Crawler.Providers.TapsiShopSeller;

/// <summary>
/// HTTP API client for TapsiShop Seller Panel
/// Base URLs:
/// - Frontend: https://vendor.tapsi.shop
/// - API Gateway: https://vendorgw.tapsi.shop
/// </summary>
public class TapsiShopSellerApiClient : IDisposable
{
    private readonly HttpClient _httpClient;
    private string? _authToken;
    private string? _csrfToken;
    private string? _vendorId;
    private readonly CookieContainer _cookieContainer;

    private const string FrontendBaseUrl = "https://vendor.tapsi.shop";
    private const string ApiGatewayBaseUrl = "https://vendorgw.tapsi.shop";

    public TapsiShopSellerApiClient()
    {
        _cookieContainer = new CookieContainer();
        var handler = new HttpClientHandler
        {
            CookieContainer = _cookieContainer,
            UseCookies = true,
            AllowAutoRedirect = true
        };

        _httpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        SetDefaultHeaders();
    }

    private void SetDefaultHeaders()
    {
        _httpClient.DefaultRequestHeaders.Clear();
        _httpClient.DefaultRequestHeaders.Add("User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36");
        _httpClient.DefaultRequestHeaders.Add("Accept", "application/json, text/plain, */*");
        _httpClient.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9,fa;q=0.8");
        _httpClient.DefaultRequestHeaders.Add("client-name", "vendor.dartil.com");
        _httpClient.DefaultRequestHeaders.Add("client-version", "0.1.0");
        _httpClient.DefaultRequestHeaders.Add("Origin", FrontendBaseUrl);
        _httpClient.DefaultRequestHeaders.Add("Referer", $"{FrontendBaseUrl}/");
    }

    #region Authentication

    /// <summary>
    /// Set authentication token directly
    /// </summary>
    public void SetAuthToken(string token, string? vendorId = null)
    {
        _authToken = token;
        _vendorId = vendorId;

        if (_httpClient.DefaultRequestHeaders.Contains("Authorization"))
            _httpClient.DefaultRequestHeaders.Remove("Authorization");

        _httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {token}");
    }

    /// <summary>
    /// Login with username and password
    /// </summary>
    public async Task<TapsiShopLoginResponse?> LoginAsync(string username, string password, CancellationToken ct = default)
    {
        var request = new TapsiShopLoginRequest
        {
            Username = username,
            Password = password
        };

        var json = JsonConvert.SerializeObject(request);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await _httpClient.PostAsync($"{FrontendBaseUrl}/api/auth/login", content, ct);

        if (!response.IsSuccessStatusCode)
        {
            Log.Warning("TapsiShop login failed with status: {Status}", response.StatusCode);
            return null;
        }

        var responseContent = await response.Content.ReadAsStringAsync(ct);
        var loginResponse = JsonConvert.DeserializeObject<TapsiShopLoginResponse>(responseContent);

        // Extract auth token from cookies
        var cookies = _cookieContainer.GetCookies(new Uri(FrontendBaseUrl));
        var authCookie = cookies["auth-token"];
        if (authCookie != null)
        {
            _authToken = authCookie.Value;
            SetAuthToken(_authToken);
        }

        return loginResponse;
    }

    /// <summary>
    /// Get CSRF token for protected operations
    /// </summary>
    public async Task<string?> GetCsrfTokenAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"{FrontendBaseUrl}/api/auth/v1/csrf", ct);
            if (!response.IsSuccessStatusCode) return null;

            var content = await response.Content.ReadAsStringAsync(ct);
            var csrfResponse = JsonConvert.DeserializeObject<TapsiShopCsrfResponse>(content);
            _csrfToken = csrfResponse?.CsrfToken;
            return _csrfToken;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to get CSRF token");
            return null;
        }
    }

    /// <summary>
    /// Get current session info
    /// </summary>
    public async Task<TapsiShopSessionInfo?> GetSessionAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await _httpClient.GetAsync($"{FrontendBaseUrl}/api/auth/v1/session", ct);
            if (!response.IsSuccessStatusCode) return null;

            var content = await response.Content.ReadAsStringAsync(ct);
            return JsonConvert.DeserializeObject<TapsiShopSessionInfo>(content);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to get session info");
            return null;
        }
    }

    #endregion

    #region Products

    /// <summary>
    /// Get vendor's product list with pagination
    /// </summary>
    public async Task<TapsiShopApiResponse<TapsiShopPaginatedData<TapsiShopProduct>>?> GetProductsAsync(
        TapsiShopProductListRequest request,
        CancellationToken ct = default)
    {
        var json = JsonConvert.SerializeObject(request);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await _httpClient.PostAsync(
            $"{ApiGatewayBaseUrl}/Web/Catalog/vendors/MyProductsList",
            content,
            ct);

        if (!response.IsSuccessStatusCode)
        {
            Log.Warning("GetProducts failed with status: {Status}", response.StatusCode);
            return null;
        }

        var responseContent = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<TapsiShopPaginatedData<TapsiShopProduct>>>(responseContent);
    }

    /// <summary>
    /// Get all products (handles pagination automatically)
    /// </summary>
    public async Task<List<TapsiShopProduct>> GetAllProductsAsync(
        int pageSize = 100,
        string? searchQuery = null,
        CancellationToken ct = default)
    {
        var allProducts = new List<TapsiShopProduct>();
        int page = 1;
        int totalPages = 1;

        do
        {
            var request = new TapsiShopProductListRequest
            {
                PageNumber = page,
                PageSize = pageSize,
                SearchQuery = searchQuery ?? string.Empty
            };

            var response = await GetProductsAsync(request, ct);
            if (response?.Success == true && response.Data?.Items != null)
            {
                allProducts.AddRange(response.Data.Items);
                totalPages = response.Data.TotalPages;
                page++;

                Log.Debug("Fetched page {Page}/{Total}, products: {Count}",
                    page - 1, totalPages, response.Data.Items.Count);
            }
            else
            {
                break;
            }

            // Rate limiting
            await Task.Delay(200, ct);

        } while (page <= totalPages);

        return allProducts;
    }

    /// <summary>
    /// Bulk update product stock
    /// </summary>
    public async Task<TapsiShopApiResponse<object>?> BulkUpdateStockAsync(
        List<TapsiShopStockUpdateItem> items,
        CancellationToken ct = default)
    {
        var request = new TapsiShopBulkStockUpdateRequest { Items = items };
        var json = JsonConvert.SerializeObject(request);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await _httpClient.PostAsync(
            $"{ApiGatewayBaseUrl}/Web/Catalog/vendors/bulk-update/changing-stock",
            content,
            ct);

        var responseContent = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<object>>(responseContent);
    }

    /// <summary>
    /// Get product siblings/variants
    /// </summary>
    public async Task<TapsiShopApiResponse<List<TapsiShopProductSibling>>?> GetProductSiblingsAsync(
        string productId,
        CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync(
            $"{ApiGatewayBaseUrl}/Web/Catalog/simple-products/{productId}/siblings-details",
            ct);

        if (!response.IsSuccessStatusCode) return null;

        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<List<TapsiShopProductSibling>>>(content);
    }

    /// <summary>
    /// Search catalog for products to add (siblings/variants details)
    /// GET /Web/Catalog/simple-products/{productId}/siblings-details
    /// </summary>
    public async Task<TapsiShopApiResponse<List<TapsiShopCatalogSearchResult>>?> SearchCatalogProductAsync(
        string productId,
        CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync(
            $"{ApiGatewayBaseUrl}/Web/Catalog/simple-products/{productId}/siblings-details",
            ct);

        if (!response.IsSuccessStatusCode)
        {
            Log.Warning("SearchCatalogProduct failed with status: {Status}", response.StatusCode);
            return null;
        }

        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<List<TapsiShopCatalogSearchResult>>>(content);
    }

    /// <summary>
    /// Add existing catalog products to vendor's inventory ("I want to sell this too")
    /// POST /Web/Catalog/vendors/wants-sell-too
    /// </summary>
    public async Task<TapsiShopApiResponse<TapsiShopWantsSellTooResponse>?> AddProductToInventoryAsync(
        TapsiShopWantsSellTooRequest request,
        CancellationToken ct = default)
    {
        var json = JsonConvert.SerializeObject(request);
        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await _httpClient.PostAsync(
            $"{ApiGatewayBaseUrl}/Web/Catalog/vendors/wants-sell-too",
            httpContent,
            ct);

        if (!response.IsSuccessStatusCode)
        {
            Log.Warning("AddProductToInventory failed with status: {Status}", response.StatusCode);
            var errorContent = await response.Content.ReadAsStringAsync(ct);
            Log.Debug("Error response: {Content}", errorContent);
            return null;
        }

        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<TapsiShopWantsSellTooResponse>>(content);
    }

    /// <summary>
    /// Add a single product to vendor's inventory
    /// </summary>
    public async Task<TapsiShopApiResponse<TapsiShopWantsSellTooResponse>?> AddSingleProductAsync(
        string sourceProductId,
        long originalPrice,
        long finalPrice,
        int quantity,
        int preparationTimeHours = 59,
        CancellationToken ct = default)
    {
        var request = new TapsiShopWantsSellTooRequest
        {
            Items = new List<TapsiShopWantsSellTooItem>
            {
                new TapsiShopWantsSellTooItem
                {
                    SourceSimpleProductId = sourceProductId,
                    OriginalPrice = originalPrice,
                    FinalPrice = finalPrice,
                    OnHandQty = quantity,
                    PreparationTimeOnHourlyBasis = preparationTimeHours
                }
            }
        };

        return await AddProductToInventoryAsync(request, ct);
    }

    /// <summary>
    /// Bulk update products (price, inventory, SKU)
    /// PUT /Web/Catalog/vendors/bulk-update
    /// </summary>
    public async Task<TapsiShopApiResponse<TapsiShopBulkUpdateResponse>?> BulkUpdateProductsAsync(
        TapsiShopBulkUpdateRequest request,
        CancellationToken ct = default)
    {
        var json = JsonConvert.SerializeObject(request);
        var httpContent = new StringContent(json, Encoding.UTF8, "application/json");

        var httpRequest = new HttpRequestMessage(HttpMethod.Put, $"{ApiGatewayBaseUrl}/Web/Catalog/vendors/bulk-update")
        {
            Content = httpContent
        };

        var response = await _httpClient.SendAsync(httpRequest, ct);

        if (!response.IsSuccessStatusCode)
        {
            Log.Warning("BulkUpdateProducts failed with status: {Status}", response.StatusCode);
            return null;
        }

        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<TapsiShopBulkUpdateResponse>>(content);
    }

    /// <summary>
    /// Update a single product's price and inventory
    /// </summary>
    public async Task<TapsiShopApiResponse<TapsiShopBulkUpdateResponse>?> UpdateProductPriceInventoryAsync(
        string productId,
        long? originalPrice = null,
        long? finalPrice = null,
        int? inventory = null,
        string? sku = null,
        CancellationToken ct = default)
    {
        var item = new TapsiShopBulkUpdateItem
        {
            Id = productId,
            Sku = sku ?? productId
        };

        if (originalPrice.HasValue)
        {
            item.OriginalPrice = originalPrice.Value.ToString();
            item.ChangedOriginalPrice = true;
        }

        if (finalPrice.HasValue)
        {
            item.FinalPrice = finalPrice.Value.ToString();
            item.ChangedFinalPrice = true;
        }

        if (inventory.HasValue)
        {
            item.Inventory = inventory.Value.ToString();
            item.ChangedInventory = true;
        }

        if (!string.IsNullOrEmpty(sku))
        {
            item.ChangedSku = true;
        }

        var request = new TapsiShopBulkUpdateRequest
        {
            ProductsInventoryPrice = new List<TapsiShopBulkUpdateItem> { item }
        };

        return await BulkUpdateProductsAsync(request, ct);
    }

    #endregion

    #region Categories & Brands

    /// <summary>
    /// Get root categories
    /// </summary>
    public async Task<TapsiShopApiResponse<List<TapsiShopCategory>>?> GetRootCategoriesAsync(CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync(
            $"{ApiGatewayBaseUrl}/Web/Catalog/vendors/root-categories",
            ct);

        if (!response.IsSuccessStatusCode) return null;

        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<List<TapsiShopCategory>>>(content);
    }

    /// <summary>
    /// Get simple root categories (as items wrapper)
    /// </summary>
    public async Task<TapsiShopApiResponse<TapsiShopItemsWrapper<TapsiShopSimpleCategory>>?> GetSimpleCategoriesAsync(CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync(
            $"{ApiGatewayBaseUrl}/Web/Catalog/vendors/root-categories",
            ct);

        if (!response.IsSuccessStatusCode) return null;

        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<TapsiShopItemsWrapper<TapsiShopSimpleCategory>>>(content);
    }

    /// <summary>
    /// Get product brands
    /// </summary>
    public async Task<TapsiShopApiResponse<TapsiShopPaginatedData<TapsiShopBrand>>?> GetBrandsAsync(
        int page = 1,
        int pageSize = 100,
        CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync(
            $"{ApiGatewayBaseUrl}/Web/Catalog/vendors/products/brands?PageNumber={page}&PageSize={pageSize}",
            ct);

        if (!response.IsSuccessStatusCode) return null;

        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<TapsiShopPaginatedData<TapsiShopBrand>>>(content);
    }

    /// <summary>
    /// Get simple brands list (as items wrapper)
    /// </summary>
    public async Task<TapsiShopApiResponse<TapsiShopItemsWrapper<TapsiShopSimpleBrand>>?> GetSimpleBrandsAsync(CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync(
            $"{ApiGatewayBaseUrl}/Web/Catalog/vendors/products/brands",
            ct);

        if (!response.IsSuccessStatusCode) return null;

        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<TapsiShopItemsWrapper<TapsiShopSimpleBrand>>>(content);
    }

    #endregion

    #region Orders

    /// <summary>
    /// Get daily pickup orders
    /// </summary>
    public async Task<TapsiShopApiResponse<TapsiShopDailyPickup>?> GetDailyPickupOrdersAsync(
        DateTimeOffset? date = null,
        CancellationToken ct = default)
    {
        var dateStr = (date ?? DateTimeOffset.UtcNow).ToString("yyyy-MM-dd");
        var response = await _httpClient.GetAsync(
            $"{FrontendBaseUrl}/orders/dailyPickup?date={dateStr}",
            ct);

        if (!response.IsSuccessStatusCode) return null;

        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<TapsiShopDailyPickup>>(content);
    }

    #endregion

    #region Tokens

    /// <summary>
    /// Get all API tokens
    /// </summary>
    public async Task<TapsiShopApiResponse<TapsiShopPaginatedData<TapsiShopApiToken>>?> GetApiTokensAsync(
        int page = 1,
        int pageSize = 100,
        CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync(
            $"{ApiGatewayBaseUrl}/Web/Hub/tokens/v1/get-all?PageNumber={page}&PageSize={pageSize}",
            ct);

        if (!response.IsSuccessStatusCode) return null;

        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<TapsiShopPaginatedData<TapsiShopApiToken>>>(content);
    }

    /// <summary>
    /// Create a new API token
    /// </summary>
    public async Task<TapsiShopApiResponse<TapsiShopApiToken>?> CreateApiTokenAsync(
        TapsiShopCreateTokenRequest request,
        CancellationToken ct = default)
    {
        var json = JsonConvert.SerializeObject(request);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await _httpClient.PostAsync(
            $"{ApiGatewayBaseUrl}/Web/Hub/tokens/v1/create",
            content,
            ct);

        if (!response.IsSuccessStatusCode) return null;

        var responseContent = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<TapsiShopApiToken>>(responseContent);
    }

    /// <summary>
    /// Revoke an API token
    /// </summary>
    public async Task<bool> RevokeApiTokenAsync(string tokenId, CancellationToken ct = default)
    {
        var response = await _httpClient.DeleteAsync(
            $"{ApiGatewayBaseUrl}/Web/Hub/tokens/v1/{tokenId}",
            ct);

        return response.IsSuccessStatusCode;
    }

    #endregion

    #region Sales & Reports

    /// <summary>
    /// Get sales chart data
    /// </summary>
    public async Task<TapsiShopApiResponse<TapsiShopSalesChart>?> GetSalesChartAsync(
        int dateRange = 6,
        CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync(
            $"{ApiGatewayBaseUrl}/Web/sale/Dashboard/Vendor/sales-chart?DateRange={dateRange}",
            ct);

        if (!response.IsSuccessStatusCode) return null;

        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<TapsiShopSalesChart>>(content);
    }

    #endregion

    #region User & Vendor Info

    /// <summary>
    /// Get user extra data
    /// </summary>
    public async Task<TapsiShopApiResponse<TapsiShopUserExtraData>?> GetUserExtraDataAsync(CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync(
            $"{ApiGatewayBaseUrl}/Web/IDR/user/extra-data",
            ct);

        if (!response.IsSuccessStatusCode) return null;

        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<TapsiShopUserExtraData>>(content);
    }

    /// <summary>
    /// Get vendor holiday dates
    /// </summary>
    public async Task<TapsiShopApiResponse<List<TapsiShopHolidayDate>>?> GetHolidayDatesAsync(CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync(
            $"{ApiGatewayBaseUrl}/Web/IDR/vendors/getHolidayDate",
            ct);

        if (!response.IsSuccessStatusCode) return null;

        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<List<TapsiShopHolidayDate>>>(content);
    }

    #endregion

    #region MQTT/Real-time

    /// <summary>
    /// Get MQTT credentials for real-time updates
    /// </summary>
    public async Task<TapsiShopMqttCredentials?> GetMqttCredentialsAsync(CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync(
            $"{FrontendBaseUrl}/api/mqtt-credentials",
            ct);

        if (!response.IsSuccessStatusCode) return null;

        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopMqttCredentials>(content);
    }

    #endregion

    #region Menu & CMS

    /// <summary>
    /// Get vendor menu groups
    /// </summary>
    public async Task<TapsiShopApiResponse<object>?> GetMenuGroupsAsync(CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync(
            $"{ApiGatewayBaseUrl}/Web/CMS/menugroups/vendor/my-menu/9001",
            ct);

        if (!response.IsSuccessStatusCode) return null;

        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<object>>(content);
    }

    /// <summary>
    /// Get dashboard page content
    /// </summary>
    public async Task<TapsiShopApiResponse<object>?> GetDashboardPageAsync(CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync(
            $"{ApiGatewayBaseUrl}/Web/CMS/pages/platformType/1021001/name/VendorPanelDashboard",
            ct);

        if (!response.IsSuccessStatusCode) return null;

        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<object>>(content);
    }

    #endregion

    #region Workflow

    /// <summary>
    /// Get workflow state by code
    /// </summary>
    public async Task<TapsiShopApiResponse<TapsiShopWorkflowState>?> GetWorkflowStateAsync(
        int workflowId,
        string stateCode,
        CancellationToken ct = default)
    {
        var response = await _httpClient.GetAsync(
            $"{ApiGatewayBaseUrl}/Workflow/stateMachine/{workflowId}/state-by-code?code={stateCode}",
            ct);

        if (!response.IsSuccessStatusCode) return null;

        var content = await response.Content.ReadAsStringAsync(ct);
        return JsonConvert.DeserializeObject<TapsiShopApiResponse<TapsiShopWorkflowState>>(content);
    }

    #endregion

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}
