using System.Diagnostics;
using System.Text.RegularExpressions;
using Crawler.Base;
using Crawler.Interfaces;
using Crawler.Models.Domains;
using Crawler.Models.Shops;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using GiliX.Common;
using HtmlAgilityPack;
using Newtonsoft.Json.Linq;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using Serilog;

namespace Crawler.Providers
{
    public class GooshiOnlineCrawlStats
    {
        public string Status { get; set; } = "Unknown";
        public int Attempts { get; set; }
        public int Success { get; set; }
        public int ParseErrors { get; set; }
        public int HttpErrors { get; set; }
        public int NoStock { get; set; }
    }

    /// <summary>
    /// Robust Gooshi.Online crawler (per product URL). Extracts price/stock/variants defensively from HTML and embedded JSON.
    /// </summary>
    public class GooshiOnlineProvider : BaseProvider, IShopFactory
    {
        #region Fields and Variables
        public string Name => "Gooshi Online";

        public ConsoleColor Color => ConsoleColor.Red;

        public string BaseUrl => "https://gooshi.online/";

        public bool IsActive { get; set; }

        public CrawlerOptions? Options { get; set; }

        public string? Username => null;

        public string? Password => null;
        #endregion

        #region Main Methods
        public async Task<List<ProductShopViewModel>> GetDataAsync(string url)
        {
            List<ProductShopViewModel> products = new();
            var options = Options ?? new CrawlerOptions();
            var sw = Stopwatch.StartNew();
            var stats = new GooshiOnlineCrawlStats();

            switch (options.Method)
            {
                case CrawlerMethod.Selenium:
                    products = await GetDataSeleniumAsync(url, options, stats);
                    break;
                case CrawlerMethod.HtmlAgilityPack:
                default:
                    products = await GetDataHtmlAgilityPackAsync(url, options, stats);
                    break;
            }

            sw.Stop();
            Log.Information(
                "CrawlerResult Provider={Provider} Url={Url} Status={Status} Items={Count} Attempts={Attempts} DurationMs={Duration}",
                Name,
                url,
                stats.Status,
                products?.Count ?? 0,
                stats.Attempts,
                sw.ElapsedMilliseconds);

            return products;
        }
        #endregion

        #region HtmlAgilityPack Path
        private async Task<List<ProductShopViewModel>> GetDataHtmlAgilityPackAsync(string url, CrawlerOptions options, GooshiOnlineCrawlStats stats)
        {
            stats ??= new GooshiOnlineCrawlStats();
            url = NormalizeUrl(url);
            int attempt = 0;
            while (attempt < Math.Max(1, options.RepeatCount))
            {
                attempt++;
                stats.Attempts = attempt;
                try
                {
                    using var httpClient = new HttpClient();
                    httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120 Safari/537.36");
                    var html = await httpClient.GetStringAsync(url);
                    var products = ParseProductsFromHtml(html, url);
                    if (products.Count > 0)
                    {
                        stats.Status = "Success";
                        stats.Success++;
                        return products;
                    }

                    stats.Status = "NoPrice";
                    stats.NoStock++;
                    Log.Debug("{Provider}: Parsed zero variants. Url={Url}. Attempt {Attempt}/{Total}", GetThis(), url, attempt, options.RepeatCount);
                }
                catch (Exception ex) when (IsNonRetryableParseError(ex))
                {
                    stats.Status = "ParseError";
                    stats.ParseErrors++;
                    Log.Error(ex, "Crawler: Non-retryable parse error. Provider={Provider} Url={Url} Error={Message}", Name, url, ex.Message);
                    break;
                }
                catch (HttpRequestException ex)
                {
                    stats.Status = "HttpError";
                    stats.HttpErrors++;
                    Log.Warning(ex, "{Provider}: Http error fetching Url={Url}. Attempt {Attempt}/{Total}", GetThis(), url, attempt, options.RepeatCount);
                }
                catch (Exception ex)
                {
                    stats.Status = "ParseError";
                    stats.ParseErrors++;
                    Log.Warning(ex, "{Provider}: Error fetching/parsing Url={Url}. Attempt {Attempt}/{Total}", GetThis(), url, attempt, options.RepeatCount);
                }

                if (stats.Status == "ParseError" || !IsTransient(stats.Status))
                {
                    break;
                }

                await Task.Delay((int)(options.Delay * 1000));
            }

            return new List<ProductShopViewModel>();
        }
        #endregion

