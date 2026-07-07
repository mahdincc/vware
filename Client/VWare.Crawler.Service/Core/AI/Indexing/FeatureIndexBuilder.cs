using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using HtmlAgilityPack;

namespace VWare.Crawler.Service.Core.AI.Indexing
{
    /// <summary>
    /// Builds a feature index by crawling product pages and extracting features.
    /// </summary>
    public class FeatureIndexBuilder
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<FeatureIndexBuilder> _logger;

        // Rate limiting
        private readonly SemaphoreSlim _rateLimiter = new(5); // Max 5 concurrent requests
        private const int DelayBetweenRequestsMs = 200;

        public FeatureIndexBuilder(
            HttpClient httpClient,
            ILogger<FeatureIndexBuilder> logger)
        {
            _httpClient = httpClient;
            _logger = logger;
        }

        public async Task<SupplierProductIndexCollection> BuildIndexAsync(
            string shop,
            IReadOnlyList<string> productUrls,
            string? outputPath = null,
            int? maxProducts = null,
            CancellationToken cancellationToken = default)
        {
            var collection = new SupplierProductIndexCollection
            {
                Shop = shop,
                TotalUrls = productUrls.Count
            };

            var urlsToProcess = maxProducts.HasValue
                ? productUrls.Take(maxProducts.Value).ToList()
                : productUrls.ToList();

            _logger.LogInformation("Building index for {Shop}: {Count} URLs to process", shop, urlsToProcess.Count);

            var results = new ConcurrentBag<SupplierProductIndex>();
            var failedCount = 0;
            var processedCount = 0;

            // Process in batches for better progress reporting
            var batchSize = 50;
            var batches = urlsToProcess
                .Select((url, index) => new { url, index })
                .GroupBy(x => x.index / batchSize)
                .ToList();

            foreach (var batch in batches)
            {
                if (cancellationToken.IsCancellationRequested)
                    break;

                var tasks = batch.Select(async item =>
                {
                    await _rateLimiter.WaitAsync(cancellationToken);
                    try
                    {
                        var product = await ExtractProductAsync(shop, item.url, cancellationToken);
                        if (product != null)
                        {
                            results.Add(product);
                        }
                        else
                        {
                            Interlocked.Increment(ref failedCount);
                        }
                    }
                    finally
                    {
                        _rateLimiter.Release();
                        await Task.Delay(DelayBetweenRequestsMs, cancellationToken);
                    }

                    var current = Interlocked.Increment(ref processedCount);
                    if (current % 100 == 0)
                    {
                        _logger.LogInformation("Progress: {Current}/{Total} ({Percent:F1}%)",
                            current, urlsToProcess.Count, (double)current / urlsToProcess.Count * 100);
                    }
                });

                await Task.WhenAll(tasks);
            }

            collection.Products = results.ToList();
            collection.IndexedCount = results.Count;
            collection.FailedCount = failedCount;

            _logger.LogInformation("Index built for {Shop}: {Indexed} indexed, {Failed} failed",
                shop, collection.IndexedCount, collection.FailedCount);

            // Save to file if path provided
            if (!string.IsNullOrEmpty(outputPath))
            {
                await SaveIndexAsync(collection, outputPath);
            }

            return collection;
        }

        private async Task<SupplierProductIndex?> ExtractProductAsync(
            string shop,
            string url,
            CancellationToken cancellationToken)
        {
            try
            {
                var response = await _httpClient.GetAsync(url, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogDebug("HTTP {Status} for {Url}", response.StatusCode, url);
                    return null;
                }

                var html = await response.Content.ReadAsStringAsync(cancellationToken);
                var doc = new HtmlDocument();
                doc.LoadHtml(html);

                // Extract title
                var title = ExtractTitle(doc, shop);
                if (string.IsNullOrWhiteSpace(title))
                {
                    _logger.LogDebug("No title found for {Url}", url);
                    return null;
                }

                // Extract price
                var price = ExtractPrice(doc, shop);

                // Extract stock status
                var inStock = ExtractStockStatus(doc, shop);

                // Extract category from URL (shop-specific) - this is more reliable
                var categoryFromUrl = ExtractCategoryFromUrl(url, shop) ?? "Mobile";

                // Extract category-specific features
                var features = CategoryFeatureExtractor.Extract(title, categoryFromUrl);

                return new SupplierProductIndex
                {
                    Url = url,
                    Title = title,
                    Shop = shop,
                    Category = features.Category,

                    // Common features
                    Brand = features.Brand,
                    Model = features.Model,
                    Color = features.Color,

                    // Mobile/Tablet specific
                    RamGb = features.RamGb,
                    StorageGb = features.StorageGb,
                    Network = features.Network,
                    Variant = features.Variant,

                    // Accessory specific
                    CompatibleBrand = features.CompatibleBrand,
                    CompatibleModel = features.CompatibleModel,
                    PackCount = features.PackCount,
                    Material = features.Material,

                    // Audio specific
                    AudioType = features.AudioType,
                    Connectivity = features.Connectivity,

                    // Watch specific
                    SizeMm = features.SizeMm,

                    // PowerBank specific
                    CapacityMah = features.CapacityMah,

                    // Charger/Cable specific
                    Wattage = features.Wattage,
                    PortType = features.PortType,
                    CableLength = features.CableLength,

                    // Laptop specific
                    Cpu = features.Cpu,
                    Gpu = features.Gpu,
                    ScreenSize = features.ScreenSize,

                    // Metadata
                    Price = price,
                    InStock = inStock,
                    ExtractionConfidence = features.ExtractionConfidence
                };
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Failed to extract product from {Url}", url);
                return null;
            }
        }

