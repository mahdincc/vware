using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Crawler.Base;
using Crawler.Interfaces;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using HtmlAgilityPack;
using Serilog;

namespace Crawler.Providers
{
    public class MoboniazProvider : BaseProvider, IShopFactory, ICancellableShopFactory
    {
        private const string BaseAddress = "https://moboniaz.com";
        private static readonly Regex PriceDigitsRegex = new(@"[^\d]", RegexOptions.Compiled);

        private static readonly HttpClient SharedHttpClient = CreateHttpClient();

        public string Name => Shop.Moboniaz.ToString();
        public ConsoleColor Color => ConsoleColor.Magenta;
        public string BaseUrl => BaseAddress;
        public bool IsActive { get; set; }
        public CrawlerOptions? Options { get; set; }
        public string? Username => null;
        public string? Password => null;

        public MoboniazProvider()
        {
        }

        public MoboniazProvider(bool isActive, CrawlerOptions options)
        {
            IsActive = isActive;
            Options = options;
        }

        private static HttpClient CreateHttpClient()
        {
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
                AllowAutoRedirect = true
            };

            var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(60)
            };

            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,*/*;q=0.8");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "fa-IR,fa;q=0.9,en-US;q=0.8,en;q=0.7");
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Cache-Control", "no-cache");

            return client;
        }

        public Task<List<ProductShopViewModel>> GetDataAsync(string url)
        {
            return GetDataAsync(url, CancellationToken.None);
        }

        public async Task<List<ProductShopViewModel>> GetDataAsync(string url, CancellationToken cancellationToken)
        {
            var options = Options ?? new CrawlerOptions();
            return await GetDataHtmlAgilityPackAsync(url, cancellationToken);
        }

        private async Task<List<ProductShopViewModel>> GetDataHtmlAgilityPackAsync(string url, CancellationToken cancellationToken)
        {
            var products = new List<ProductShopViewModel>();
            var warnings = new List<string>();

            try
            {
                Log.Information("MoboniazProvider: Fetching URL={Url}", url);

                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Referrer = new Uri(BaseAddress);

                var response = await SharedHttpClient.SendAsync(request, cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    Log.Error("MoboniazProvider: HTTP {StatusCode} for URL={Url}", (int)response.StatusCode, url);
                    return new List<ProductShopViewModel>
                    {
                        new ProductShopViewModel
                        {
                            Link = url,
                            Name = string.Empty,
                            Status = "error",
                            Seller = Name,
                            SellerLink = BaseUrl
                        }
                    };
                }

                var html = await response.Content.ReadAsStringAsync(cancellationToken);

                if (string.IsNullOrWhiteSpace(html))
                {
                    Log.Warning("MoboniazProvider: Empty HTML response for URL={Url}", url);
                    return products;
                }

                var document = new HtmlDocument();
                document.LoadHtml(html);

                var title = ExtractTitle(document);
                var variations = ExtractProductVariations(document);

                if (variations.Count > 0)
                {
                    foreach (var variant in variations)
                    {
                        var product = CreateProductFromVariation(url, title, variant, warnings);
                        if (product != null)
                        {
                            products.Add(product);
                        }
                    }
                }
                else
                {
                    var product = CreateSimpleProduct(document, url, title, warnings);
                    if (product != null)
                    {
                        products.Add(product);
                    }
                }

                Log.Information("MoboniazProvider: Parsed {Count} products from URL={Url}", products.Count, url);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "MoboniazProvider: Error fetching URL={Url}", url);
                return new List<ProductShopViewModel>
                {
                    new ProductShopViewModel
                    {
                        Link = url,
                        Name = string.Empty,
                        Status = "error",
                        Seller = Name,
                        SellerLink = BaseUrl
                    }
                };
            }

            return products;
        }

        private static string? ExtractTitle(HtmlDocument document)
        {
            var h1 = document.DocumentNode.SelectSingleNode("//div[contains(@class,'ma-woocommerce-product-title')]//h1")
                  ?? document.DocumentNode.SelectSingleNode("//h1");

            if (h1 != null && !string.IsNullOrWhiteSpace(h1.InnerText))
            {
                return HttpUtility.HtmlDecode(h1.InnerText.Trim());
            }

            var ogTitle = document.DocumentNode.SelectSingleNode("//meta[@property='og:title']");
            if (ogTitle != null)
            {
                var content = ogTitle.GetAttributeValue("content", null);
                if (!string.IsNullOrWhiteSpace(content))
                {
                    var idx = content.IndexOf(" - موبونیاز", StringComparison.Ordinal);
                    return idx > 0 ? content.Substring(0, idx).Trim() : content.Trim();
                }
            }

            return null;
        }

        private static List<JsonElement> ExtractProductVariations(HtmlDocument document)
        {
            var variations = new List<JsonElement>();

            var form = document.DocumentNode.SelectSingleNode("//form[contains(@class,'variations_form')]");
            if (form == null) return variations;

            var variationsJson = form.GetAttributeValue("data-product_variations", null);
            if (string.IsNullOrWhiteSpace(variationsJson)) return variations;

            variationsJson = HttpUtility.HtmlDecode(variationsJson);

            try
            {
                using var doc = JsonDocument.Parse(variationsJson);
                foreach (var element in doc.RootElement.EnumerateArray())
                {
                    variations.Add(element.Clone());
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "MoboniazProvider: Failed to parse product variations JSON");
            }

            return variations;
        }

        private ProductShopViewModel? CreateProductFromVariation(
            string url,
            string? title,
            JsonElement variation,
            List<string> warnings)
        {
            long price = 0;
            if (variation.TryGetProperty("display_price", out var priceElem))
            {
                if (priceElem.ValueKind == JsonValueKind.Number)
                {
                    price = priceElem.GetInt64();
                }
            }

            bool inStock = false;
            if (variation.TryGetProperty("is_in_stock", out var stockElem))
            {
                if (stockElem.ValueKind == JsonValueKind.True || stockElem.ValueKind == JsonValueKind.False)
                {
                    inStock = stockElem.GetBoolean();
                }
            }

            string? color = null;
            string? warranty = null;

            if (variation.TryGetProperty("attributes", out var attrs) && attrs.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in attrs.EnumerateObject())
                {
                    var decodedName = HttpUtility.UrlDecode(prop.Name);

                    if (color == null &&
                        (decodedName.Contains("رنگ", StringComparison.OrdinalIgnoreCase) ||
                         prop.Name.Contains("color", StringComparison.OrdinalIgnoreCase)))
                    {
                        var rawValue = prop.Value.GetString();
                        if (!string.IsNullOrEmpty(rawValue))
                        {
                            color = HttpUtility.UrlDecode(rawValue);
                        }
                    }

                    if (warranty == null &&
                        (prop.Name.Contains("guarantee", StringComparison.OrdinalIgnoreCase) ||
                         decodedName.Contains("گارانتی", StringComparison.OrdinalIgnoreCase)))
                    {
                        var rawValue = prop.Value.GetString();
                        if (!string.IsNullOrEmpty(rawValue))
                        {
                            warranty = NormalizeWarranty(HttpUtility.UrlDecode(rawValue));
                        }
                    }
                }
            }

            int? variationId = null;
            if (variation.TryGetProperty("variation_id", out var vidElem) && vidElem.ValueKind == JsonValueKind.Number)
            {
                variationId = vidElem.GetInt32();
            }

            if (price == 0)
            {
                warnings.Add("price-missing");
            }

            return new ProductShopViewModel
            {
                Link = url,
                Name = title ?? url,
                EnName = null,
                Category = string.Empty,
                Brand = string.Empty,
                Warranty = warranty,
                Guarantee = warranty,
                PartNumber = variationId?.ToString(),
                Status = inStock ? "in-stock" : "out-of-stock",
                Seller = Name,
                SellerLink = BaseUrl,
                DeliveryType = string.Empty,
                Color = color ?? string.Empty,
                Price = price / 10, // Convert Rials to Tomans
                PriceWithDiscount = 0,
                PriceDiscountPercent = 0,
                PriceUnit = "IRT",
                IsInBox = inStock
            };
        }

        private ProductShopViewModel? CreateSimpleProduct(
            HtmlDocument document,
            string url,
            string? title,
            List<string> warnings)
        {
            var priceNode = document.DocumentNode.SelectSingleNode("//p[contains(@class,'price')]//ins//bdi")
                         ?? document.DocumentNode.SelectSingleNode("//p[contains(@class,'price')]//bdi");

            long price = 0;
            if (priceNode != null)
            {
                var priceText = priceNode.InnerText;
                priceText = PriceDigitsRegex.Replace(priceText, "");
                if (long.TryParse(priceText, out var parsedPrice))
                {
                    price = parsedPrice;
                }
            }

            var inStockMeta = document.DocumentNode.SelectSingleNode("//meta[@property='product:availability']");
            bool inStock = inStockMeta?.GetAttributeValue("content", "")
                .Equals("instock", StringComparison.OrdinalIgnoreCase) == true;

            if (price == 0)
            {
                warnings.Add("price-missing");
            }

            return new ProductShopViewModel
            {
                Link = url,
                Name = title ?? url,
                EnName = null,
                Category = string.Empty,
                Brand = string.Empty,
                Warranty = null,
                Guarantee = null,
                PartNumber = null,
                Status = inStock ? "in-stock" : "out-of-stock",
                Seller = Name,
                SellerLink = BaseUrl,
                DeliveryType = string.Empty,
                Color = string.Empty,
                Price = price / 10, // Convert Rials to Tomans
                PriceWithDiscount = 0,
                PriceDiscountPercent = 0,
                PriceUnit = "IRT",
                IsInBox = inStock
            };
        }

        /// <summary>
        /// Normalizes Moboniaz warranty values to match SnappShop warranty format.
        /// - "اصالت و سلامت فیزیکی" → "اصالت" (authenticity only)
        /// - "با گارانتی" → "گارانتی 6 ماهه" (6 month guarantee)
        /// </summary>
        private static string NormalizeWarranty(string? warranty)
        {
            if (string.IsNullOrWhiteSpace(warranty))
                return string.Empty;

            var trimmed = warranty.Trim();

            // "اصالت و سلامت فیزیکی" in Moboniaz means "اصالت" in SnappShop
            if (trimmed.Contains("اصالت و سلامت فیزیکی", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Contains("اصالت", StringComparison.OrdinalIgnoreCase))
            {
                return "اصالت";
            }

            // "با گارانتی" in Moboniaz means 6 month guarantee
            if (trimmed.Contains("با گارانتی", StringComparison.OrdinalIgnoreCase))
            {
                return "گارانتی 6 ماهه";
            }

            // Return original if no mapping found
            return trimmed;
        }
    }
}
