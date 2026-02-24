using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;
using Microsoft.Extensions.Logging;

namespace VWare.Crawler.Service.Core.AI.Indexing
{
    /// <summary>
    /// Crawls supplier sitemaps to discover all product URLs.
    /// </summary>
    public class SitemapCrawler
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<SitemapCrawler> _logger;

        // Shop-specific sitemap configurations
        private static readonly Dictionary<string, SitemapConfig> ShopConfigs = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Farnaa"] = new SitemapConfig
            {
                BaseUrl = "https://farnaa.com",
                SitemapUrls = new[] { "https://farnaa.com/sitemap.xml" },
                ProductUrlPattern = @"farnaa\.com/product/\d+",
                Category = "Mobile"
            },
            ["Mobile140"] = new SitemapConfig
            {
                BaseUrl = "https://mobile140.com",
                SitemapUrls = new[] { "https://mobile140.com/sitemap.xml" },
                ProductUrlPattern = @"mobile140\.com/p/",
                Category = "Mobile"
            },
            ["TechnoLife"] = new SitemapConfig
            {
                BaseUrl = "https://technolife.ir",
                SitemapUrls = new[] { "https://technolife.ir/sitemap.xml" },
                ProductUrlPattern = @"technolife\.ir/product/",
                Category = "Mobile"
            },
            ["GooshiOnline"] = new SitemapConfig
            {
                BaseUrl = "https://gooshionline.com",
                SitemapUrls = new[] { "https://gooshionline.com/sitemap.xml" },
                ProductUrlPattern = @"gooshionline\.com/product/",
                Category = "Mobile"
            },
            ["Kalamik"] = new SitemapConfig
            {
                BaseUrl = "https://kalamik.com",
                SitemapUrls = new[] { "https://kalamik.com/sitemap.xml" },
                ProductUrlPattern = @"kalamik\.com/product/",
                Category = "Mobile"
            },
            ["Lipak"] = new SitemapConfig
            {
                BaseUrl = "https://lipak.com",
                SitemapUrls = new[] { "https://lipak.com/sitemap.xml" },
                ProductUrlPattern = @"lipak\.com/product/",
                Category = "Mobile"
            },
            ["Moboniaz"] = new SitemapConfig
            {
                BaseUrl = "https://moboniaz.com",
                SitemapUrls = new[] { "https://moboniaz.com/sitemap_index.xml" },
                ProductUrlPattern = @"moboniaz\.com/product/[^/]+/?$",
                Category = "Mobile"
            }
        };

        public SitemapCrawler(HttpClient httpClient, ILogger<SitemapCrawler> logger)
        {
            _httpClient = httpClient;
            _logger = logger;
        }

        public static IEnumerable<string> GetSupportedShops() => ShopConfigs.Keys;

        public async Task<SitemapResult> CrawlSitemapAsync(string shop)
        {
            var result = new SitemapResult { Shop = shop };

            if (!ShopConfigs.TryGetValue(shop, out var config))
            {
                result.Error = $"Unknown shop: {shop}. Supported: {string.Join(", ", ShopConfigs.Keys)}";
                return result;
            }

            _logger.LogInformation("Crawling sitemap for {Shop}...", shop);

            var allUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var productUrls = new List<string>();

            foreach (var sitemapUrl in config.SitemapUrls)
            {
                try
                {
                    await CrawlSitemapUrlAsync(sitemapUrl, config, allUrls, productUrls);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to crawl sitemap: {Url}", sitemapUrl);
                    result.Warnings.Add($"Failed to crawl {sitemapUrl}: {ex.Message}");
                }
            }

            result.TotalUrls = allUrls.Count;
            result.ProductUrls = productUrls;
            result.Success = productUrls.Count > 0;

            _logger.LogInformation("Found {ProductCount} product URLs out of {TotalCount} total URLs for {Shop}",
                productUrls.Count, allUrls.Count, shop);

            return result;
        }

        private async Task CrawlSitemapUrlAsync(
            string sitemapUrl,
            SitemapConfig config,
            HashSet<string> allUrls,
            List<string> productUrls)
        {
            _logger.LogDebug("Fetching sitemap: {Url}", sitemapUrl);

            var response = await _httpClient.GetAsync(sitemapUrl);
            response.EnsureSuccessStatusCode();

            var content = await response.Content.ReadAsStringAsync();

            // Check if it's a sitemap index (contains other sitemaps)
            if (content.Contains("<sitemapindex", StringComparison.OrdinalIgnoreCase))
            {
                await ProcessSitemapIndexAsync(content, config, allUrls, productUrls);
            }
            else
            {
                ProcessSitemap(content, config, allUrls, productUrls);
            }
        }

        private async Task ProcessSitemapIndexAsync(
            string content,
            SitemapConfig config,
            HashSet<string> allUrls,
            List<string> productUrls)
        {
            try
            {
                var doc = XDocument.Parse(content);
                var ns = doc.Root?.GetDefaultNamespace() ?? XNamespace.None;

                var sitemapUrls = doc.Descendants(ns + "sitemap")
                    .Select(s => s.Element(ns + "loc")?.Value)
                    .Where(u => !string.IsNullOrEmpty(u))
                    .ToList();

                _logger.LogInformation("Found {Count} child sitemaps in index", sitemapUrls.Count);

                foreach (var childUrl in sitemapUrls)
                {
                    if (string.IsNullOrEmpty(childUrl)) continue;

                    // Only crawl product-related sitemaps
                    if (childUrl.Contains("product", StringComparison.OrdinalIgnoreCase) ||
                        childUrl.Contains("mobile", StringComparison.OrdinalIgnoreCase) ||
                        !childUrl.Contains("blog", StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            await CrawlSitemapUrlAsync(childUrl, config, allUrls, productUrls);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "Failed to crawl child sitemap: {Url}", childUrl);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to parse sitemap index XML");
            }
        }

        private void ProcessSitemap(
            string content,
            SitemapConfig config,
            HashSet<string> allUrls,
            List<string> productUrls)
        {
            try
            {
                var doc = XDocument.Parse(content);
                var ns = doc.Root?.GetDefaultNamespace() ?? XNamespace.None;

                var urls = doc.Descendants(ns + "url")
                    .Select(u => u.Element(ns + "loc")?.Value)
                    .Where(u => !string.IsNullOrEmpty(u))
                    .ToList();

                var regex = new Regex(config.ProductUrlPattern, RegexOptions.IgnoreCase);

                foreach (var url in urls)
                {
                    if (string.IsNullOrEmpty(url)) continue;

                    allUrls.Add(url);

                    if (regex.IsMatch(url))
                    {
                        productUrls.Add(url);
                    }
                }

                _logger.LogDebug("Processed sitemap: {Total} URLs, {Products} products", urls.Count, productUrls.Count);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to parse sitemap XML, trying regex fallback");

                // Fallback: extract URLs using regex
                var urlRegex = new Regex(@"<loc>([^<]+)</loc>", RegexOptions.IgnoreCase);
                var matches = urlRegex.Matches(content);

                var productRegex = new Regex(config.ProductUrlPattern, RegexOptions.IgnoreCase);

                foreach (Match match in matches)
                {
                    var url = match.Groups[1].Value;
                    allUrls.Add(url);

                    if (productRegex.IsMatch(url))
                    {
                        productUrls.Add(url);
                    }
                }
            }
        }

        /// <summary>
        /// Load product URLs from a file (one URL per line).
        /// </summary>
        public SitemapResult LoadFromFile(string filePath, string shop)
        {
            var result = new SitemapResult { Shop = shop };

            if (!File.Exists(filePath))
            {
                result.Error = $"File not found: {filePath}";
                return result;
            }

            var lines = File.ReadAllLines(filePath)
                .Where(l => !string.IsNullOrWhiteSpace(l) && l.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            result.TotalUrls = lines.Count;
            result.ProductUrls = lines;
            result.Success = lines.Count > 0;

            _logger.LogInformation("Loaded {Count} URLs from file: {Path}", lines.Count, filePath);

            return result;
        }
    }

    public class SitemapConfig
    {
        public string BaseUrl { get; set; } = string.Empty;
        public string[] SitemapUrls { get; set; } = Array.Empty<string>();
        public string ProductUrlPattern { get; set; } = string.Empty;
        public string Category { get; set; } = "Mobile";
    }

    public class SitemapResult
    {
        public string Shop { get; set; } = string.Empty;
        public bool Success { get; set; }
        public string? Error { get; set; }
        public List<string> Warnings { get; set; } = new();
        public int TotalUrls { get; set; }
        public List<string> ProductUrls { get; set; } = new();
    }
}