        #region Selenium Path
        private async Task<List<ProductShopViewModel>> GetDataSeleniumAsync(string url, CrawlerOptions options, GooshiOnlineCrawlStats stats)
        {
            stats ??= new GooshiOnlineCrawlStats();
            url = NormalizeUrl(url);
            CrawlerLocators locators = new CrawlerLocators
            {
                ByMain = By.XPath("//h1"),
                ByUnavailable = By.XPath("//*[contains(@class,'out-of-stock') or contains(text(),'ناموجود')]"),
                ByError404 = By.XPath("//i[@class='icon sad']")
            };

            var driver = await InitializeCrawler(url, options, locators);
            if (driver == null)
            {
                stats.Status = "InitFailed";
                return new List<ProductShopViewModel>();
            }

            stats.Attempts = 1;
            try
            {
                var html = driver.PageSource;
                var products = ParseProductsFromHtml(html, url);
                stats.Status = products.Any() ? "Success" : "NoPrice";
                if (products.Any())
                {
                    stats.Success++;
                }
                else
                {
                    stats.NoStock++;
                }
                return products;
            }
            catch (Exception ex) when (IsNonRetryableParseError(ex))
            {
                stats.Status = "ParseError";
                stats.ParseErrors++;
                Log.Error(ex, "Crawler: Non-retryable parse error. Provider={Provider} Url={Url} Error={Message}", Name, url, ex.Message);
                return new List<ProductShopViewModel>();
            }
            catch (Exception ex)
            {
                stats.Status = "ParseError";
                stats.ParseErrors++;
                Log.Error(ex, "{Provider}: Selenium parsing failed. Url={Url}", GetThis(), url);
                return new List<ProductShopViewModel>();
            }
            finally
            {
                driver.Quit();
            }
        }
        #endregion

        #region Parsing
        private List<ProductShopViewModel> ParseProductsFromHtml(string html, string url)
        {
            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            var titles = ExtractTitles(doc);
            var brand = ExtractBrand(doc);
            var category = ExtractCategory(doc);

            var priceInfo = ExtractPriceInfo(doc);
            var variants = ExtractVariants(doc, priceInfo, url);

            if (!variants.Any() && priceInfo.Price.HasValue)
            {
                variants.Add(new GooshiOnlineModel
                {
                    Color = string.Empty,
                    Warranty = string.Empty,
                    PartNumber = null,
                    Price = priceInfo.Price.Value,
                    ComparePrice = priceInfo.ComparePrice ?? priceInfo.Price.Value,
                    Discount = 0,
                    InStock = priceInfo.InStock ?? true,
                    ProductId = priceInfo.ProductId
                });
            }

            var result = new List<ProductShopViewModel>();
            if (!variants.Any())
            {
                Log.Debug("GooshiOnline: Failed to parse price. Url={Url}, Reason=No price/variants detected", url);
                return result;
            }

            foreach (var variant in variants)
            {
                if (!variant.InStock)
                {
                    continue;
                }

                var product = new ProductShopViewModel
                {
                    Name = titles.TryGetValue("fa", out var faTitle) ? faTitle : string.Empty,
                    EnName = titles.TryGetValue("en", out var enTitle) ? enTitle : null,
                    Category = category,
                    Brand = brand,
                    Color = variant.Color ?? string.Empty,
                    Warranty = variant.Warranty,
                    Seller = Name,
                    SellerLink = BaseUrl,
                    DeliveryType = "Online",
                    Price = variant.Price,
                    PriceWithDiscount = variant.ComparePrice > 0 && variant.ComparePrice < variant.Price ? variant.ComparePrice : 0,
                    PriceDiscountPercent = variant.Discount,
                    PriceUnit = "ریال",
                    Link = url,
                    IsInBox = true
                };

                Log.Information("GooshiOnline: Parsed product. Url={Url}, Price={Price}, ComparePrice={Compare}, InStock={InStock}, Color={Color}, Warranty={Warranty}, ProductId={ProductId}",
                    url, variant.Price, variant.ComparePrice, variant.InStock, variant.Color, variant.Warranty, variant.ProductId);

                result.Add(product);
            }

            return result;
        }

