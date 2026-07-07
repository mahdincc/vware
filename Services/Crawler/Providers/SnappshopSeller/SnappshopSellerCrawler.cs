using System.Text.RegularExpressions;
using Crawler.Models.Shops.SnappshopSeller;
using Microsoft.Playwright;
using Newtonsoft.Json;
using Serilog;

namespace Crawler.Providers.SnappshopSeller;

/// <summary>
/// Comprehensive crawler for Snappshop Seller Panel (seller.snappshop.ir)
/// Supports API crawling, HAR recording, and browser automation via Playwright
/// </summary>
public class SnappshopSellerCrawler : IAsyncDisposable
{
    private readonly SnappshopSellerApiClient _apiClient;
    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private IBrowserContext? _context;
    private IPage? _page;
    private HarLog? _harLog;
    private bool _isRecordingHar;
    private readonly object _harLock = new();

    private const string SellerUrl = "https://seller.snappshop.ir";
    private const string ApiBaseUrl = "https://apix.snappshop.ir";

    public SnappshopSellerCrawler()
    {
        _apiClient = new SnappshopSellerApiClient();
    }

    #region Authentication & Setup

    /// <summary>
    /// Initialize Playwright browser for automation and HAR recording
    /// </summary>
    public async Task InitializeBrowserAsync(bool headless = true)
    {
        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = headless,
            Args = new[]
            {
                "--disable-blink-features=AutomationControlled",
                "--disable-features=IsolateOrigins,site-per-process",
                "--no-sandbox"
            }
        });

        _context = await _browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 1920, Height = 1080 },
            UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36",
            Locale = "fa-IR"
        });

        _page = await _context.NewPageAsync();

        // Setup request interception for HAR recording
        await SetupHarRecordingAsync();

        Log.Information("Browser initialized for Snappshop Seller Crawler");
    }

    private async Task SetupHarRecordingAsync()
    {
        if (_page == null) return;

        _harLog = new HarLog
        {
            StartTime = DateTime.UtcNow,
            Entries = new List<HarEntry>()
        };

        _page.Request += async (_, request) =>
        {
            if (!_isRecordingHar) return;
            if (!request.Url.Contains("snappshop.ir")) return;

            var entry = new HarEntry
            {
                Url = request.Url,
                Method = request.Method,
                RequestHeaders = request.Headers,
                RequestBody = request.PostData,
                Timestamp = DateTime.UtcNow
            };

            lock (_harLock)
            {
                _harLog?.Entries.Add(entry);
            }
        };

        _page.Response += async (_, response) =>
        {
            if (!_isRecordingHar) return;
            if (!response.Url.Contains("snappshop.ir")) return;

            lock (_harLock)
            {
                var entry = _harLog?.Entries.LastOrDefault(e => e.Url == response.Url);
                if (entry != null)
                {
                    entry.StatusCode = response.Status;
                    entry.ResponseHeaders = response.Headers;
                    entry.ContentType = response.Headers.GetValueOrDefault("content-type", "");
                    entry.DurationMs = (DateTime.UtcNow - entry.Timestamp).TotalMilliseconds;

                    // Try to get response body for JSON responses
                    if (entry.ContentType.Contains("application/json"))
                    {
                        try
                        {
                            var body = response.TextAsync().GetAwaiter().GetResult();
                            entry.ResponseBody = body;
                            entry.ResponseSize = body.Length;
                        }
                        catch { }
                    }
                }
            }
        };
    }

    /// <summary>
    /// Start HAR recording
    /// </summary>
    public void StartHarRecording()
    {
        _isRecordingHar = true;
        lock (_harLock)
        {
            _harLog = new HarLog
            {
                StartTime = DateTime.UtcNow,
                Entries = new List<HarEntry>()
            };
        }
        Log.Information("HAR recording started");
    }

    /// <summary>
    /// Stop HAR recording and return log
    /// </summary>
    public HarLog? StopHarRecording()
    {
        _isRecordingHar = false;
        lock (_harLock)
        {
            if (_harLog != null)
            {
                _harLog.EndTime = DateTime.UtcNow;
            }
            return _harLog;
        }
    }

    /// <summary>
    /// Save HAR log to file
    /// </summary>
    public async Task SaveHarLogAsync(string filePath)
    {
        var harLog = StopHarRecording();
        if (harLog != null)
        {
            var json = JsonConvert.SerializeObject(harLog, Formatting.Indented);
            await File.WriteAllTextAsync(filePath, json);
            Log.Information("HAR log saved to {FilePath}", filePath);
        }
    }

    /// <summary>
    /// Authenticate using browser (for manual login or cookie-based auth)
    /// </summary>
    public async Task<bool> AuthenticateWithBrowserAsync(string? savedCookiesPath = null)
    {
        if (_page == null)
            await InitializeBrowserAsync(headless: false);

        try
        {
            // Load saved cookies if available
            if (!string.IsNullOrEmpty(savedCookiesPath) && File.Exists(savedCookiesPath))
            {
                var cookiesJson = await File.ReadAllTextAsync(savedCookiesPath);
                var cookies = JsonConvert.DeserializeObject<List<Cookie>>(cookiesJson);
                if (cookies != null)
                {
                    await _context!.AddCookiesAsync(cookies.Select(c => new Cookie
                    {
                        Name = c.Name,
                        Value = c.Value,
                        Domain = c.Domain,
                        Path = c.Path,
                        Expires = c.Expires,
                        HttpOnly = c.HttpOnly,
                        Secure = c.Secure,
                        SameSite = c.SameSite
                    }));
                }
            }

            // Navigate to seller dashboard
            await _page!.GotoAsync(SellerUrl, new PageGotoOptions
            {
                WaitUntil = WaitUntilState.NetworkIdle,
                Timeout = 60000
            });

            // Check if we're on the dashboard or need to login
            var currentUrl = _page.Url;

            if (currentUrl.Contains("/login") || currentUrl.Contains("/auth"))
            {
                Log.Information("Login required. Please login manually...");

                // Wait for manual login
                await _page.WaitForURLAsync(
                    new Regex(@"seller\.snappshop\.ir/(dashboard|inventory|orders)"),
                    new PageWaitForURLOptions { Timeout = 300000 }); // 5 min timeout
            }

            // Extract bearer token from local storage or requests
            var token = await ExtractBearerTokenAsync();
            if (!string.IsNullOrEmpty(token))
            {
                _apiClient.SetAuthToken(token);

                // Save cookies for future use
                var cookies = await _context!.CookiesAsync();
                if (!string.IsNullOrEmpty(savedCookiesPath))
                {
                    var json = JsonConvert.SerializeObject(cookies, Formatting.Indented);
                    await File.WriteAllTextAsync(savedCookiesPath, json);
                }

                Log.Information("Successfully authenticated with Snappshop Seller Panel");
                return true;
            }

            Log.Warning("Failed to extract authentication token");
            return false;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Authentication failed");
            return false;
        }
    }

    /// <summary>
    /// Set authentication token directly (from external source)
    /// </summary>
    public void SetAuthToken(string bearerToken, string vendorCode)
    {
        _apiClient.SetAuthToken(bearerToken);
        _apiClient.SetVendorCode(vendorCode);
    }

    private async Task<string?> ExtractBearerTokenAsync()
    {
        if (_page == null) return null;

        try
        {
            // Try to get from localStorage
            var token = await _page.EvaluateAsync<string?>(@"() => {
                return localStorage.getItem('access_token') ||
                       localStorage.getItem('token') ||
                       sessionStorage.getItem('access_token') ||
                       sessionStorage.getItem('token');
            }");

            if (!string.IsNullOrEmpty(token))
                return token;

            // Try to intercept from network requests
            var tokenFromRequest = await _page.EvaluateAsync<string?>(@"() => {
                const token = window.__NUXT__?.state?.auth?.token;
                return token;
            }");

            return tokenFromRequest;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to extract bearer token from browser");
            return null;
        }
    }

    #endregion

    #region Crawling Operations

    /// <summary>
    /// Run comprehensive crawl of all seller data
    /// </summary>
    public async Task<SnappshopSellerCrawlResult> CrawlAllAsync(
        bool includeHistory = true,
        int historyDays = 30,
        CancellationToken ct = default)
    {
        var result = new SnappshopSellerCrawlResult
        {
            CrawlStartTime = DateTime.UtcNow
        };

        try
        {
            // 1. Get seller info and vendors
            Log.Information("Fetching seller info...");
            var sellerInfo = await _apiClient.GetSellerInfoAsync(ct);
            if (sellerInfo?.Status == true && sellerInfo.Data != null)
            {
                result.SellerInfo = sellerInfo.Data;
                result.Vendors = sellerInfo.Data.VendorList;

                // 2. Crawl each vendor
                foreach (var vendor in sellerInfo.Data.VendorList)
                {
                    _apiClient.SetVendorCode(vendor.Id);
                    await CrawlVendorAsync(vendor.Id, result, includeHistory, historyDays, ct);
                }
            }
            else
            {
                result.Errors.Add("Failed to fetch seller info");
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error during comprehensive crawl");
            result.Errors.Add($"Crawl error: {ex.Message}");
        }

        result.CrawlEndTime = DateTime.UtcNow;
        result.HarLog = _harLog;
        return result;
    }

    private async Task CrawlVendorAsync(
        string vendorCode,
        SnappshopSellerCrawlResult result,
        bool includeHistory,
        int historyDays,
        CancellationToken ct)
    {
        Log.Information("Crawling vendor: {VendorCode}", vendorCode);

        // Get counters
        var counters = await _apiClient.GetCountersAsync(vendorCode, new[] { "new_orders", "inbox" }, ct);
        if (counters?.Status == true)
        {
            result.Counters[vendorCode] = counters.Data;
        }

        // Crawl inventory
        await CrawlInventoryAsync(vendorCode, result, ct);

        // Crawl orders by type
        await CrawlOrdersAsync(vendorCode, result, ct);

        // Crawl order history if requested
        if (includeHistory)
        {
            await CrawlOrderHistoryAsync(vendorCode, result, historyDays, ct);
        }

        // Crawl shipments
        await CrawlShipmentsAsync(vendorCode, result, ct);

        // Get reports
        await CrawlReportsAsync(vendorCode, result, historyDays, ct);
    }

    /// <summary>
    /// Crawl all inventory products
    /// </summary>
    public async Task<List<InventoryProduct>> CrawlInventoryAsync(
        string vendorCode,
        SnappshopSellerCrawlResult? result = null,
        CancellationToken ct = default)
    {
        var allProducts = new List<InventoryProduct>();
        int page = 1;
        int totalPages = 1;

        Log.Information("Crawling inventory for vendor: {VendorCode}", vendorCode);

        do
        {
            var response = await _apiClient.GetInventoryProductsAsync(vendorCode, page, 100, ct: ct);
            if (response?.Status == true && response.Data != null)
            {
                allProducts.AddRange(response.Data);

                if (response.Meta?.Pagination != null)
                {
                    totalPages = response.Meta.Pagination.TotalPages;
                    Log.Information("Inventory page {Page}/{TotalPages}, products: {Count}",
                        page, totalPages, allProducts.Count);
                }

                page++;
            }
            else
            {
                break;
            }

            // Rate limiting
            await Task.Delay(200, ct);

        } while (page <= totalPages);

        if (result != null)
        {
            result.Inventory[vendorCode] = allProducts;
        }

        Log.Information("Crawled {Count} products for vendor: {VendorCode}", allProducts.Count, vendorCode);
        return allProducts;
    }

    /// <summary>
    /// Crawl orders by all delivery types
    /// </summary>
    public async Task CrawlOrdersAsync(
        string vendorCode,
        SnappshopSellerCrawlResult result,
        CancellationToken ct = default)
    {
        var orderTypes = new[] { "express", "normal", "ship_by_seller", "next_day" };
        var allOrders = new List<Order>();

        foreach (var orderType in orderTypes)
        {
            int page = 1;
            int totalPages = 1;

            Log.Information("Crawling {OrderType} orders for vendor: {VendorCode}", orderType, vendorCode);

            do
            {
                var response = await _apiClient.GetOrdersAsync(vendorCode, orderType, page, 50, ct: ct);
                if (response?.Status == true && response.Data != null)
                {
                    allOrders.AddRange(response.Data);

                    if (response.Meta?.Pagination != null)
                    {
                        totalPages = response.Meta.Pagination.TotalPages;
                    }

                    page++;
                }
                else
                {
                    break;
                }

                await Task.Delay(200, ct);

            } while (page <= totalPages);
        }

        // Get return orders
        var returns = await _apiClient.GetReturnOrdersAsync(vendorCode, ct: ct);
        if (returns?.Status == true && returns.Data != null)
        {
            allOrders.AddRange(returns.Data);
        }

        result.Orders[vendorCode] = allOrders;
        Log.Information("Crawled {Count} total orders for vendor: {VendorCode}", allOrders.Count, vendorCode);
    }

    /// <summary>
    /// Crawl order history for date range
    /// </summary>
    public async Task CrawlOrderHistoryAsync(
        string vendorCode,
        SnappshopSellerCrawlResult result,
        int days,
        CancellationToken ct = default)
    {
        var endDate = DateTimeOffset.UtcNow.Date;
        var startDate = endDate.AddDays(-days);
        var historyOrders = new List<Order>();
        int page = 1;
        int totalPages = 1;

        Log.Information("Crawling order history {StartDate} to {EndDate} for vendor: {VendorCode}",
            startDate.ToString("yyyy-MM-dd"), endDate.ToString("yyyy-MM-dd"), vendorCode);

        do
        {
            var response = await _apiClient.GetOrderHistoryAsync(vendorCode, startDate, endDate, page, 50, ct);
            if (response?.Status == true && response.Data != null)
            {
                historyOrders.AddRange(response.Data);

                if (response.Meta?.Pagination != null)
                {
                    totalPages = response.Meta.Pagination.TotalPages;
                }

                page++;
            }
            else
            {
                break;
            }

            await Task.Delay(200, ct);

        } while (page <= totalPages);

        // Merge with existing orders
        var existingOrders = result.Orders.GetValueOrDefault(vendorCode, new List<Order>());
        var existingIds = new HashSet<string>(existingOrders.Select(o => o.Id));
        var newOrders = historyOrders.Where(o => !existingIds.Contains(o.Id)).ToList();
        existingOrders.AddRange(newOrders);
        result.Orders[vendorCode] = existingOrders;

        Log.Information("Crawled {Count} history orders for vendor: {VendorCode}", historyOrders.Count, vendorCode);
    }

    /// <summary>
    /// Crawl shipments
    /// </summary>
    public async Task CrawlShipmentsAsync(
        string vendorCode,
        SnappshopSellerCrawlResult result,
        CancellationToken ct = default)
    {
        var allShipments = new List<Shipment>();
        int page = 1;
        int totalPages = 1;

        Log.Information("Crawling shipments for vendor: {VendorCode}", vendorCode);

        do
        {
            var response = await _apiClient.GetShipmentsAsync(vendorCode, page, 50, ct: ct);
            if (response?.Status == true && response.Data != null)
            {
                allShipments.AddRange(response.Data);

                if (response.Meta?.Pagination != null)
                {
                    totalPages = response.Meta.Pagination.TotalPages;
                }

                page++;
            }
            else
            {
                break;
            }

            await Task.Delay(200, ct);

        } while (page <= totalPages);

        result.Shipments[vendorCode] = allShipments;
        Log.Information("Crawled {Count} shipments for vendor: {VendorCode}", allShipments.Count, vendorCode);
    }

    /// <summary>
    /// Crawl reports
    /// </summary>
    public async Task CrawlReportsAsync(
        string vendorCode,
        SnappshopSellerCrawlResult result,
        int days,
        CancellationToken ct = default)
    {
        var endDate = DateTimeOffset.UtcNow.Date;
        var startDate = endDate.AddDays(-days);

        Log.Information("Crawling reports for vendor: {VendorCode}", vendorCode);

        // Sales report
        var salesReport = await _apiClient.GetSalesReportAsync(vendorCode, startDate, endDate, ct);
        if (salesReport?.Status == true && salesReport.Data != null)
        {
            result.SalesReports.AddRange(salesReport.Data);
        }

        // Inventory report
        var inventoryReport = await _apiClient.GetInventoryReportAsync(vendorCode, ct);
        if (inventoryReport?.Status == true)
        {
            result.InventoryReport = inventoryReport.Data;
        }
    }

    #endregion

    #region Browser Automation

    /// <summary>
    /// Navigate to page and record network activity
    /// </summary>
    public async Task NavigateAndRecordAsync(string path, int waitMs = 3000)
    {
        if (_page == null)
            await InitializeBrowserAsync(headless: true);

        var url = path.StartsWith("http") ? path : $"{SellerUrl}{path}";

        Log.Information("Navigating to: {Url}", url);

        await _page!.GotoAsync(url, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.NetworkIdle,
            Timeout = 30000
        });

        await Task.Delay(waitMs);
    }

    /// <summary>
    /// Discover all API endpoints by navigating through the seller panel
    /// </summary>
    public async Task<List<HarEntry>> DiscoverEndpointsAsync()
    {
        if (_page == null)
            await InitializeBrowserAsync(headless: false);

        StartHarRecording();

        var pagesToVisit = new[]
        {
            "/dashboard",
            "/inventory",
            "/inventory/add-product",
            "/inventory/batch-update",
            "/inventory/bulk-update",
            "/inventory/warehouse-items",
            "/orders/express",
            "/orders/normal",
            "/orders/ship-by-seller",
            "/orders/next-day",
            "/orders/return",
            "/orders/history",
            "/shipments",
            "/reports",
            "/inbox",
            "/settings"
        };

        foreach (var path in pagesToVisit)
        {
            try
            {
                await NavigateAndRecordAsync(path, 2000);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to navigate to {Path}", path);
            }
        }

        var harLog = StopHarRecording();

        // Filter to only API endpoints
        var apiEndpoints = harLog?.Entries
            .Where(e => e.Url.Contains("apix.snappshop.ir") &&
                       e.Method != "OPTIONS" &&
                       e.StatusCode == 200)
            .DistinctBy(e => $"{e.Method}:{e.Url.Split('?')[0]}")
            .ToList() ?? new List<HarEntry>();

        Log.Information("Discovered {Count} unique API endpoints", apiEndpoints.Count);
        return apiEndpoints;
    }

    /// <summary>
    /// Take screenshot of current page
    /// </summary>
    public async Task<byte[]> TakeScreenshotAsync()
    {
        if (_page == null)
            throw new InvalidOperationException("Browser not initialized");

        return await _page.ScreenshotAsync(new PageScreenshotOptions
        {
            FullPage = true,
            Type = ScreenshotType.Png
        });
    }

    #endregion

    #region Data Export

    /// <summary>
    /// Export crawl results to JSON file
    /// </summary>
    public async Task ExportToJsonAsync(SnappshopSellerCrawlResult result, string filePath)
    {
        var json = JsonConvert.SerializeObject(result, Formatting.Indented, new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore
        });
        await File.WriteAllTextAsync(filePath, json);
        Log.Information("Crawl results exported to: {FilePath}", filePath);
    }

    /// <summary>
    /// Export inventory to CSV
    /// </summary>
    public async Task ExportInventoryToCsvAsync(List<InventoryProduct> products, string filePath)
    {
        var lines = new List<string>
        {
            "ID,SKU,ProductNumber,Title,TitleEn,Category,Brand,Price,BuyBox,Stock,WarehouseStock,Active,IsBuyBox,CreatedAt,Url"
        };

        foreach (var p in products)
        {
            lines.Add(string.Join(",",
                EscapeCsv(p.Id),
                EscapeCsv(p.Sku),
                p.ProductNumber,
                EscapeCsv(p.Title),
                EscapeCsv(p.TitleEn),
                EscapeCsv(p.Category?.Title ?? ""),
                EscapeCsv(p.Brand?.Title ?? ""),
                p.Price,
                p.BuyBox ?? 0,
                p.Stock,
                p.WarehouseStock,
                p.Active,
                p.IsBuyBox,
                EscapeCsv(p.CreatedAt),
                EscapeCsv($"https://snappshop.ir{p.Url}")
            ));
        }

        await File.WriteAllLinesAsync(filePath, lines);
        Log.Information("Inventory exported to CSV: {FilePath}", filePath);
    }

    /// <summary>
    /// Export orders to CSV
    /// </summary>
    public async Task ExportOrdersToCsvAsync(List<Order> orders, string filePath)
    {
        var lines = new List<string>
        {
            "OrderNumber,Status,DeliveryType,CustomerName,TotalPrice,FinalPrice,ItemsCount,CreatedAt,UpdatedAt"
        };

        foreach (var o in orders)
        {
            lines.Add(string.Join(",",
                o.OrderNumber,
                EscapeCsv(o.Status),
                EscapeCsv(o.DeliveryType),
                EscapeCsv(o.Customer?.Name ?? ""),
                o.TotalPrice,
                o.FinalPrice,
                o.Items.Count,
                EscapeCsv(o.CreatedAt),
                EscapeCsv(o.UpdatedAt)
            ));
        }

        await File.WriteAllLinesAsync(filePath, lines);
        Log.Information("Orders exported to CSV: {FilePath}", filePath);
    }

    private static string EscapeCsv(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        if (value.Contains(",") || value.Contains("\"") || value.Contains("\n"))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
        return value;
    }

    #endregion

    public async ValueTask DisposeAsync()
    {
        _apiClient.Dispose();

        if (_page != null)
        {
            await _page.CloseAsync();
        }

        if (_context != null)
        {
            await _context.CloseAsync();
        }

        if (_browser != null)
        {
            await _browser.CloseAsync();
        }

        _playwright?.Dispose();
    }
}
