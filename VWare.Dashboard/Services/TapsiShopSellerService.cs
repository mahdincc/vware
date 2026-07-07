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
    /// Service interface for TapsiShop Seller Panel operations
    /// </summary>
    public interface ITapsiShopSellerService
    {
        Task<TapsiShopSellerPanelDto> GetPanelDataAsync(string? vendorId = null, CancellationToken ct = default);
        Task<TapsiShopRefreshResponse> RefreshDataAsync(TapsiShopRefreshRequest request, CancellationToken ct = default);
        Task<bool> IsHealthyAsync(CancellationToken ct = default);

        // Product Management
        Task<List<TapsiShopCategoryDto>> GetCategoriesAsync(CancellationToken ct = default);
        Task<List<TapsiShopBrandDto>> GetBrandsAsync(CancellationToken ct = default);
        Task<List<TapsiShopCatalogProductDto>> SearchCatalogAsync(string query, CancellationToken ct = default);
        Task<TapsiShopAddProductResponse> AddProductAsync(TapsiShopAddProductRequest request, CancellationToken ct = default);
        Task<TapsiShopUpdateProductResponse> UpdateProductAsync(TapsiShopUpdateProductRequest request, CancellationToken ct = default);
        Task<List<TapsiShopProductSummaryDto>> GetProductsAsync(int page = 1, int pageSize = 20, string? search = null, CancellationToken ct = default);
    }

    /// <summary>
    /// Implementation of TapsiShop Seller Service
    /// </summary>
    public class TapsiShopSellerService : ITapsiShopSellerService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly TapsiShopSellerServiceOptions _options;
        private readonly ILogger<TapsiShopSellerService> _logger;

        private TapsiShopSellerPanelDto? _cachedData;
        private DateTimeOffset _lastFetch = DateTimeOffset.MinValue;
        private readonly TimeSpan _cacheExpiry = TimeSpan.FromMinutes(5);

        public TapsiShopSellerService(
            IHttpClientFactory httpClientFactory,
            IOptions<TapsiShopSellerServiceOptions> options,
            ILogger<TapsiShopSellerService> logger)
        {
            _httpClientFactory = httpClientFactory;
            _options = options?.Value ?? new TapsiShopSellerServiceOptions();
            _logger = logger;
        }

        public async Task<TapsiShopSellerPanelDto> GetPanelDataAsync(string? vendorId = null, CancellationToken ct = default)
        {
            if (_cachedData != null && DateTimeOffset.UtcNow - _lastFetch < _cacheExpiry)
            {
                return _cachedData;
            }

            if (!string.IsNullOrEmpty(_options.CrawlerServiceUrl))
            {
                try
                {
                    var data = await FetchLiveDataAsync(vendorId ?? _options.DefaultVendorId, ct);
                    if (data != null)
                    {
                        _cachedData = data;
                        _lastFetch = DateTimeOffset.UtcNow;
                        return data;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to fetch live TapsiShop data, using demo data");
                }
            }

            return GenerateDemoData(vendorId ?? _options.DefaultVendorId);
        }

        public async Task<TapsiShopRefreshResponse> RefreshDataAsync(TapsiShopRefreshRequest request, CancellationToken ct = default)
        {
            var response = new TapsiShopRefreshResponse
            {
                StartedAt = DateTimeOffset.UtcNow
            };

            try
            {
                if (string.IsNullOrEmpty(_options.CrawlerServiceUrl))
                {
                    response.Success = true;
                    response.Message = "Using demo data (Crawler service not configured)";
                    _cachedData = GenerateDemoData(request.VendorId ?? _options.DefaultVendorId);
                    _lastFetch = DateTimeOffset.UtcNow;
                    response.ProductsUpdated = _cachedData.TotalProducts;
                    response.CompletedAt = DateTimeOffset.UtcNow;
                    return response;
                }

                using var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromMinutes(5);

                var refreshUrl = $"{_options.CrawlerServiceUrl.TrimEnd('/')}/api/tapsishop/refresh";
                var content = new StringContent(
                    JsonSerializer.Serialize(request),
                    Encoding.UTF8,
                    "application/json");

                var httpResponse = await client.PostAsync(refreshUrl, content, ct);

                if (httpResponse.IsSuccessStatusCode)
                {
                    var json = await httpResponse.Content.ReadAsStringAsync(ct);
                    var result = JsonSerializer.Deserialize<TapsiShopRefreshResponse>(json,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    if (result != null)
                    {
                        response = result;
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
                _logger.LogError(ex, "Error refreshing TapsiShop seller panel data");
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
                return true;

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

        private async Task<TapsiShopSellerPanelDto?> FetchLiveDataAsync(string vendorId, CancellationToken ct)
        {
            using var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(30);

            var url = $"{_options.CrawlerServiceUrl!.TrimEnd('/')}/api/tapsishop/panel?vendorId={vendorId}";
            var response = await client.GetAsync(url, ct);

            if (!response.IsSuccessStatusCode)
                return null;

            var json = await response.Content.ReadAsStringAsync(ct);
            return JsonSerializer.Deserialize<TapsiShopSellerPanelDto>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }

        #region Product Management

        public async Task<List<TapsiShopCategoryDto>> GetCategoriesAsync(CancellationToken ct = default)
        {
            // Return demo categories for now
            return await Task.FromResult(new List<TapsiShopCategoryDto>
            {
                new TapsiShopCategoryDto { Id = "1080408325998247936", Name = "Digital" },
                new TapsiShopCategoryDto { Id = "1198156353693679616", Name = "Home Appliances" },
                new TapsiShopCategoryDto { Id = "1102871327422808064", Name = "Tools & Auto" },
                new TapsiShopCategoryDto { Id = "1069997993341485056", Name = "Beauty & Health" },
                new TapsiShopCategoryDto { Id = "1119846026073604096", Name = "Sports & Travel" },
                new TapsiShopCategoryDto { Id = "1120621267741835264", Name = "Fashion & Clothing" }
            });
        }

        public async Task<List<TapsiShopBrandDto>> GetBrandsAsync(CancellationToken ct = default)
        {
            // Return demo brands for now
            return await Task.FromResult(new List<TapsiShopBrandDto>
            {
                new TapsiShopBrandDto { Id = "1043847300595580928", Name = "Apple" },
                new TapsiShopBrandDto { Id = "1044231568488398848", Name = "Samsung" },
                new TapsiShopBrandDto { Id = "1044244330060972032", Name = "Xiaomi" },
                new TapsiShopBrandDto { Id = "1046031744215547904", Name = "Honor" },
                new TapsiShopBrandDto { Id = "1046680886029844480", Name = "Sony" },
                new TapsiShopBrandDto { Id = "1046002074778599424", Name = "Nokia" },
                new TapsiShopBrandDto { Id = "1046072976992108544", Name = "Motorola" },
                new TapsiShopBrandDto { Id = "1055043629791313920", Name = "JBL" },
                new TapsiShopBrandDto { Id = "1208698729467060224", Name = "LG" },
                new TapsiShopBrandDto { Id = "1186275690565820416", Name = "Nothing Phone" }
            });
        }

        public async Task<List<TapsiShopCatalogProductDto>> SearchCatalogAsync(string query, CancellationToken ct = default)
        {
            // Return demo search results
            var random = new Random();
            var results = new List<TapsiShopCatalogProductDto>();

            var productTemplates = new[]
            {
                ("Xiaomi Redmi Note 14S 4G 512GB Black", "Xiaomi", 347000000m, 413000000m),
                ("Samsung Galaxy S24 Ultra 256GB", "Samsung", 58000000m, 65000000m),
                ("Apple iPhone 15 Pro Max 512GB", "Apple", 72000000m, 78000000m),
                ("Honor Magic 6 Pro 512GB", "Honor", 42000000m, 48000000m),
                ("Sony WH-1000XM5 Headphones", "Sony", 18000000m, 22000000m)
            };

            var filtered = productTemplates.Where(p =>
                string.IsNullOrEmpty(query) ||
                p.Item1.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                p.Item2.Contains(query, StringComparison.OrdinalIgnoreCase)
            ).ToList();

            foreach (var (name, brand, minPrice, maxPrice) in filtered)
            {
                results.Add(new TapsiShopCatalogProductDto
                {
                    ProductId = $"14279286940{random.Next(10000000, 99999999)}",
                    ProductName = name,
                    ImageUrl = $"https://cdn.tapsi.shop/uploads/202510/{random.Next(1000000000, 1999999999)}.jpg",
                    MinPrice = minPrice,
                    MaxPrice = maxPrice,
                    VendorsCount = random.Next(1, 10),
                    Attributes = new List<TapsiShopProductAttributeDto>
                    {
                        new TapsiShopProductAttributeDto
                        {
                            AttributeId = "color-001",
                            Name = "Color",
                            Value = "Black",
                            ColorCode = "#000000"
                        }
                    }
                });
            }

            return await Task.FromResult(results);
        }

        public async Task<TapsiShopAddProductResponse> AddProductAsync(TapsiShopAddProductRequest request, CancellationToken ct = default)
        {
            var response = new TapsiShopAddProductResponse();

            try
            {
                if (string.IsNullOrEmpty(_options.CrawlerServiceUrl))
                {
                    // Demo mode - simulate successful add
                    response.Success = true;
                    response.NewProductId = $"demo-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
                    response.Message = "Product added successfully (Demo Mode)";
                    _logger.LogInformation("Demo: Added product from source {SourceId}", request.SourceProductId);
                    return response;
                }

                using var client = _httpClientFactory.CreateClient();
                var url = $"{_options.CrawlerServiceUrl.TrimEnd('/')}/api/tapsishop/products/add";
                var content = new StringContent(
                    JsonSerializer.Serialize(request),
                    Encoding.UTF8,
                    "application/json");

                var httpResponse = await client.PostAsync(url, content, ct);

                if (httpResponse.IsSuccessStatusCode)
                {
                    var json = await httpResponse.Content.ReadAsStringAsync(ct);
                    response = JsonSerializer.Deserialize<TapsiShopAddProductResponse>(json,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? response;
                }
                else
                {
                    response.Success = false;
                    response.Message = $"Failed to add product: {httpResponse.StatusCode}";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding product to TapsiShop");
                response.Success = false;
                response.Message = $"Error: {ex.Message}";
                response.Errors.Add(ex.Message);
            }

            return response;
        }

        public async Task<TapsiShopUpdateProductResponse> UpdateProductAsync(TapsiShopUpdateProductRequest request, CancellationToken ct = default)
        {
            var response = new TapsiShopUpdateProductResponse();

            try
            {
                if (string.IsNullOrEmpty(_options.CrawlerServiceUrl))
                {
                    // Demo mode - simulate successful update
                    response.Success = true;
                    response.UpdatedProductIds.Add(request.ProductId);
                    response.Message = "Product updated successfully (Demo Mode)";
                    _logger.LogInformation("Demo: Updated product {ProductId}", request.ProductId);
                    return response;
                }

                using var client = _httpClientFactory.CreateClient();
                var url = $"{_options.CrawlerServiceUrl.TrimEnd('/')}/api/tapsishop/products/update";
                var content = new StringContent(
                    JsonSerializer.Serialize(request),
                    Encoding.UTF8,
                    "application/json");

                var httpResponse = await client.PutAsync(url, content, ct);

                if (httpResponse.IsSuccessStatusCode)
                {
                    var json = await httpResponse.Content.ReadAsStringAsync(ct);
                    response = JsonSerializer.Deserialize<TapsiShopUpdateProductResponse>(json,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? response;
                }
                else
                {
                    response.Success = false;
                    response.Message = $"Failed to update product: {httpResponse.StatusCode}";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating product in TapsiShop");
                response.Success = false;
                response.Message = $"Error: {ex.Message}";
                response.Errors.Add(ex.Message);
            }

            return response;
        }

        public async Task<List<TapsiShopProductSummaryDto>> GetProductsAsync(int page = 1, int pageSize = 20, string? search = null, CancellationToken ct = default)
        {
            // For now return demo products from cached data
            var data = await GetPanelDataAsync(null, ct);
            var products = data.TopProducts.Concat(data.RunningOutAlerts).ToList();

            if (!string.IsNullOrEmpty(search))
            {
                products = products.Where(p =>
                    p.ProductName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    p.Sku.Contains(search, StringComparison.OrdinalIgnoreCase)
                ).ToList();
            }

            return products.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        }

        #endregion

        private TapsiShopSellerPanelDto GenerateDemoData(string vendorId)
        {
            var random = new Random();

            var dto = new TapsiShopSellerPanelDto
            {
                VendorId = vendorId,
                VendorName = "VWare Electronics",
                VendorStatus = "Active",
                Email = "info@vware.ir",
                Phone = "09XXXXXXXXX",

                // Inventory KPIs
                TotalProducts = 819,
                ActiveProducts = 750,
                DraftProducts = 69,
                InStockProducts = 680,
                OutOfStockProducts = 70,
                RunningOutProducts = 45,
                OriginalProducts = 790,

                // Financial KPIs
                TotalInventoryValue = 3250000000m,
                AverageProductPrice = 3970000m,
                TotalDiscountValue = 125000000m,
                HighDiscountProducts = 28,

                // Sales KPIs
                TodaySales = 89000000m,
                WeekSales = 625000000m,
                MonthSales = 2450000000m,
                TodayOrders = 32,
                WeekOrders = 215,
                MonthOrders = 890,
                GrowthPercent = 12.5m,
                GrowthDirection = "up",

                // Order KPIs
                PendingOrders = 18,
                ProcessingOrders = 35,
                ShippedOrders = 42,
                DeliveredOrders = 12500,
                CancelledOrders = 28,

                // API Tokens
                TotalApiTokens = 13,
                ActiveApiTokens = 8,
                ExpiredApiTokens = 5,

                // Metadata
                LastSyncUtc = DateTimeOffset.UtcNow.AddMinutes(-random.Next(5, 30)),
                NextScheduledSync = DateTimeOffset.UtcNow.AddMinutes(30),
                SyncErrorCount = 0,
                IsLive = false,
                Notes = "Demo data - Connect crawler service for live data"
            };

            // Generate alerts
            dto.Alerts = new List<TapsiShopAlertDto>
            {
                new TapsiShopAlertDto
                {
                    Type = "Warning",
                    Title = "Running Out Alert",
                    Message = "45 products have low stock levels",
                    CreatedAt = DateTimeOffset.UtcNow.AddHours(-3)
                },
                new TapsiShopAlertDto
                {
                    Type = "Info",
                    Title = "API Token Expiring",
                    Message = "2 API tokens will expire in the next 7 days",
                    CreatedAt = DateTimeOffset.UtcNow.AddHours(-6)
                },
                new TapsiShopAlertDto
                {
                    Type = "Success",
                    Title = "Sales Growth",
                    Message = "Sales increased by 12.5% compared to last week",
                    CreatedAt = DateTimeOffset.UtcNow.AddDays(-1)
                }
            };

            // Generate top products
            var productNames = new[]
            {
                "Samsung Galaxy S24 Ultra 256GB",
                "Apple iPhone 15 Pro Max 512GB",
                "Apple MacBook Air M3 13\"",
                "Sony PlayStation 5 Digital",
                "Apple AirPods Pro 2nd Gen",
                "Samsung Galaxy Watch 6 Classic",
                "Apple iPad Pro 11\" M2",
                "Xiaomi 14 Pro 512GB"
            };

            var brands = new[] { "Samsung", "Apple", "Sony", "Xiaomi", "LG", "Huawei" };

            dto.TopProducts = Enumerable.Range(0, 5).Select(i => new TapsiShopProductSummaryDto
            {
                ProductId = $"131524470043543{i}616",
                ProductName = productNames[i % productNames.Length],
                Sku = $"SKU-{random.Next(100000, 999999)}",
                BrandName = brands[i % brands.Length],
                CategoryName = "Mobile Phones",
                Price = (random.Next(20, 90) * 1000000m),
                OriginalPrice = (random.Next(22, 95) * 1000000m),
                DiscountPercent = random.Next(0, 15),
                Stock = random.Next(10, 100),
                IsPublished = true,
                IsRunningOut = false,
                SalesCount = random.Next(50, 200)
            }).ToList();

            dto.RunningOutAlerts = Enumerable.Range(0, 5).Select(i => new TapsiShopProductSummaryDto
            {
                ProductId = $"131524470043544{i}616",
                ProductName = productNames[(i + 3) % productNames.Length],
                Sku = $"SKU-{random.Next(100000, 999999)}",
                BrandName = brands[(i + 2) % brands.Length],
                CategoryName = "Electronics",
                Price = (random.Next(15, 60) * 1000000m),
                Stock = random.Next(1, 5),
                IsPublished = true,
                IsRunningOut = true
            }).ToList();

            // Generate sales trend
            dto.SalesTrend = Enumerable.Range(0, 7).Select(i =>
            {
                var date = DateTimeOffset.UtcNow.AddDays(-6 + i);
                return new TapsiShopSalesPointDto
                {
                    Date = date,
                    SalesAmount = random.Next(70, 120) * 1000000m,
                    OrderCount = random.Next(25, 50),
                    Label = date.ToString("MM/dd", System.Globalization.CultureInfo.InvariantCulture)
                };
            }).ToList();

            // Generate category distribution
            var categories = new[] { "Mobile Phones", "Laptops", "Tablets", "Accessories", "Wearables", "Gaming" };
            var totalProducts = dto.TotalProducts;
            var remaining = totalProducts;

            dto.CategoryDistribution = categories.Select((cat, i) =>
            {
                var count = i == categories.Length - 1 ? remaining : random.Next(50, remaining / (categories.Length - i));
                remaining -= count;
                return new TapsiShopCategoryDistributionDto
                {
                    CategoryId = $"cat-{i + 1}",
                    CategoryName = cat,
                    ProductCount = count,
                    Percentage = Math.Round((decimal)count / totalProducts * 100, 1)
                };
            }).ToList();

            return dto;
        }
    }

    /// <summary>
    /// Options for TapsiShop Seller Service
    /// </summary>
    public class TapsiShopSellerServiceOptions
    {
        public const string SectionName = "TapsiShopSeller";

        public string? CrawlerServiceUrl { get; set; }
        public string DefaultVendorId { get; set; } = "vware";
        public string? BearerToken { get; set; }
        public bool DemoMode { get; set; } = true;
        public int CacheDurationMinutes { get; set; } = 5;
    }
}