        private string? ExtractTitle(HtmlDocument doc, string shop)
        {
            // Try common product title selectors
            var selectors = new[]
            {
                "//h1[@class='product-title']",
                "//h1[contains(@class, 'product')]",
                "//h1[contains(@class, 'title')]",
                "//div[contains(@class, 'product-title')]//h1",
                "//meta[@property='og:title']/@content",
                "//title",
                "//h1"
            };

            foreach (var selector in selectors)
            {
                var node = doc.DocumentNode.SelectSingleNode(selector);
                if (node != null)
                {
                    var text = selector.Contains("@content")
                        ? node.GetAttributeValue("content", null)
                        : node.InnerText;

                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        return CleanText(text);
                    }
                }
            }

            return null;
        }

        private decimal? ExtractPrice(HtmlDocument doc, string shop)
        {
            var selectors = new[]
            {
                "//span[contains(@class, 'price')]",
                "//div[contains(@class, 'price')]",
                "//meta[@property='product:price:amount']/@content",
                "//*[@itemprop='price']/@content",
                "//*[@data-price]/@data-price"
            };

            foreach (var selector in selectors)
            {
                var node = doc.DocumentNode.SelectSingleNode(selector);
                if (node != null)
                {
                    var text = selector.Contains("@")
                        ? node.GetAttributeValue(selector.Split('@').Last().TrimEnd(']'), null)
                        : node.InnerText;

                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        // Extract numeric value
                        var numericText = Regex.Replace(text, @"[^\d]", "");
                        if (decimal.TryParse(numericText, out var price) && price > 0)
                        {
                            return price;
                        }
                    }
                }
            }

            return null;
        }

        private bool ExtractStockStatus(HtmlDocument doc, string shop)
        {
            // Check for out of stock indicators
            var outOfStockPatterns = new[]
            {
                "ناموجود",
                "out of stock",
                "unavailable",
                "اتمام موجودی"
            };

            var bodyText = doc.DocumentNode.InnerText.ToLowerInvariant();
            foreach (var pattern in outOfStockPatterns)
            {
                if (bodyText.Contains(pattern.ToLowerInvariant()))
                {
                    return false;
                }
            }

            // Check add to cart button exists
            var addToCartSelectors = new[]
            {
                "//*[contains(@class, 'add-to-cart')]",
                "//*[contains(@class, 'add-to-basket')]",
                "//button[contains(text(), 'افزودن')]",
                "//button[contains(text(), 'خرید')]"
            };

            foreach (var selector in addToCartSelectors)
            {
                if (doc.DocumentNode.SelectSingleNode(selector) != null)
                {
                    return true;
                }
            }

            return true; // Default to in stock
        }

        /// <summary>
        /// Extracts product category from URL based on shop-specific patterns.
        /// </summary>
        private string? ExtractCategoryFromUrl(string url, string shop)
        {
            // Farnaa URL pattern: https://farnaa.com/product/{id}/{category}/{slug}
            if (shop.Equals("Farnaa", StringComparison.OrdinalIgnoreCase))
            {
                var match = Regex.Match(url, @"farnaa\.com/product/\d+/([^/]+)/", RegexOptions.IgnoreCase);
                if (match.Success)
                {
                    var category = match.Groups[1].Value.ToLowerInvariant();
                    return NormalizeFarnaaCategory(category);
                }
            }

            // Mobile140 URL pattern: https://mobile140.com/p/{slug}
            // Category usually in slug or need to be extracted from page

            // TechnoLife URL pattern: https://technolife.ir/product/{slug}
            // Category in breadcrumbs

            return null;
        }

        /// <summary>
        /// Normalizes Farnaa URL category slugs to standard category names.
        /// </summary>
        private string NormalizeFarnaaCategory(string urlCategory)
        {
            return urlCategory switch
            {
                "mobile" => "Mobile",
                "tablet" => "Tablet",
                "glass" => "Glass",  // Screen protector
                "case" => "Case",    // Phone case
                "cover" => "Cover",
                "headphone" => "Headphone",
                "earphone" => "Earphone",
                "charger" => "Charger",
                "cable" => "Cable",
                "powerbank" => "PowerBank",
                "watch" => "Smartwatch",
                "smartwatch" => "Smartwatch",
                "speaker" => "Speaker",
                "memory" => "Memory",
                "storage" => "Storage",
                "laptop" => "Laptop",
                "accessory" => "Accessory",
                "accessories" => "Accessory",
                _ => urlCategory.Length > 0
                    ? char.ToUpperInvariant(urlCategory[0]) + urlCategory.Substring(1)
                    : "Unknown"
            };
        }

        private string CleanText(string text)
        {
            return Regex.Replace(text.Trim(), @"\s+", " ");
        }

        public async Task SaveIndexAsync(SupplierProductIndexCollection collection, string outputPath)
        {
            var directory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };

            var json = JsonSerializer.Serialize(collection, options);
            await File.WriteAllTextAsync(outputPath, json);

            _logger.LogInformation("Index saved to: {Path}", outputPath);
        }

        public async Task<SupplierProductIndexCollection?> LoadIndexAsync(string inputPath)
        {
            if (!File.Exists(inputPath))
            {
                _logger.LogWarning("Index file not found: {Path}", inputPath);
                return null;
            }

            var json = await File.ReadAllTextAsync(inputPath);
            var collection = JsonSerializer.Deserialize<SupplierProductIndexCollection>(json);

            if (collection != null)
            {
                collection.BuildIndexes();
                _logger.LogInformation("Index loaded from {Path}: {Count} products", inputPath, collection.Products.Count);
            }

            return collection;
        }
    }
}