        private (long? Price, long? ComparePrice, bool? InStock, string? ProductId) ExtractPriceInfo(HtmlDocument doc)
        {
            long? price = TryFindFirstPrice(doc, new[]
            {
                "//span[contains(@class,'product-price')]",
                "//div[contains(@class,'product-price')]",
                "//h5[contains(@class,'product-price')]",
                "//span[contains(@class,'price')]",
                "//span[@itemprop='price']"
            });

            long? comparePrice = TryFindFirstPrice(doc, new[]
            {
                "//span[contains(@class,'compare-price')]",
                "//span[contains(@class,'old-price')]",
                "//del[contains(@class,'price')]"
            });

            bool? inStock = null;
            string? productId = null;

            var unavailable = doc.DocumentNode.SelectSingleNode("//*[contains(@class,'out-of-stock') or contains(text(),'ناموجود')]");
            if (unavailable != null)
            {
                inStock = false;
            }

            var addToCart = doc.DocumentNode.SelectSingleNode("//button[contains(@class,'add') or contains(@id,'add-to-cart')]");
            if (addToCart != null && addToCart.GetAttributeValue("disabled", null) == null)
            {
                inStock = inStock ?? true;
            }

            foreach (var script in doc.DocumentNode.SelectNodes("//script[@type='application/ld+json']") ?? Enumerable.Empty<HtmlNode>())
            {
                try
                {
                    var token = JToken.Parse(script.InnerText);
                    var offer = token.SelectToken("$.offers") ?? token.SelectToken("$..offers[0]");
                    if (offer != null)
                    {
                        price ??= ParsePriceToken(offer["price"]);
                        comparePrice ??= ParsePriceToken(offer["priceBeforeDiscount"] ?? offer["priceValidUntil"]);
                        var availability = offer["availability"]?.ToString();
                        if (availability != null && availability.ToLower().Contains("instock"))
                        {
                            inStock = inStock ?? true;
                        }
                        if (availability != null && availability.ToLower().Contains("outofstock"))
                        {
                            inStock = false;
                        }
                    }

                    productId ??= token.SelectToken("$.sku")?.ToString()
                                  ?? token.SelectToken("$.productID")?.ToString()
                                  ?? token.SelectToken("$.mpn")?.ToString();
                }
                catch
                {
                    // ignore malformed JSON blocks
                }
            }

            if (price == null)
            {
                foreach (var script in doc.DocumentNode.SelectNodes("//script") ?? Enumerable.Empty<HtmlNode>())
                {
                    if (string.IsNullOrWhiteSpace(script.InnerText))
                    {
                        continue;
                    }

                    var match = Regex.Match(script.InnerText, "\"price\"\\s*:\\s*\"?(\\d+)");
                    if (match.Success && long.TryParse(match.Groups[1].Value, out var parsed))
                    {
                        price = parsed;
                        break;
                    }
                }
            }

            return (price, comparePrice, inStock, productId);
        }

