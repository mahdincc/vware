using Crawler.Models.Shops.SnappshopSeller;
using Crawler.Providers.SnappshopSeller;
using Serilog;

namespace Crawler.Lab;

/// <summary>
/// Lab runner for testing and demonstrating Snappshop Seller Panel crawler
/// </summary>
public class SnappshopSellerLabRunner
{
    private readonly string _outputDir;

    public SnappshopSellerLabRunner(string? outputDir = null)
    {
        _outputDir = outputDir ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            "SnappshopCrawl",
            DateTimeOffset.UtcNow.ToString("yyyy-MM-dd_HH-mm"));

        Directory.CreateDirectory(_outputDir);
    }

    /// <summary>
    /// Run full crawl with manual browser authentication
    /// </summary>
    public async Task RunFullCrawlWithBrowserAuthAsync()
    {
        Log.Information("Starting Snappshop Seller Panel full crawl with browser auth...");
        Log.Information("Output directory: {OutputDir}", _outputDir);

        await using var crawler = new SnappshopSellerCrawler();

        // Initialize browser (non-headless for manual login)
        await crawler.InitializeBrowserAsync(headless: false);

        // Start HAR recording
        crawler.StartHarRecording();

        // Authenticate via browser
        var cookiesPath = Path.Combine(_outputDir, "cookies.json");
        var authenticated = await crawler.AuthenticateWithBrowserAsync(cookiesPath);

        if (!authenticated)
        {
            Log.Error("Authentication failed!");
            return;
        }

        // Run comprehensive crawl
        var result = await crawler.CrawlAllAsync(includeHistory: true, historyDays: 30);

        // Save HAR log
        await crawler.SaveHarLogAsync(Path.Combine(_outputDir, "network.har"));

        // Export results
        await crawler.ExportToJsonAsync(result, Path.Combine(_outputDir, "crawl_result.json"));

        // Export CSV files for each vendor
        foreach (var (vendorCode, products) in result.Inventory)
        {
            await crawler.ExportInventoryToCsvAsync(
                products,
                Path.Combine(_outputDir, $"inventory_{vendorCode}.csv"));
        }

        foreach (var (vendorCode, orders) in result.Orders)
        {
            await crawler.ExportOrdersToCsvAsync(
                orders,
                Path.Combine(_outputDir, $"orders_{vendorCode}.csv"));
        }

        Log.Information("Crawl completed!");
        PrintSummary(result);
    }

    /// <summary>
    /// Run crawl with existing authentication token
    /// </summary>
    public async Task RunCrawlWithTokenAsync(string bearerToken, string vendorCode)
    {
        Log.Information("Starting Snappshop Seller Panel crawl with token...");

        await using var crawler = new SnappshopSellerCrawler();

        // Set auth directly
        crawler.SetAuthToken(bearerToken, vendorCode);

        // Run crawl
        var result = await crawler.CrawlAllAsync();

        // Export
        await crawler.ExportToJsonAsync(result, Path.Combine(_outputDir, "crawl_result.json"));

        foreach (var (vc, products) in result.Inventory)
        {
            await crawler.ExportInventoryToCsvAsync(products, Path.Combine(_outputDir, $"inventory_{vc}.csv"));
        }

        Log.Information("Crawl completed!");
        PrintSummary(result);
    }

    /// <summary>
    /// Discover all API endpoints by navigating through the seller panel
    /// </summary>
    public async Task DiscoverEndpointsAsync()
    {
        Log.Information("Starting API endpoint discovery...");

        await using var crawler = new SnappshopSellerCrawler();

        // Initialize browser (non-headless for manual login)
        await crawler.InitializeBrowserAsync(headless: false);

        // Authenticate first
        var authenticated = await crawler.AuthenticateWithBrowserAsync();
        if (!authenticated)
        {
            Log.Error("Authentication failed!");
            return;
        }

        // Discover endpoints
        var endpoints = await crawler.DiscoverEndpointsAsync();

        // Save discovered endpoints
        var endpointsJson = Newtonsoft.Json.JsonConvert.SerializeObject(endpoints, Newtonsoft.Json.Formatting.Indented);
        await File.WriteAllTextAsync(Path.Combine(_outputDir, "discovered_endpoints.json"), endpointsJson);

        // Print summary
        Log.Information("Discovered {Count} API endpoints:", endpoints.Count);
        foreach (var endpoint in endpoints.Take(50))
        {
            Log.Information("  {Method} {Url}", endpoint.Method, endpoint.Url);
        }
    }

    /// <summary>
    /// Monitor real-time updates via WebSocket
    /// </summary>
    public async Task MonitorWebSocketAsync(string bearerToken, params string[] vendorCodes)
    {
        Log.Information("Starting WebSocket monitor for vendors: {Vendors}",
            string.Join(", ", vendorCodes));

        await using var monitor = new SnappshopWebSocketMonitor();

        // Setup event handlers
        monitor.Listener.OnConnected += (s, e) =>
            Log.Information("WebSocket connected!");

        monitor.Listener.OnDisconnected += (s, e) =>
            Log.Information("WebSocket disconnected");

        monitor.Listener.OnError += (s, error) =>
            Log.Error("WebSocket error: {Error}", error);

        monitor.Listener.OnOrderUpdate += (s, order) =>
            Log.Information("Order update: #{OrderNumber} - {Status}",
                order.OrderNumber, order.Status);

        monitor.Listener.OnInventoryUpdate += (s, inv) =>
            Log.Information("Inventory update: {ProductId} - Stock: {Stock}, Price: {Price}",
                inv.ProductId, inv.Stock, inv.Price);

        monitor.Listener.OnMessage += (s, msg) =>
            Log.Debug("Raw message: Type={Type}, Event={Event}",
                msg.Type, msg.Event);

        // Start monitoring
        using var cts = new CancellationTokenSource();

        Console.CancelKeyPress += (s, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        await monitor.StartAsync(bearerToken, vendorCodes, cts.Token);

        Log.Information("Press Ctrl+C to stop monitoring...");

        try
        {
            await Task.Delay(Timeout.Infinite, cts.Token);
        }
        catch (OperationCanceledException) { }

        await monitor.StopAsync();
        Log.Information("Monitor stopped");
    }

    /// <summary>
    /// Quick inventory check using API only
    /// </summary>
    public async Task<List<InventoryProduct>> QuickInventoryCheckAsync(string bearerToken, string vendorCode)
    {
        using var client = new SnappshopSellerApiClient();
        client.SetAuthToken(bearerToken);
        client.SetVendorCode(vendorCode);

        var products = new List<InventoryProduct>();
        int page = 1;
        int totalPages = 1;

        do
        {
            var response = await client.GetInventoryProductsAsync(vendorCode, page, 100);
            if (response?.Status == true && response.Data != null)
            {
                products.AddRange(response.Data);
                totalPages = response.Meta?.Pagination?.TotalPages ?? 1;
                page++;
            }
            else
            {
                break;
            }
        } while (page <= totalPages);

        Log.Information("Retrieved {Count} products for vendor {VendorCode}", products.Count, vendorCode);

        // Print summary
        var buyBoxCount = products.Count(p => p.IsBuyBox);
        var activeCount = products.Count(p => p.Active);
        var outOfStock = products.Count(p => p.Stock == 0);

        Log.Information("Summary:");
        Log.Information("  Total: {Total}", products.Count);
        Log.Information("  Active: {Active}", activeCount);
        Log.Information("  In BuyBox: {BuyBox}", buyBoxCount);
        Log.Information("  Out of Stock: {OutOfStock}", outOfStock);

        return products;
    }

    /// <summary>
    /// Analyze competitor prices (products where BuyBox is lower than our price)
    /// </summary>
    public async Task AnalyzeBuyBoxCompetitionAsync(string bearerToken, string vendorCode)
    {
        var products = await QuickInventoryCheckAsync(bearerToken, vendorCode);

        var competitiveProducts = products
            .Where(p => p.BuyBox.HasValue && p.BuyBox.Value < p.Price && p.Active)
            .OrderByDescending(p => p.Price - p.BuyBox!.Value)
            .ToList();

        Log.Information("\nCompetitive Analysis:");
        Log.Information("Products where BuyBox < Our Price: {Count}", competitiveProducts.Count);
        Log.Information("");

        foreach (var p in competitiveProducts.Take(20))
        {
            var diff = p.Price - p.BuyBox!.Value;
            var diffPercent = (diff * 100.0) / p.Price;

            Log.Information("{Title}",
                p.Title.Length > 60 ? p.Title.Substring(0, 57) + "..." : p.Title);
            Log.Information("  Our Price: {Price:N0} | BuyBox: {BuyBox:N0} | Diff: {Diff:N0} ({DiffPercent:F1}%)",
                p.Price, p.BuyBox, diff, diffPercent);
        }

        // Save analysis
        var analysisPath = Path.Combine(_outputDir, "buybox_analysis.csv");
        var lines = new List<string>
        {
            "ProductNumber,Title,OurPrice,BuyBox,Difference,DifferencePercent,InBuyBox,URL"
        };

        foreach (var p in competitiveProducts)
        {
            var diff = p.Price - p.BuyBox!.Value;
            var diffPercent = (diff * 100.0) / p.Price;
            lines.Add(string.Join(",",
                p.ProductNumber,
                $"\"{p.Title.Replace("\"", "\"\"")}\"",
                p.Price,
                p.BuyBox,
                diff,
                diffPercent.ToString("F2"),
                p.IsBuyBox,
                $"https://snappshop.ir{p.Url}"
            ));
        }

        await File.WriteAllLinesAsync(analysisPath, lines);
        Log.Information("\nAnalysis saved to: {Path}", analysisPath);
    }

    private void PrintSummary(SnappshopSellerCrawlResult result)
    {
        Log.Information("\n=== Crawl Summary ===");
        Log.Information("Duration: {Duration}",
            (result.CrawlEndTime - result.CrawlStartTime).ToString(@"hh\:mm\:ss"));
        Log.Information("Vendors: {Count}", result.Vendors.Count);

        foreach (var vendor in result.Vendors)
        {
            Log.Information("\n  Vendor: {Title} ({Id})", vendor.Title, vendor.Id);

            if (result.Inventory.TryGetValue(vendor.Id, out var products))
            {
                Log.Information("    Products: {Count}", products.Count);
                Log.Information("    Active: {Count}", products.Count(p => p.Active));
                Log.Information("    In BuyBox: {Count}", products.Count(p => p.IsBuyBox));
            }

            if (result.Orders.TryGetValue(vendor.Id, out var orders))
            {
                Log.Information("    Orders: {Count}", orders.Count);
            }

            if (result.Shipments.TryGetValue(vendor.Id, out var shipments))
            {
                Log.Information("    Shipments: {Count}", shipments.Count);
            }
        }

        if (result.Errors.Count > 0)
        {
            Log.Warning("\nErrors: {Count}", result.Errors.Count);
            foreach (var error in result.Errors)
            {
                Log.Warning("  - {Error}", error);
            }
        }

        Log.Information("\nOutput directory: {Dir}", _outputDir);
    }

    /// <summary>
    /// Interactive CLI menu for testing
    /// </summary>
    public static async Task RunInteractiveAsync()
    {
        var runner = new SnappshopSellerLabRunner();

        Console.WriteLine("\n=== Snappshop Seller Panel Crawler Lab ===\n");
        Console.WriteLine("1. Full crawl with browser authentication");
        Console.WriteLine("2. Discover API endpoints");
        Console.WriteLine("3. Quick inventory check (requires token)");
        Console.WriteLine("4. BuyBox competition analysis (requires token)");
        Console.WriteLine("5. Monitor WebSocket (requires token)");
        Console.WriteLine("0. Exit\n");

        Console.Write("Select option: ");
        var option = Console.ReadLine()?.Trim();

        switch (option)
        {
            case "1":
                await runner.RunFullCrawlWithBrowserAuthAsync();
                break;

            case "2":
                await runner.DiscoverEndpointsAsync();
                break;

            case "3":
                Console.Write("Enter Bearer Token: ");
                var token3 = Console.ReadLine()?.Trim();
                Console.Write("Enter Vendor Code: ");
                var vendor3 = Console.ReadLine()?.Trim();
                if (!string.IsNullOrEmpty(token3) && !string.IsNullOrEmpty(vendor3))
                {
                    await runner.QuickInventoryCheckAsync(token3, vendor3);
                }
                break;

            case "4":
                Console.Write("Enter Bearer Token: ");
                var token4 = Console.ReadLine()?.Trim();
                Console.Write("Enter Vendor Code: ");
                var vendor4 = Console.ReadLine()?.Trim();
                if (!string.IsNullOrEmpty(token4) && !string.IsNullOrEmpty(vendor4))
                {
                    await runner.AnalyzeBuyBoxCompetitionAsync(token4, vendor4);
                }
                break;

            case "5":
                Console.Write("Enter Bearer Token: ");
                var token5 = Console.ReadLine()?.Trim();
                Console.Write("Enter Vendor Codes (comma-separated): ");
                var vendors5 = Console.ReadLine()?.Trim()
                    .Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(v => v.Trim())
                    .ToArray();
                if (!string.IsNullOrEmpty(token5) && vendors5?.Length > 0)
                {
                    await runner.MonitorWebSocketAsync(token5, vendors5);
                }
                break;

            case "0":
                return;

            default:
                Console.WriteLine("Invalid option");
                break;
        }
    }
}
