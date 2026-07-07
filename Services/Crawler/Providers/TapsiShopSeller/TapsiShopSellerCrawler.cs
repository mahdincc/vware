using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Models.Shops.TapsiShopSeller;
using Microsoft.Playwright;
using Newtonsoft.Json;
using Serilog;

namespace Crawler.Providers.TapsiShopSeller;

/// <summary>
/// Comprehensive crawler for TapsiShop Seller Panel
/// Combines Playwright browser automation with direct API calls
/// </summary>
public class TapsiShopSellerCrawler : IAsyncDisposable
{
    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private IBrowserContext? _context;
    private IPage? _page;
    private readonly TapsiShopSellerApiClient _apiClient;

    private string? _authToken;
    private string? _vendorId;
    private bool _isAuthenticated;
    private readonly List<HarEntry> _harEntries = new();

    private const string FrontendBaseUrl = "https://vendor.tapsi.shop";
    private const string ApiGatewayBaseUrl = "https://vendorgw.tapsi.shop";

    public TapsiShopSellerCrawler()
    {
        _apiClient = new TapsiShopSellerApiClient();
    }

    #region Browser Management

    /// <summary>
    /// Initialize Playwright browser
    /// </summary>
    public async Task InitializeBrowserAsync(bool headless = true)
    {
        Log.Information("Initializing Playwright browser (headless: {Headless})", headless);

        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = headless,
            Args = new[] { "--disable-blink-features=AutomationControlled" }
        });

        _context = await _browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 1920, Height = 1080 },
            UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36",
            Locale = "fa-IR",
            TimezoneId = "Asia/Tehran"
        });

        _page = await _context.NewPageAsync();

        // Setup request interception for HAR recording
        _page.Request += (_, request) =>
        {
            if (request.Url.Contains("vendorgw.tapsi.shop") ||
                request.Url.Contains("api/"))
            {
                _harEntries.Add(new HarEntry
                {
                    Method = request.Method,
                    Url = request.Url,
                    Timestamp = DateTimeOffset.UtcNow,
                    RequestHeaders = request.Headers.ToDictionary(h => h.Key, h => h.Value)
                });
            }
        };

        _page.Response += async (_, response) =>
        {
            if (response.Url.Contains("vendorgw.tapsi.shop") ||
                response.Url.Contains("api/"))
            {
                var entry = _harEntries.LastOrDefault(e => e.Url == response.Url);
                if (entry != null)
                {
                    entry.Status = response.Status;
                    entry.ResponseHeaders = response.Headers.ToDictionary(h => h.Key, h => h.Value);
                    try
                    {
                        entry.ResponseBody = await response.TextAsync();
                    }
                    catch { }
                }
            }
        };

        Log.Information("Browser initialized successfully");
    }

    /// <summary>
    /// Start HAR recording
    /// </summary>
    public void StartHarRecording()
    {
        _harEntries.Clear();
        Log.Information("HAR recording started");
    }

    /// <summary>
    /// Save HAR log to file
    /// </summary>
    public async Task SaveHarLogAsync(string filePath)
    {
        var harLog = new
        {
            log = new
            {
                version = "1.2",
                creator = new { name = "TapsiShopSellerCrawler", version = "1.0" },
                entries = _harEntries.Select(e => new
                {
                    startedDateTime = e.Timestamp.ToString("o"),
                    request = new
                    {
                        method = e.Method,
                        url = e.Url,
                        headers = e.RequestHeaders?.Select(h => new { name = h.Key, value = h.Value })
                    },
                    response = new
                    {
                        status = e.Status,
                        headers = e.ResponseHeaders?.Select(h => new { name = h.Key, value = h.Value }),
                        content = new { text = e.ResponseBody }
                    }
                })
            }
        };

        var json = JsonConvert.SerializeObject(harLog, Formatting.Indented);
        await File.WriteAllTextAsync(filePath, json);
        Log.Information("HAR log saved to {Path} ({Count} entries)", filePath, _harEntries.Count);
    }

    #endregion

    #region Authentication

    /// <summary>
    /// Authenticate using browser (manual login)
    /// </summary>
    public async Task<bool> AuthenticateWithBrowserAsync(string? cookiesPath = null)
    {
        if (_page == null)
            throw new InvalidOperationException("Browser not initialized. Call InitializeBrowserAsync first.");

        // Try to load existing cookies
        if (!string.IsNullOrEmpty(cookiesPath) && File.Exists(cookiesPath))
        {
            Log.Information("Loading cookies from {Path}", cookiesPath);
            var cookiesJson = await File.ReadAllTextAsync(cookiesPath);
            var cookies = JsonConvert.DeserializeObject<IEnumerable<Cookie>>(cookiesJson);
            if (cookies != null)
            {
                await _context!.AddCookiesAsync(cookies);
            }
        }

        // Navigate to dashboard
        await _page.GotoAsync($"{FrontendBaseUrl}/dashboard");
        await _page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        // Check if we're logged in
        var url = _page.Url;
        if (url.Contains("/auth/signin") || url.Contains("/login"))
        {
            Log.Information("Not authenticated. Please log in manually in the browser window...");
            Log.Information("Waiting for successful login (max 5 minutes)...");

            // Wait for redirect to dashboard after login
            try
            {
                await _page.WaitForURLAsync(
                    u => u.Contains("/dashboard") || u.Contains("/products"),
                    new PageWaitForURLOptions { Timeout = 300000 });

                Log.Information("Login successful!");
            }
            catch (TimeoutException)
            {
                Log.Error("Login timeout - user did not complete login within 5 minutes");
                return false;
            }
        }

        // Extract auth token from cookies
        var cookies2 = await _context!.CookiesAsync();
        var authCookie = cookies2.FirstOrDefault(c => c.Name == "auth-token");

        if (authCookie != null)
        {
            _authToken = authCookie.Value;
            _apiClient.SetAuthToken(_authToken);
            _isAuthenticated = true;

            // Save cookies for future use
            if (!string.IsNullOrEmpty(cookiesPath))
            {
                var cookiesJson = JsonConvert.SerializeObject(cookies2, Formatting.Indented);
                await File.WriteAllTextAsync(cookiesPath, cookiesJson);
                Log.Information("Cookies saved to {Path}", cookiesPath);
            }

            // Get vendor info
            var userDataResponse = await _apiClient.GetUserExtraDataAsync();
            if (userDataResponse?.Success == true && userDataResponse.Data != null)
            {
                _vendorId = userDataResponse.Data.VendorId;
                Log.Information("Authenticated as vendor: {VendorName} ({VendorId})",
                    userDataResponse.Data.VendorName, _vendorId);
            }

            return true;
        }

        Log.Warning("Could not extract auth token from cookies");
        return false;
    }

    /// <summary>
    /// Set auth token directly
    /// </summary>
    public void SetAuthToken(string token, string? vendorId = null)
    {
        _authToken = token;
        _vendorId = vendorId;
        _apiClient.SetAuthToken(token, vendorId);
        _isAuthenticated = true;
    }

    #endregion

    #region Crawling

    /// <summary>
    /// Crawl all data from seller panel
    /// </summary>
    public async Task<TapsiShopSellerCrawlResult> CrawlAllAsync(
        bool includeOrders = true,
        int salesChartDays = 7,
        CancellationToken ct = default)
    {
        var result = new TapsiShopSellerCrawlResult
        {
            CrawlStartTime = DateTimeOffset.UtcNow
        };

        try
        {
            // Get vendor info
            Log.Information("Fetching vendor info...");
            var userDataResponse = await _apiClient.GetUserExtraDataAsync(ct);
            if (userDataResponse?.Success == true && userDataResponse.Data != null)
            {
                result.VendorInfo = new TapsiShopVendorInfo
                {
                    Id = userDataResponse.Data.VendorId,
                    Name = userDataResponse.Data.VendorName
                };
            }

            // Get all products
            Log.Information("Crawling products...");
            result.Products = await _apiClient.GetAllProductsAsync(ct: ct);
            Log.Information("Fetched {Count} products", result.Products.Count);

            // Get categories
            Log.Information("Fetching categories...");
            var categoriesResponse = await _apiClient.GetRootCategoriesAsync(ct);
            if (categoriesResponse?.Success == true && categoriesResponse.Data != null)
            {
                result.Categories = categoriesResponse.Data;
            }

            // Get brands
            Log.Information("Fetching brands...");
            var brandsResponse = await _apiClient.GetBrandsAsync(ct: ct);
            if (brandsResponse?.Success == true && brandsResponse.Data?.Items != null)
            {
                result.Brands = brandsResponse.Data.Items;
            }

            // Get API tokens
            Log.Information("Fetching API tokens...");
            var tokensResponse = await _apiClient.GetApiTokensAsync(ct: ct);
            if (tokensResponse?.Success == true && tokensResponse.Data?.Items != null)
            {
                result.Tokens = tokensResponse.Data.Items;
            }

            // Get sales chart
            Log.Information("Fetching sales data...");
            var salesResponse = await _apiClient.GetSalesChartAsync(salesChartDays, ct);
            if (salesResponse?.Success == true && salesResponse.Data != null)
            {
                result.SalesChart = salesResponse.Data;
            }

            // Build dashboard summary
            result.DashboardSummary = new TapsiShopDashboardSummary
            {
                SalesChart = result.SalesChart,
                TotalProducts = result.TotalProducts,
                ActiveProducts = result.ActiveProducts,
                InStockProducts = result.InStockProducts,
                OutOfStockProducts = result.OutOfStockProducts,
                RunningOutProducts = result.RunningOutProducts,
                TodaySales = result.SalesChart?.TotalSales ?? 0,
                TodayOrders = result.SalesChart?.TotalOrders ?? 0,
                LastSync = DateTimeOffset.UtcNow
            };

            // Get orders if requested
            if (includeOrders)
            {
                Log.Information("Fetching daily pickup orders...");
                var today = DateTimeOffset.UtcNow;
                for (int i = 0; i < 7; i++)
                {
                    var date = today.AddDays(-i);
                    var pickupResponse = await _apiClient.GetDailyPickupOrdersAsync(date, ct);
                    if (pickupResponse?.Success == true && pickupResponse.Data != null)
                    {
                        result.DailyPickups.Add(pickupResponse.Data);
                        if (pickupResponse.Data.Orders != null)
                        {
                            result.Orders.AddRange(pickupResponse.Data.Orders);
                        }
                    }
                    await Task.Delay(200, ct); // Rate limiting
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error during crawl");
            result.Errors.Add(ex.Message);
        }

        result.CrawlEndTime = DateTimeOffset.UtcNow;
        return result;
    }

    /// <summary>
    /// Quick inventory crawl (products only)
    /// </summary>
    public async Task<List<TapsiShopProduct>> CrawlInventoryAsync(CancellationToken ct = default)
    {
        Log.Information("Starting inventory crawl...");
        var products = await _apiClient.GetAllProductsAsync(ct: ct);
        Log.Information("Crawled {Count} products", products.Count);
        return products;
    }

    /// <summary>
    /// Discover API endpoints by navigating the panel
    /// </summary>
    public async Task<List<HarEntry>> DiscoverEndpointsAsync()
    {
        if (_page == null)
            throw new InvalidOperationException("Browser not initialized");

        StartHarRecording();

        var pagesToVisit = new[]
        {
            "/dashboard",
            "/products/management",
            "/products/sell",
            "/orders",
            "/orders/dailyPickup",
            "/token-request",
            "/profile/working-calendar",
            "/reports"
        };

        foreach (var pagePath in pagesToVisit)
        {
            try
            {
                Log.Information("Visiting {Page}...", pagePath);
                await _page.GotoAsync($"{FrontendBaseUrl}{pagePath}");
                await _page.WaitForLoadStateAsync(LoadState.NetworkIdle);
                await Task.Delay(2000);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Error visiting {Page}", pagePath);
            }
        }

        var uniqueEndpoints = _harEntries
            .GroupBy(e => $"{e.Method} {e.Url.Split('?')[0]}")
            .Select(g => g.First())
            .ToList();

        Log.Information("Discovered {Count} unique API endpoints", uniqueEndpoints.Count);
        return uniqueEndpoints;
    }

    #endregion

    #region Export

    /// <summary>
    /// Export crawl result to JSON
    /// </summary>
    public async Task ExportToJsonAsync(TapsiShopSellerCrawlResult result, string filePath)
    {
        var json = JsonConvert.SerializeObject(result, Formatting.Indented);
        await File.WriteAllTextAsync(filePath, json);
        Log.Information("Crawl result exported to {Path}", filePath);
    }

    /// <summary>
    /// Export inventory to CSV
    /// </summary>
    public async Task ExportInventoryToCsvAsync(List<TapsiShopProduct> products, string filePath)
    {
        var sb = new StringBuilder();
        sb.AppendLine("ID,SKU,HSIN,ProductName,BrandName,CategoryName,OriginalPrice,FinalPrice,DiscountPercent,Stock,StateCode,StateName,IsOriginal,IsRunningOut,ModifiedOn");

        foreach (var p in products)
        {
            sb.AppendLine(string.Join(",",
                p.Id,
                p.Sku,
                p.Hsin,
                $"\"{p.ProductName.Replace("\"", "\"\"")}\"",
                $"\"{p.BrandName}\"",
                $"\"{p.CategoryName}\"",
                p.OriginalPrice,
                p.FinalPrice,
                p.DiscountPercent,
                p.EffectiveStock,
                p.StateCode,
                $"\"{p.StateName}\"",
                p.IsOriginal,
                p.IsRunningOut,
                p.ModifiedOn?.ToString("yyyy-MM-dd HH:mm:ss") ?? ""
            ));
        }

        await File.WriteAllTextAsync(filePath, sb.ToString(), Encoding.UTF8);
        Log.Information("Inventory exported to {Path} ({Count} products)", filePath, products.Count);
    }

    #endregion

    public async ValueTask DisposeAsync()
    {
        _apiClient.Dispose();

        if (_page != null)
            await _page.CloseAsync();

        if (_context != null)
            await _context.CloseAsync();

        if (_browser != null)
            await _browser.CloseAsync();

        _playwright?.Dispose();
    }
}

/// <summary>
/// HAR entry for network logging
/// </summary>
public class HarEntry
{
    public string Method { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public DateTimeOffset Timestamp { get; set; }
    public int Status { get; set; }
    public Dictionary<string, string>? RequestHeaders { get; set; }
    public Dictionary<string, string>? ResponseHeaders { get; set; }
    public string? RequestBody { get; set; }
    public string? ResponseBody { get; set; }
}