        private List<GooshiOnlineModel> ExtractVariants(HtmlDocument doc, (long? Price, long? ComparePrice, bool? InStock, string? ProductId) priceInfo, string url)
        {
            var variants = new List<GooshiOnlineModel>();

            var optionNodes = doc.DocumentNode.SelectNodes("//select[contains(@id,'variant') or contains(@name,'variant')]/option[@data-price]");
            if (optionNodes != null)
            {
                foreach (var option in optionNodes)
                {
                    if (!TryParsePrice(option.GetAttributeValue("data-price", string.Empty), out var price) || price <= 0)
                    {
                        continue;
                    }

                    long compare = price;
                    if (TryParsePrice(option.GetAttributeValue("data-compare-price", string.Empty), out var cmp) && cmp > 0)
                    {
                        compare = cmp;
                    }
                    else if (priceInfo.ComparePrice.HasValue)
                    {
                        compare = priceInfo.ComparePrice.Value;
                    }

                    var discount = 0;
                    int.TryParse(option.GetAttributeValue("data-discount", string.Empty), out discount);

                    var color = ExtractColor(option.InnerText, option.GetAttributeValue("data-color", string.Empty));
                    var warranty = ExtractWarranty(option.InnerText, option.GetAttributeValue("data-warranty", string.Empty));
                    var partNumber = option.GetAttributeValue("data-part", null) ?? option.GetAttributeValue("value", null);
                    var inStock = !(option.GetAttributeValue("disabled", string.Empty)?.Equals("disabled", StringComparison.OrdinalIgnoreCase) ?? false);
                    inStock = inStock && (priceInfo.InStock ?? true);

                    variants.Add(new GooshiOnlineModel
                    {
                        Color = color,
                        Warranty = warranty,
                        PartNumber = partNumber,
                        Price = price,
                        ComparePrice = compare,
                        Discount = discount,
                        InStock = inStock,
                        ProductId = priceInfo.ProductId
                    });
                }
            }

            if (!variants.Any())
            {
                foreach (var script in doc.DocumentNode.SelectNodes("//script") ?? Enumerable.Empty<HtmlNode>())
                {
                    if (string.IsNullOrWhiteSpace(script.InnerText) || !script.InnerText.Contains("variants", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    try
                    {
                        var token = JToken.Parse(script.InnerText);
                        var variantTokens = token.SelectToken("$..variants") ?? token.SelectToken("$.variants");
                        if (variantTokens is JArray arr)
                        {
                            foreach (var vt in arr)
                            {
                                var price = ParsePriceToken(vt["price"]);
                                if (price == null || price <= 0)
                                {
                                    continue;
                                }

                                var comparePrice = ParsePriceToken(vt["compare_at_price"]) ?? priceInfo.ComparePrice ?? price;
                                var color = vt["color"]?.ToString() ?? vt["title"]?.ToString() ?? string.Empty;
                                var warranty = vt["warranty"]?.ToString() ?? string.Empty;
                                var partNumber = vt["sku"]?.ToString() ?? vt["id"]?.ToString();
                                var inStock = vt["available"]?.Value<bool?>() ?? priceInfo.InStock ?? true;

                                variants.Add(new GooshiOnlineModel
                                {
                                    Color = color,
                                    Warranty = warranty,
                                    PartNumber = partNumber,
                                    Price = price.Value,
                                    ComparePrice = comparePrice ?? price.Value,
                                    Discount = 0,
                                    InStock = inStock,
                                    ProductId = priceInfo.ProductId ?? partNumber
                                });
                            }
                        }
                    }
                    catch
                    {
                        // ignore non-JSON script blocks
                    }
                }
            }

            return variants;
        }
        #endregion

        #region Helpers
        private string NormalizeUrl(string url)
        {
            url = url.UrlCorrection();
            if (!url.StartsWith(BaseUrl, StringComparison.OrdinalIgnoreCase))
            {
                url = BaseUrl + url.TrimStart('/');
            }
            return url;
        }

        private Dictionary<string, string> ExtractTitles(HtmlDocument doc)
        {
            var result = new Dictionary<string, string>();
            var titleFa = doc.DocumentNode.SelectSingleNode("//h1[contains(@class,'product-title')]|//h1");
            result["fa"] = titleFa?.InnerText.Trim() ?? string.Empty;

            var titleEn = doc.DocumentNode.SelectSingleNode("//h4[contains(@class,'product-caption')]");
            if (titleEn != null)
            {
                result["en"] = titleEn.InnerText.Trim();
            }
            return result;
        }

        private string ExtractBrand(HtmlDocument doc)
        {
            var brand = doc.DocumentNode.SelectSingleNode("//*[@itemprop='brand']")?.InnerText
                        ?? doc.DocumentNode.SelectSingleNode("//meta[@property='product:brand']")?.GetAttributeValue("content", null)
                        ?? doc.DocumentNode.SelectSingleNode("//a[contains(@href,'/brand')]")?.InnerText;

            return brand?.Trim() ?? string.Empty;
        }

        private string ExtractCategory(HtmlDocument doc)
        {
            try
            {
                var categoryElements = doc.DocumentNode.SelectNodes("//ol[contains(@class,'breadcrumb')]/li");
                if (categoryElements != null && categoryElements.Count > 1)
                {
                    return categoryElements.Last().InnerText.Trim();
                }
            }
            catch
            {
                // ignored
            }
            return string.Empty;
        }

        private long? TryFindFirstPrice(HtmlDocument doc, IEnumerable<string> xPaths)
        {
            foreach (var path in xPaths)
            {
                var node = doc.DocumentNode.SelectSingleNode(path);
                if (node != null && TryParsePrice(node.InnerText, out var price))
                {
                    return price;
                }
            }
            return null;
        }

        private bool TryParsePrice(string? text, out long price)
        {
            price = 0;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            var digits = Regex.Matches(text, "\\d+").Select(m => m.Value).Aggregate("", (a, b) => a + b);
            if (string.IsNullOrWhiteSpace(digits))
            {
                return false;
            }

            return long.TryParse(digits, out price);
        }

        private long? ParsePriceToken(JToken? token)
        {
            if (token == null)
            {
                return null;
            }

            if (long.TryParse(token.ToString(), out var price))
            {
                return price;
            }
            return null;
        }

        private string ExtractColor(string optionText, string dataColor)
        {
            if (!string.IsNullOrWhiteSpace(dataColor))
            {
                return dataColor.Trim();
            }

            if (string.IsNullOrWhiteSpace(optionText))
            {
                return string.Empty;
            }

            var parts = optionText.Replace("\r", "").Replace("\n", "").Split(new[] { '|', '-', '/', ',' }, StringSplitOptions.RemoveEmptyEntries);
            return parts.FirstOrDefault()?.Trim() ?? string.Empty;
        }

        private string ExtractWarranty(string optionText, string dataWarranty)
        {
            if (!string.IsNullOrWhiteSpace(dataWarranty))
            {
                return dataWarranty.Trim();
            }

            if (string.IsNullOrWhiteSpace(optionText))
            {
                return string.Empty;
            }

            var match = Regex.Match(optionText, "(گارانتی[^|,/-]+)", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return match.Value.Trim();
            }

            return string.Empty;
        }

        private bool IsNonRetryableParseError(Exception ex)
        {
            return ex is RegexParseException || ex is FormatException || ex is InvalidOperationException;
        }

        private bool IsTransient(string status)
        {
            return status == "HttpError" || status == "NoPrice" || status == "Unknown";
        }
        #endregion
    }
}
