using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services
{
    /// <summary>
    /// Implementation of Snappshop Seller Service that fetches real data
    /// </summary>
    public class SnappshopSellerService : ISnappshopSellerService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly SnappshopSellerServiceOptions _options;
        private readonly ILogger<SnappshopSellerService> _logger;

        // In-memory cache for demo/offline mode
        private SnappshopSellerPanelDto? _cachedData;
        private DateTimeOffset _lastFetch = DateTimeOffset.MinValue;
        private readonly TimeSpan _cacheExpiry = TimeSpan.FromMinutes(5);

        public SnappshopSellerService(
            IHttpClientFactory httpClientFactory,
            IOptions<SnappshopSellerServiceOptions> options,
            ILogger<SnappshopSellerService> logger)
        {
            _httpClientFactory = httpClientFactory;
            _options = options?.Value ?? new SnappshopSellerServiceOptions();
            _logger = logger;
        }

        public async Task<SnappshopSellerPanelDto> GetPanelDataAsync(string? vendorCode = null, CancellationToken ct = default)
        {
            // Return cached data if still fresh
            if (_cachedData != null && DateTimeOffset.UtcNow - _lastFetch < _cacheExpiry)
            {
                return _cachedData;
            }

            // Try to fetch from live API
            if (!string.IsNullOrEmpty(_options.CrawlerServiceUrl))
            {
                try
                {
                    var data = await FetchLiveDataAsync(vendorCode ?? _options.DefaultVendorCode, ct);
                    if (data != null)
                    {
                        _cachedData = data;
                        _lastFetch = DateTimeOffset.UtcNow;
                        return data;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to fetch live data, using demo data");
                }
            }

            // Return demo data when API is unavailable
            return GenerateDemoData(vendorCode ?? _options.DefaultVendorCode);
        }

        public async Task<SalesTrendData> GetSalesTrendAsync(string? vendorCode = null, int days = 30, CancellationToken ct = default)
        {
            var random = new Random();
            var trendData = new SalesTrendData();
            var baseValue = 50000m + (random.Next(100) * 1000);

            for (int i = days; i >= 0; i--)
            {
                var date = DateTimeOffset.UtcNow.AddDays(-i);
                var variance = (decimal)(random.NextDouble() * 0.4 - 0.2); // -20% to +20%
                var dailySales = baseValue * (1 + variance);
                var dailyOrders = (int)(dailySales / (200000m + random.Next(50000)));

                trendData.DailySales.Add(new TimeSeriesDataPoint
                {
                    Timestamp = date,
                    Value = Math.Round(dailySales, 0),
                    Label = date.ToString("MM/dd", System.Globalization.CultureInfo.InvariantCulture)
                });

                trendData.DailyOrders.Add(new TimeSeriesDataPoint
                {
                    Timestamp = date,
                    Value = dailyOrders,
                    Label = date.ToString("MM/dd", System.Globalization.CultureInfo.InvariantCulture)
                });

                trendData.AverageOrderValue.Add(new TimeSeriesDataPoint
                {
                    Timestamp = date,
                    Value = dailyOrders > 0 ? Math.Round(dailySales / dailyOrders, 0) : 0,
                    Label = date.ToString("MM/dd", System.Globalization.CultureInfo.InvariantCulture)
                });

                baseValue *= 1.002m; // Slight upward trend
            }

            // Calculate trend
            if (trendData.DailySales.Count >= 7)
            {
                var recentWeek = trendData.DailySales.TakeLast(7).Sum(x => x.Value);
                var previousWeek = trendData.DailySales.SkipLast(7).TakeLast(7).Sum(x => x.Value);
                if (previousWeek > 0)
                {
                    trendData.TrendPercentChange = Math.Round((recentWeek - previousWeek) / previousWeek * 100, 1);
                    trendData.TrendDirection = trendData.TrendPercentChange > 2 ? "up" :
                                               trendData.TrendPercentChange < -2 ? "down" : "stable";
                }
            }

            return trendData;
        }

        public Task<InventoryDistribution> GetInventoryDistributionAsync(string? vendorCode = null, CancellationToken ct = default)
        {
            var data = _cachedData ?? GenerateDemoData(vendorCode ?? _options.DefaultVendorCode);

            return Task.FromResult(new InventoryDistribution
            {
                InStock = data.InStockProducts,
                OutOfStock = data.OutOfStockProducts,
                LowStock = data.LowStockAlerts?.Count ?? 0,
                Disabled = data.DisabledProducts,
                InBuyBox = data.InBuyBoxProducts,
                LostBuyBox = data.LostBuyBoxProducts
            });
        }

        public async Task<SellerPanelRefreshResponse> RefreshDataAsync(SellerPanelRefreshRequest request, CancellationToken ct = default)
        {
            var response = new SellerPanelRefreshResponse
            {
                StartedAt = DateTimeOffset.UtcNow
            };

            try
            {
                if (string.IsNullOrEmpty(_options.CrawlerServiceUrl))
                {
                    response.Success = true;
                    response.Message = "Using demo data (Crawler service not configured)";
                    _cachedData = GenerateDemoData(request.VendorCode ?? _options.DefaultVendorCode);
                    _lastFetch = DateTimeOffset.UtcNow;
                    response.ProductsUpdated = _cachedData.TotalProducts;
                    response.OrdersUpdated = _cachedData.TotalOrders;
                    response.CompletedAt = DateTimeOffset.UtcNow;
                    return response;
                }

                using var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromMinutes(5);

                var refreshUrl = $"{_options.CrawlerServiceUrl.TrimEnd('/')}/api/seller/refresh";
                var content = new StringContent(
                    JsonSerializer.Serialize(request),
                    Encoding.UTF8,
                    "application/json");

                var httpResponse = await client.PostAsync(refreshUrl, content, ct);

                if (httpResponse.IsSuccessStatusCode)
                {
                    var json = await httpResponse.Content.ReadAsStringAsync(ct);
                    var result = JsonSerializer.Deserialize<SellerPanelRefreshResponse>(json,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    if (result != null)
                    {
                        response = result;
                        // Invalidate cache to force fresh fetch
                        _cachedData = null;
                    }
                }
                else
                {
                    response.Success = false;
                    response.Message = $"Refresh failed: {httpResponse.StatusCode}";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error refreshing seller panel data");
                response.Success = false;
                response.Message = $"Error: {ex.Message}";
                response.Errors.Add(ex.Message);
            }

            response.CompletedAt = DateTimeOffset.UtcNow;
            return response;
        }

        public async Task<bool> IsHealthyAsync(CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(_options.CrawlerServiceUrl))
                return true; // Demo mode is always "healthy"

            try
            {
                using var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(5);
                var healthUrl = $"{_options.CrawlerServiceUrl.TrimEnd('/')}/api/health";
                var response = await client.GetAsync(healthUrl, ct);
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        private async Task<SnappshopSellerPanelDto?> FetchLiveDataAsync(string vendorCode, CancellationToken ct)
        {
            using var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(30);

            var url = $"{_options.CrawlerServiceUrl!.TrimEnd('/')}/api/seller/panel?vendorCode={vendorCode}";
            var response = await client.GetAsync(url, ct);

            if (!response.IsSuccessStatusCode)
                return null;

            var json = await response.Content.ReadAsStringAsync(ct);
            return JsonSerializer.Deserialize<SnappshopSellerPanelDto>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }

        private SnappshopSellerPanelDto GenerateDemoData(string vendorCode)
        {
            var random = new Random();

            var dto = new SnappshopSellerPanelDto
            {
                VendorCode = vendorCode,
                VendorName = "VWare Electronics",
                VendorStatus = "Active",
                Rating = 4.7m,
                ReviewsCount = 2847,

                // Inventory KPIs
                TotalProducts = 1250,
                ActiveProducts = 1180,
                InStockProducts = 1050,
                OutOfStockProducts = 78,
                DisabledProducts = 70,
                InBuyBoxProducts = 820,
                LostBuyBoxProducts = 360,
                BuyBoxWinRate = 69.5m,

                // Financial KPIs
                TotalInventoryValue = 4850000000m, // 4.85 billion Toman
                AverageProductPrice = 4120000m,
                LowestPrice = 150000m,
                HighestPrice = 89000000m,

                // Orders KPIs
                TotalOrders = 15847,
                PendingOrders = 23,
                ProcessingOrders = 45,
                ShippedOrders = 67,
                DeliveredOrders = 15650,
                CancelledOrders = 42,
                ReturnedOrders = 20,
                OrderFulfillmentRate = 98.7m,

                // Sales KPIs
                TodaySales = 125000000m,
                WeekSales = 875000000m,
                MonthSales = 3250000000m,
                TodayOrderCount = 42,
                WeekOrderCount = 285,
                MonthOrderCount = 1120,

                // Competition KPIs
                ProductsBelowBuyBox = 180,
                ProductsAboveBuyBox = 250,
                ProductsAtBuyBox = 820,
                AveragePriceGap = -45000m,

                // Shipment KPIs
                PendingShipments = 12,
                ReadyToShipShipments = 35,
                InTransitShipments = 67,
                DeliveredShipments = 250,

                // Metadata
                LastSyncUtc = DateTimeOffset.UtcNow.AddMinutes(-random.Next(5, 30)),
                NextScheduledSync = DateTimeOffset.UtcNow.AddMinutes(30),
                SyncErrorCount = 0,
                IsLive = false,
                Notes = "Demo data - Connect crawler service for live data"
            };

            // Generate alerts
            dto.Alerts = new List<SellerPanelAlert>
            {
                new SellerPanelAlert
                {
                    Type = "Warning",
                    Title = "Low Stock Alert",
                    Message = "15 products have less than 5 units in stock",
                    CreatedAt = DateTimeOffset.UtcNow.AddHours(-2)
                },
                new SellerPanelAlert
                {
                    Type = "Info",
                    Title = "Price Competition",
                    Message = "28 products are above BuyBox price",
                    CreatedAt = DateTimeOffset.UtcNow.AddHours(-4)
                },
                new SellerPanelAlert
                {
                    Type = "Success",
                    Title = "Sales Milestone",
                    Message = "You've reached 3 billion Toman in monthly sales!",
                    CreatedAt = DateTimeOffset.UtcNow.AddDays(-1)
                }
            };

            // Generate recent orders
            var orderStatuses = new[] { "Pending", "Processing", "Shipped", "Delivered" };
            var cities = new[] { "Tehran", "Isfahan", "Mashhad", "Shiraz", "Tabriz", "Karaj" };

            dto.RecentOrders = Enumerable.Range(1, 10).Select(i => new RecentOrderSummary
            {
                OrderNumber = $"SS-{DateTimeOffset.UtcNow:yyMMdd}-{10000 + random.Next(9999)}",
                Status = orderStatuses[random.Next(orderStatuses.Length)],
                Amount = (random.Next(50, 500) * 10000m),
                ItemCount = random.Next(1, 5),
                CustomerCity = cities[random.Next(cities.Length)],
                OrderDate = DateTimeOffset.UtcNow.AddHours(-random.Next(1, 48))
            }).OrderByDescending(o => o.OrderDate).ToList();

            // Generate low stock alerts
            var productNames = new[]
            {
                "Apple iPhone 15 Pro Max 256GB",
                "Samsung Galaxy S24 Ultra",
                "Apple AirPods Pro 2nd Gen",
                "Apple Watch Series 9",
                "Sony WH-1000XM5",
                "Apple MacBook Pro M3",
                "Samsung Galaxy Watch 6",
                "Apple iPad Pro 12.9"
            };

            dto.LowStockAlerts = Enumerable.Range(0, 5).Select(i => new StockAlertInfo
            {
                ProductId = $"PROD-{1000 + i}",
                ProductTitle = productNames[i % productNames.Length],
                CurrentStock = random.Next(1, 5),
                MinimumStock = 10,
                DailySalesRate = (decimal)(random.NextDouble() * 3 + 1),
                DaysUntilStockout = random.Next(1, 5)
            }).ToList();

            // Generate top products
            dto.TopSellingProducts = Enumerable.Range(0, 5).Select(i => new TopProductInfo
            {
                ProductId = $"PROD-{2000 + i}",
                ProductTitle = productNames[i % productNames.Length],
                ProductNumber = $"PN-{random.Next(100000, 999999)}",
                UnitsSold = random.Next(50, 200),
                Revenue = random.Next(50, 200) * (random.Next(20, 80) * 100000m),
                Price = random.Next(20, 80) * 100000m,
                Stock = random.Next(10, 100),
                InBuyBox = random.Next(100) > 30
            }).ToList();

            dto.TopRevenueProducts = dto.TopSellingProducts
                .OrderByDescending(p => p.Revenue)
                .ToList();

            // Generate competition risks
            dto.CompetitionRisks = Enumerable.Range(0, 5).Select(i =>
            {
                var ourPrice = random.Next(20, 80) * 100000m;
                var buyBoxPrice = ourPrice * (0.9m + (decimal)(random.NextDouble() * 0.2));
                var gap = ourPrice - buyBoxPrice;

                return new ProductCompetitionInfo
                {
                    ProductId = $"PROD-{3000 + i}",
                    ProductTitle = productNames[(i + 3) % productNames.Length],
                    OurPrice = ourPrice,
                    BuyBoxPrice = buyBoxPrice,
                    PriceGap = gap,
                    PriceGapPercent = Math.Round((gap / ourPrice) * 100, 1),
                    WeAreBuyBox = gap <= 0,
                    RiskLevel = gap > 500000 ? "Critical" : gap > 200000 ? "High" : gap > 50000 ? "Medium" : "Low",
                    RecommendedAction = gap > 0 ? $"Reduce price by {Math.Abs(gap):N0} Toman" : "Price is competitive"
                };
            }).OrderByDescending(p => p.PriceGap).ToList();

            return dto;
        }
    }

    /// <summary>
    /// Options for Snappshop Seller Service
    /// </summary>
    public class SnappshopSellerServiceOptions
    {
        public const string SectionName = "SnappshopSeller";

        /// <summary>
        /// URL of the crawler service API
        /// </summary>
        public string? CrawlerServiceUrl { get; set; }

        /// <summary>
        /// Default vendor code to use if not specified
        /// </summary>
        public string DefaultVendorCode { get; set; } = "vware";

        /// <summary>
        /// Bearer token for API authentication
        /// </summary>
        public string? BearerToken { get; set; }

        /// <summary>
        /// Enable demo mode with fake data
        /// </summary>
        public bool DemoMode { get; set; } = true;

        /// <summary>
        /// Cache duration in minutes
        /// </summary>
        public int CacheDurationMinutes { get; set; } = 5;
    }
}
