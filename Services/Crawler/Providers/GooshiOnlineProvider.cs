using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using System.Threading;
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
using VWare.Calculator.Service.Infrastructure;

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
    /// Robust Gooshi.Online crawler (per product URL). Extracts price/stock/variants defensively from HTML and embedded JSON-LD.
    /// Improvements:
    /// - Single shared HttpClient with brotli/gzip support
    /// - Domain-level throttling (SemaphoreSlim)
    /// - Retry with backoff and logging
    /// - JSON-LD primary parsing and structured fallback to variant <select>
    /// - Defensive HtmlAgilityPack parsing
    /// </summary>
    public class GooshiOnlineProvider : BaseProvider, IShopFactory, ICancellableShopFactory
    {
        #region Fields and Variables
        public string Name => "Gooshi Online";

        public ConsoleColor Color => ConsoleColor.Red;

        public string BaseUrl => "https://gooshi.online/";

        public bool IsActive { get; set; }

        public CrawlerOptions? Options { get; set; }

        public string? Username => null;

        public string? Password => null;

        // Shared HttpClient for the provider (static to avoid socket exhaustion)
        private static readonly HttpClient _httpClient;
        private static readonly System.Threading.SemaphoreSlim _throttle = new System.Threading.SemaphoreSlim(4,4);
        public static TimeSpan? RequestTimeoutOverride { get; set; }

        static GooshiOnlineProvider()
        {
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
                UseCookies = false
            };

            _httpClient = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(30),
                BaseAddress = new Uri("https://gooshi.online")
            };

            // Browser-like default request headers
            _httpClient.DefaultRequestHeaders.Accept.Clear();
            _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("text/html"));
            _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xhtml+xml"));
            _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json",0.9));
            _httpClient.DefaultRequestHeaders.AcceptEncoding.Clear();
            _httpClient.DefaultRequestHeaders.AcceptEncoding.ParseAdd("gzip");
            _httpClient.DefaultRequestHeaders.AcceptEncoding.ParseAdd("deflate");
            _httpClient.DefaultRequestHeaders.AcceptEncoding.ParseAdd("br");
            _httpClient.DefaultRequestHeaders.AcceptLanguage.Clear();
            _httpClient.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US,en;q=0.9,fa;q=0.8");
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120 Safari/537.36");
            _httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Upgrade-Insecure-Requests", "1");
        }

        private static void ApplyTimeoutOverride()
        {
            if (!RequestTimeoutOverride.HasValue)
            {
                return;
            }

            var timeout = RequestTimeoutOverride.Value;
            if (timeout <= TimeSpan.Zero)
            {
                return;
            }

            if (_httpClient.Timeout != timeout)
            {
                _httpClient.Timeout = timeout;
            }
        }
        #endregion

        #region Main Methods
        public Task<List<ProductShopViewModel>> GetDataAsync(string url)
        {
            return GetDataAsync(url, CancellationToken.None);
        }

        public async Task<List<ProductShopViewModel>> GetDataAsync(string url, CancellationToken cancellationToken)
        {
            ApplyTimeoutOverride();
            List<ProductShopViewModel> products = new();
            var options = Options ?? new CrawlerOptions();
            var sw = Stopwatch.StartNew();
            var stats = new GooshiOnlineCrawlStats();

            switch (options.Method)
            {
                case CrawlerMethod.Selenium:
                    products = await GetDataSeleniumAsync(url, options, stats, cancellationToken);
                    break;
                case CrawlerMethod.HtmlAgilityPack:
                default:
                    products = await GetDataHtmlAgilityPackAsync(url, options, stats, cancellationToken);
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
        private async Task<List<ProductShopViewModel>> GetDataHtmlAgilityPackAsync(string url, CrawlerOptions options, GooshiOnlineCrawlStats stats, CancellationToken cancellationToken)
        {
            stats ??= new GooshiOnlineCrawlStats();
            url = NormalizeUrl(url);

            // Determine attempts (bounded between3 and5)
            int maxAttempts = Math.Clamp(options.RepeatCount >0 ? options.RepeatCount :3,3,5);
            for (int attempt =1; attempt <= maxAttempts; attempt++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                stats.Attempts = attempt;
                try
                {
                    var html = await RequestPageAsync(url, options, stats, attempt, cancellationToken);
                    if (string.IsNullOrWhiteSpace(html))
                    {
                        stats.Status = "HttpError";
                        stats.HttpErrors++;
                        continue;
                    }

                    var doc = new HtmlDocument();
                    doc.LoadHtml(html);

                    // Primary: parse JSON-LD product schema
                    var jsonLd = ParseJsonLd(doc);

                    var priceInfo = ExtractPriceInfo(doc, jsonLd);

                    // Parse variants using the recommended <select id='variant'> path
                    var variants = ExtractVariantsFromSelect(doc, priceInfo, url);

                    // If no variants, try to derive from JSON-LD offers or other script blocks
                    if (!variants.Any())
                    {
                        variants = ExtractVariantsFromJsonLd(jsonLd, priceInfo);
                    }

                    // Fallback to inputs (colors/warranties radios)
                    if (!variants.Any())
                    {
                        variants = ExtractVariantsFromInputs(doc, priceInfo, url);
                    }

                    if (variants.Any())
                    {
                        stats.Status = "Success";
                        stats.Success++;

                        var result = new List<ProductShopViewModel>();
                        var titles = ExtractTitles(doc);
                        var brand = ExtractBrand(doc);
                        var category = ExtractCategory(doc);

                        foreach (var variant in variants.Where(v => v.InStock))
                        {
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
                                PriceWithDiscount = variant.ComparePrice >0 && variant.ComparePrice < variant.Price ? variant.ComparePrice :0,
                                PriceDiscountPercent = variant.Discount,
                                PriceUnit = "ریال",
                                Link = url,
                                IsInBox = true
                            };

                            result.Add(product);
                        }

                        return result;
                    }

                    stats.Status = "NoPrice";
                    stats.NoStock++;
                }
                catch (Exception ex) when (IsNonRetryableParseError(ex))
                {
                    stats.Status = "ParseError";
                    stats.ParseErrors++;
                    Log.Error(ex, "Crawler: Non-retryable parse error. Provider={Provider} Url={Url} Error={Message}", Name, url, ex.Message);
                    break;
                }
                catch (Exception ex)
                {
                    stats.Status = "ParseError";
                    stats.ParseErrors++;
                    Log.Warning(ex, "{Provider}: Error fetching/parsing Url={Url}. Attempt {Attempt}/{Total}", GetThis(), url, attempt, maxAttempts);
                }

                // decide to backoff before next attempt
                var delayMs = ComputeBackoffMilliseconds(options, attempt);
                await Task.Delay(delayMs, cancellationToken);
            }

            return new List<ProductShopViewModel>();
        }
        #endregion

        #region Selenium Path (unchanged behavior)
        private async Task<List<ProductShopViewModel>> GetDataSeleniumAsync(string url, CrawlerOptions options, GooshiOnlineCrawlStats stats, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            stats ??= new GooshiOnlineCrawlStats();
            url = NormalizeUrl(url);
            CrawlerLocators locators = new CrawlerLocators
            {
                ByMain = By.XPath("//h1"),
                ByUnavailable = By.XPath("//*[contains(@class,'out-of-stock') or contains(text(),'ناموجود') ]"),
                ByError404 = By.XPath("//i[@class='icon sad']")
            };

            var driver = await InitializeCrawler(url, options, locators);
            if (driver == null)
            {
                stats.Status = "InitFailed";
                return new List<ProductShopViewModel>();
            }

            stats.Attempts =1;
            try
            {
                var html = driver.PageSource;
                var doc = new HtmlDocument();
                doc.LoadHtml(html);

                var jsonLd = ParseJsonLd(doc);
                var priceInfo = ExtractPriceInfo(doc, jsonLd);
                var variants = ExtractVariantsFromSelect(doc, priceInfo, url);
                if (!variants.Any()) variants = ExtractVariantsFromJsonLd(jsonLd, priceInfo);
                if (!variants.Any()) variants = ExtractVariantsFromInputs(doc, priceInfo, url);

                stats.Status = variants.Any() ? "Success" : "NoPrice";
                if (variants.Any()) stats.Success++; else stats.NoStock++;

                var titles = ExtractTitles(doc);
                var brand = ExtractBrand(doc);
                var category = ExtractCategory(doc);

                var result = new List<ProductShopViewModel>();
                foreach (var variant in variants.Where(v => v.InStock))
                {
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
                        PriceWithDiscount = variant.ComparePrice >0 && variant.ComparePrice < variant.Price ? variant.ComparePrice :0,
                        PriceDiscountPercent = variant.Discount,
                        PriceUnit = "ریال",
                        Link = url,
                        IsInBox = true
                    };

                    result.Add(product);
                }

                return result;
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

        #region Parsing Helpers and Utilities
        /// <summary>
        /// Request page content with provider-level throttle, retry and backoff.
        /// </summary>
        private async Task<string?> RequestPageAsync(string url, CrawlerOptions options, GooshiOnlineCrawlStats stats, int attempt, CancellationToken cancellationToken)
        {
            try
            {
                await _throttle.WaitAsync(cancellationToken);
                try
                {
                    // Build request
                    var requestUri = url.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? new Uri(url) : new Uri(_httpClient.BaseAddress!, url);
                    using var req = new HttpRequestMessage(HttpMethod.Get, requestUri);
                    req.Headers.Referrer = new Uri(BaseUrl);

                    var resp = await _httpClient.SendAsync(req, cancellationToken);

                    if ((int)resp.StatusCode ==429 || resp.StatusCode == HttpStatusCode.Forbidden)
                    {
                        Log.Warning("{Provider}: Anti-bot/Rate limit detected. Url={Url} Status={Status} Attempt={Attempt}", Name, url, (int)resp.StatusCode, attempt);
                        stats.HttpErrors++;
                        return null;
                    }

                    resp.EnsureSuccessStatusCode();

                    var html = await resp.Content.ReadAsStringAsync(cancellationToken);
                    if (string.IsNullOrWhiteSpace(html))
                    {
                        Log.Warning("{Provider}: Empty response. Url={Url} Attempt={Attempt}", Name, url, attempt);
                        stats.HttpErrors++;
                        return null;
                    }

                    return html;
                }
                finally
                {
                    _throttle.Release();
                }
            }
            catch (HttpRequestException ex)
            {
                stats.HttpErrors++;
                Log.Warning(ex, "{Provider}: HttpRequestException Url={Url} Attempt={Attempt} Exception={ExType}", Name, url, attempt, ex.GetType().Name);
                return null;
            }
            catch (TaskCanceledException ex)
            {
                stats.HttpErrors++;
                Log.Warning(ex, "{Provider}: Timeout requesting Url={Url} Attempt={Attempt}", Name, url, attempt);
                return null;
            }
            catch (Exception ex)
            {
                stats.HttpErrors++;
                Log.Warning(ex, "{Provider}: Unexpected error requesting Url={Url} Attempt={Attempt}", Name, url, attempt);
                return null;
            }
        }

        /// <summary>
        /// Compute backoff in milliseconds for given attempt.
        /// </summary>
        private int ComputeBackoffMilliseconds(CrawlerOptions options, int attempt)
        {
            var baseDelay = (int)(Math.Max(0.1m, options.Delay) *1000);
            // exponential backoff with jitter
            var backoff = baseDelay * (int)Math.Pow(2, attempt -1);
            var jitter = new Random().Next(0, Math.Min(1000, backoff));
            return backoff + jitter;
        }

        /// <summary>
        /// Parse JSON-LD scripts and return the token for the Product type if present.
        /// </summary>
        private JToken? ParseJsonLd(HtmlDocument doc)
        {
            foreach (var script in doc.DocumentNode.SelectNodes("//script[@type='application/ld+json']") ?? Enumerable.Empty<HtmlNode>())
            {
                var txt = script.InnerText?.Trim();
                if (string.IsNullOrWhiteSpace(txt)) continue;

                try
                {
                    var token = JToken.Parse(txt);

                    // JSON-LD can be array or object
                    if (token.Type == JTokenType.Array)
                    {
                        foreach (var item in token)
                        {
                            var type = item["@type"]?.ToString();
                            if (!string.IsNullOrEmpty(type) && type.Equals("Product", StringComparison.OrdinalIgnoreCase))
                                return item;
                        }
                    }
                    else if (token.Type == JTokenType.Object)
                    {
                        var type = token["@type"]?.ToString();
                        if (!string.IsNullOrEmpty(type) && type.Equals("Product", StringComparison.OrdinalIgnoreCase))
                            return token;

                        // sometimes product is nested in graph
                        var graph = token["@graph"];
                        if (graph is JArray gArr)
                        {
                            foreach (var item in gArr)
                            {
                                var itype = item["@type"]?.ToString();
                                if (!string.IsNullOrEmpty(itype) && itype.Equals("Product", StringComparison.OrdinalIgnoreCase))
                                    return item;
                            }
                        }
                    }
                }
                catch
                {
                    // ignore malformed json-ld
                }
            }

            return null;
        }

        private (long? Price, long? ComparePrice, bool? InStock, string? ProductId) ExtractPriceInfo(HtmlDocument doc, JToken? jsonLd)
        {
            long? price = null;
            long? comparePrice = null;
            bool? inStock = null;
            string? productId = null;

            // JSON-LD offers
            if (jsonLd != null)
            {
                try
                {
                    var offers = jsonLd["offers"];
                    if (offers != null)
                    {
                        // offers can be array or object
                        var of = offers.Type == JTokenType.Array ? offers.First : offers;
                        price ??= ParsePriceToken(of["price"]);
                        comparePrice ??= ParsePriceToken(of["priceValidUntil"] ?? of["priceBeforeDiscount"] ?? of["priceCurrency"]);
                        var availability = of["availability"]?.ToString();
                        if (!string.IsNullOrEmpty(availability))
                        {
                            if (availability.ToLower().Contains("instock")) inStock = true;
                            if (availability.ToLower().Contains("outofstock")) inStock = false;
                        }
                    }

                    productId ??= jsonLd["sku"]?.ToString() ?? jsonLd["productID"]?.ToString() ?? jsonLd["mpn"]?.ToString();
                }
                catch
                {
                    // ignore
                }
            }

            // HTML fallbacks
            price ??= TryFindFirstPrice(doc, new[]
            {
                "//span[contains(@class,'product-price')]",
                "//div[contains(@class,'product-price')]",
                "//h5[contains(@class,'product-price')]",
                "//span[contains(@class,'price')]",
                "//span[@itemprop='price']"
            });

            comparePrice ??= TryFindFirstPrice(doc, new[]
            {
                "//span[contains(@class,'compare-price')]",
                "//span[contains(@class,'old-price')]",
                "//del[contains(@class,'price')]"
            });

            var unavailable = doc.DocumentNode.SelectSingleNode("//*[contains(@class,'out-of-stock') or contains(text(),'ناموجود')]");
            if (unavailable != null) inStock = false;

            var addToCart = doc.DocumentNode.SelectSingleNode("//button[contains(@class,'add') or contains(@id,'add-to-cart')]");
            if (addToCart != null && addToCart.GetAttributeValue("disabled", null) == null) inStock = inStock ?? true;

            return (price, comparePrice, inStock, productId);
        }

        /// <summary>
        /// Extract variants using the variant <select> primary path.
        /// </summary>
        private List<GooshiOnlineModel> ExtractVariantsFromSelect(HtmlDocument doc, (long? Price, long? ComparePrice, bool? InStock, string? ProductId) priceInfo, string url)
        {
            var variants = new List<GooshiOnlineModel>();

            var select = doc.DocumentNode.SelectSingleNode("//select[@id='variant' and contains(@class,'product-variant-input')]");
            if (select != null)
            {
                var optionNodes = select.SelectNodes(".//option[@product-variant]") ?? select.SelectNodes(".//option[@data-price]");
                if (optionNodes != null)
                {
                    foreach (var option in optionNodes)
                    {
                        var rawText = WebUtility.HtmlDecode(option.InnerText ?? string.Empty).Trim();

                        if (!TryParsePrice(option.GetAttributeValue("data-price", string.Empty), out var price) || price <=0)
                        {
                            continue;
                        }

                        long compare = price;
                        if (TryParsePrice(option.GetAttributeValue("data-compare-price", string.Empty), out var cmp) && cmp >0)
                        {
                            compare = cmp;
                        }
                        else if (priceInfo.ComparePrice.HasValue)
                        {
                            compare = priceInfo.ComparePrice.Value;
                        }

                        var discount =0;
                        int.TryParse(option.GetAttributeValue("data-discount", string.Empty), out discount);

                        // parse color and warranty from rawText using Persian separators
                        var (colorPart, warrantyPart) = SplitColorWarranty(rawText);

                        var color = NormalizeColor(colorPart);
                        var warranty = NormalizeWarranty(warrantyPart);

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
            }

            return variants;
        }

        /// <summary>
        /// Fallback: try extracting variants via JSON-LD offers or script-embedded variants array.
        /// </summary>
        private List<GooshiOnlineModel> ExtractVariantsFromJsonLd(JToken? jsonLd, (long? Price, long? ComparePrice, bool? InStock, string? ProductId) priceInfo)
        {
            var variants = new List<GooshiOnlineModel>();
            if (jsonLd == null) return variants;

            try
            {
                var variantsToken = jsonLd.SelectToken("$.variants") ?? jsonLd.SelectToken("$..variants");
                if (variantsToken is JArray arr)
                {
                    foreach (var vt in arr)
                    {
                        var price = ParsePriceToken(vt["price"]);
                        if (price == null || price <=0) continue;

                        var compare = ParsePriceToken(vt["compare_at_price"]) ?? priceInfo.ComparePrice ?? price;
                        var color = vt["color"]?.ToString() ?? vt["title"]?.ToString() ?? string.Empty;
                        var warranty = vt["warranty"]?.ToString() ?? string.Empty;
                        var partNumber = vt["sku"]?.ToString() ?? vt["id"]?.ToString();
                        var inStock = vt["available"]?.Value<bool?>() ?? priceInfo.InStock ?? true;

                        variants.Add(new GooshiOnlineModel
                        {
                            Color = NormalizeColor(color),
                            Warranty = NormalizeWarranty(warranty),
                            PartNumber = partNumber,
                            Price = price.Value,
                            ComparePrice = compare ?? price.Value,
                            Discount =0,
                            InStock = inStock,
                            ProductId = priceInfo.ProductId ?? partNumber
                        });
                    }
                }
            }
            catch
            {
                // ignore
            }

            return variants;
        }

        /// <summary>
        /// Fallback: extract variants by scanning input/color/warranty radios when select is missing.
        /// </summary>
        private List<GooshiOnlineModel> ExtractVariantsFromInputs(HtmlDocument doc, (long? Price, long? ComparePrice, bool? InStock, string? ProductId) priceInfo, string url)
        {
            var variants = new List<GooshiOnlineModel>();

            // extract color inputs
            var colorInputs = doc.DocumentNode.SelectNodes("//div[contains(@class,'product-attributes-item')]//input[@name='item0']") ?? Enumerable.Empty<HtmlNode>();
            var warrantyInputs = doc.DocumentNode.SelectNodes("//div[contains(@class,'product-attributes-item')]//input[@name='item1']") ?? Enumerable.Empty<HtmlNode>();

            var colors = ParseColors(colorInputs);
            var warranties = ParseWarranties(warrantyInputs);

            // If we have colors and warranties, try to combine and get price via data attributes or JSON-LD
            foreach (var col in colors)
            {
                foreach (var warr in warranties)
                {
                    // try to find a matching option element with both values in text
                    var option = doc.DocumentNode.SelectSingleNode($"//option[contains(., '{col.Raw}') and contains(., '{warr.Raw}')]")
                     ?? doc.DocumentNode.SelectSingleNode($"//option[contains(., '{col.Normalized}') and contains(., '{warr.Normalized}')]");

                    long price =0;
                    long compare =0;
                    bool inStock = priceInfo.InStock ?? true;

                    if (option != null && TryParsePrice(option.GetAttributeValue("data-price", string.Empty), out var p))
                    {
                        price = p;
                        TryParsePrice(option.GetAttributeValue("data-compare-price", string.Empty), out compare);
                    }
                    else
                    {
                        // use JSON-LD offers price if available (best-effort)
                        var jlPrice = priceInfo.Price;
                        price = jlPrice ??0;
                    }

                    if (price >0)
                    {
                        variants.Add(new GooshiOnlineModel
                        {
                            Color = col.Normalized,
                            Warranty = warr.Normalized,
                            PartNumber = null,
                            Price = price,
                            ComparePrice = compare >0 ? compare : price,
                            Discount =0,
                            InStock = inStock,
                            ProductId = priceInfo.ProductId
                        });
                    }
                }
            }

            return variants;
        }

        private long? ParsePriceToken(JToken? token)
        {
            if (token == null) return null;
            if (long.TryParse(token.ToString(), out var v)) return v;
            var digits = Regex.Matches(token.ToString(), "\\d+").Select(m => m.Value).Aggregate("", (a, b) => a + b);
            if (long.TryParse(digits, out var outv)) return outv;
            return null;
        }

        /// <summary>
        /// Normalize color text and map via ColorAliasDictionary.
        /// </summary>
        private string NormalizeColor(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            var cleaned = raw.Trim().ToLowerInvariant();
            cleaned = Regex.Replace(cleaned, "[\\\"\\'\\/\\(\\)\\[\\]]", "");
            cleaned = cleaned.Replace("رنگ:", string.Empty).Replace("color:", string.Empty).Trim();

            // try direct alias matching
            foreach (var kv in ColorAliasDictionary.Aliases)
            {
                if (kv.Key != null && string.Equals(kv.Key, cleaned, StringComparison.OrdinalIgnoreCase))
                    return kv.Key;
                if (kv.Value != null && kv.Value.Any(v => string.Equals(v, cleaned, StringComparison.OrdinalIgnoreCase)))
                    return kv.Key;
            }

            // fallback: return cleaned with capitalization
            return CapitalizePersian(cleaned);
        }

        private string CapitalizePersian(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return s;
            return char.ToUpperInvariant(s[0]) + (s.Length >1 ? s.Substring(1) : string.Empty);
        }

        /// <summary>
        /// Normalize warranty label into a short numeric representation (e.g., "18" -> "18 ماه").
        /// </summary>
        private string NormalizeWarranty(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            var cleaned = raw.Trim();
            var m = Regex.Match(cleaned, "(\\d+)");
            if (m.Success) return m.Groups[1].Value + " ماه";
            return cleaned;
        }

        /// <summary>
        /// Split option inner text into color and warranty using Persian separators.
        /// </summary>
        private (string color, string warranty) SplitColorWarranty(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return (string.Empty, string.Empty);

            // typical format: "رنگ: مشکی، گارانتی:18 ماهه شرکتی"
            var parts = text.Split('،');
            string color = string.Empty;
            string warranty = string.Empty;

            foreach (var p in parts)
            {
                if (p.Contains("رنگ") || p.Contains("color", StringComparison.OrdinalIgnoreCase))
                {
                    color = Regex.Replace(p, "(?i)رنگ[:：\\s]*", "").Trim();
                }
                else if (p.Contains("گارانتی") || p.Contains("warranty", StringComparison.OrdinalIgnoreCase))
                {
                    warranty = Regex.Replace(p, "(?i)گارانتی[:：\\s]*", "").Trim();
                }
            }

            // if not found, try to guess from comma-separated tokens
            if (string.IsNullOrEmpty(color) && parts.Length >0) color = parts[0].Trim();
            if (string.IsNullOrEmpty(warranty) && parts.Length >1) warranty = parts[1].Trim();

            return (color, warranty);
        }

        private IEnumerable<(string Raw, string Normalized)> ParseColors(IEnumerable<HtmlNode> inputs)
        {
            foreach (var input in inputs)
            {
                var val = input.GetAttributeValue("value", string.Empty);
                var span = input.ParentNode?.SelectSingleNode(".//span")?.InnerText ?? string.Empty;
                var raw = string.IsNullOrWhiteSpace(span) ? val : span;
                var normalized = NormalizeColor(raw);
                yield return (raw.Trim(), normalized);
            }
        }

        private IEnumerable<(string Raw, string Normalized)> ParseWarranties(IEnumerable<HtmlNode> inputs)
        {
            foreach (var input in inputs)
            {
                var val = input.GetAttributeValue("value", string.Empty);
                var span = input.ParentNode?.SelectSingleNode(".//span")?.InnerText ?? string.Empty;
                var raw = string.IsNullOrWhiteSpace(span) ? val : span;
                var normalized = NormalizeWarranty(raw);
                yield return (raw.Trim(), normalized);
            }
        }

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
                if (categoryElements != null && categoryElements.Count >1)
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
            price =0;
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
