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

    public enum GooshiOnlinePriceSource
    {
        None,
        VariantOptions,
        JsonLd,
        DomFallback
    }

    public sealed record GooshiOnlineParseResult(
        IReadOnlyList<GooshiOnlineModel> Variants,
        GooshiOnlinePriceSource PriceSource,
        bool IsChallengePage,
        string? ChallengeReason,
        IReadOnlyList<string> RejectionReasons);

    /// <summary>
    /// Robust Gooshi.Online crawler (per product URL). Extracts price/stock/variants defensively from HTML and embedded JSON-LD.
    /// Improvements:
    /// - Single shared HttpClient with brotli/gzip support
    /// - Domain-level throttling (SemaphoreSlim)
    /// - Retry with backoff and logging
    /// - Variant <select> parsing as primary price source with JSON-LD fallback for single-variant pages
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
        private static readonly System.Threading.SemaphoreSlim _throttle = new System.Threading.SemaphoreSlim(2, 2);
        private static DateTime _rateLimitedUntil = DateTime.MinValue;
        private static readonly object _rateLimitLock = new object();
        private static readonly Regex PartNumberRegex = new(@"[A-Za-z0-9\\-]{4,}", RegexOptions.Compiled);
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

                    var parseOutcome = ParseDocument(url, doc);
                    if (parseOutcome.IsChallengePage)
                    {
                        stats.Status = "AntiBot";
                        stats.ParseErrors++;
                        Log.Warning(
                            "Crawler: AntiBotDetected Provider={Provider} Url={Url} VariantMatchStatus={VariantMatchStatus} Reason={Reason}",
                            Name,
                            url,
                            "AntiBotDetected",
                            parseOutcome.ChallengeReason ?? "unknown");
                        break;
                    }

                    if (parseOutcome.PriceSource != GooshiOnlinePriceSource.None)
                    {
                        Log.Debug(
                            "GooshiOnlineParse Url={Url} SelectedPriceSource={PriceSource} VariantCount={VariantCount} Rejections={Rejections}",
                            url,
                            parseOutcome.PriceSource,
                            parseOutcome.Variants.Count,
                            parseOutcome.RejectionReasons.Count > 0
                                ? string.Join(", ", parseOutcome.RejectionReasons)
                                : "None");
                    }
                    else
                    {
                        Log.Debug(
                            "GooshiOnlineParse Url={Url} SelectedPriceSource=None VariantMatchStatus={VariantMatchStatus} Rejections={Rejections}",
                            url,
                            "NoVariantPriced",
                            parseOutcome.RejectionReasons.Count > 0
                                ? string.Join(", ", parseOutcome.RejectionReasons)
                                : "None");
                    }

                    var variants = parseOutcome.Variants.ToList();

                    if (variants.Any())
                    {
                        stats.Status = "Success";
                        stats.Success++;
                        return BuildProductsFromVariants(doc, variants, url);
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

                var parseOutcome = ParseDocument(url, doc);
                if (parseOutcome.IsChallengePage)
                {
                    stats.Status = "AntiBot";
                    stats.ParseErrors++;
                    Log.Warning(
                        "Crawler: AntiBotDetected Provider={Provider} Url={Url} VariantMatchStatus={VariantMatchStatus} Reason={Reason}",
                        Name,
                        url,
                        "AntiBotDetected",
                        parseOutcome.ChallengeReason ?? "unknown");
                    return new List<ProductShopViewModel>();
                }

                if (parseOutcome.PriceSource != GooshiOnlinePriceSource.None)
                {
                    Log.Debug(
                        "GooshiOnlineParse Url={Url} SelectedPriceSource={PriceSource} VariantCount={VariantCount} Rejections={Rejections}",
                        url,
                        parseOutcome.PriceSource,
                        parseOutcome.Variants.Count,
                        parseOutcome.RejectionReasons.Count > 0
                            ? string.Join(", ", parseOutcome.RejectionReasons)
                            : "None");
                }
                else
                {
                    Log.Debug(
                        "GooshiOnlineParse Url={Url} SelectedPriceSource=None VariantMatchStatus={VariantMatchStatus} Rejections={Rejections}",
                        url,
                        "NoVariantPriced",
                        parseOutcome.RejectionReasons.Count > 0
                            ? string.Join(", ", parseOutcome.RejectionReasons)
                            : "None");
                }

                var variants = parseOutcome.Variants.ToList();

                stats.Status = variants.Any() ? "Success" : "NoPrice";
                if (variants.Any()) stats.Success++; else stats.NoStock++;

                if (!variants.Any())
                {
                    return new List<ProductShopViewModel>();
                }

                return BuildProductsFromVariants(doc, variants, url);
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
            // Check if we're in a rate-limit cooldown period
            lock (_rateLimitLock)
            {
                if (DateTime.UtcNow < _rateLimitedUntil)
                {
                    var waitTime = _rateLimitedUntil - DateTime.UtcNow;
                    Log.Debug("{Provider}: Rate limit cooldown active, waiting {WaitMs}ms. Url={Url}", Name, (int)waitTime.TotalMilliseconds, url);
                }
            }

            // Wait if rate limited
            while (DateTime.UtcNow < _rateLimitedUntil)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await Task.Delay(500, cancellationToken);
            }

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

                    if ((int)resp.StatusCode == 429 || resp.StatusCode == HttpStatusCode.Forbidden)
                    {
                        // Set a domain-wide cooldown: 30 seconds base, increasing with attempts
                        var cooldownSeconds = 30 * attempt;
                        lock (_rateLimitLock)
                        {
                            var newCooldown = DateTime.UtcNow.AddSeconds(cooldownSeconds);
                            if (newCooldown > _rateLimitedUntil)
                            {
                                _rateLimitedUntil = newCooldown;
                                Log.Warning("{Provider}: Anti-bot/Rate limit detected. Url={Url} Status={Status} Attempt={Attempt} CooldownSec={Cooldown}",
                                    Name, url, (int)resp.StatusCode, attempt, cooldownSeconds);
                            }
                        }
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

        public GooshiOnlineParseResult ParseHtml(string url, string html)
        {
            var doc = new HtmlDocument();
            doc.LoadHtml(html);
            return ParseDocument(url, doc);
        }

        private GooshiOnlineParseResult ParseDocument(string url, HtmlDocument doc)
        {
            var rejectionReasons = new List<string>();
            var variantSelect = FindVariantSelect(doc);
            var jsonLd = ParseJsonLd(doc);

            if (IsChallengePage(doc, variantSelect != null, jsonLd != null, out var challengeReason))
            {
                return new GooshiOnlineParseResult(
                    Array.Empty<GooshiOnlineModel>(),
                    GooshiOnlinePriceSource.None,
                    true,
                    challengeReason,
                    rejectionReasons);
            }

            var variants = new List<GooshiOnlineModel>();
            if (variantSelect != null)
            {
                variants = ExtractVariantsFromSelect(variantSelect, jsonLd, rejectionReasons);
                if (variants.Count > 0)
                {
                    return new GooshiOnlineParseResult(
                        variants,
                        GooshiOnlinePriceSource.VariantOptions,
                        false,
                        null,
                        rejectionReasons);
                }

                return new GooshiOnlineParseResult(
                    Array.Empty<GooshiOnlineModel>(),
                    GooshiOnlinePriceSource.None,
                    false,
                    null,
                    rejectionReasons);
            }

            var variantFromJsonLd = ExtractVariantFromJsonLd(doc, jsonLd, rejectionReasons, out var priceSource);
            if (variantFromJsonLd != null)
            {
                variants.Add(variantFromJsonLd);
                return new GooshiOnlineParseResult(
                    variants,
                    priceSource,
                    false,
                    null,
                    rejectionReasons);
            }

            return new GooshiOnlineParseResult(
                Array.Empty<GooshiOnlineModel>(),
                GooshiOnlinePriceSource.None,
                false,
                null,
                rejectionReasons);
        }

        public List<ProductShopViewModel> ParseHtmlToProducts(string url, string html)
        {
            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            var parseOutcome = ParseDocument(url, doc);
            if (parseOutcome.IsChallengePage || parseOutcome.Variants.Count == 0)
            {
                return new List<ProductShopViewModel>();
            }

            return BuildProductsFromVariants(doc, parseOutcome.Variants, url);
        }

        private List<ProductShopViewModel> BuildProductsFromVariants(
            HtmlDocument doc,
            IReadOnlyList<GooshiOnlineModel> variants,
            string url)
        {
            var result = new List<ProductShopViewModel>();
            if (variants.Count == 0)
            {
                return result;
            }

            var titles = ExtractTitles(doc);
            var brand = ExtractBrand(doc);
            var category = ExtractCategory(doc);

            foreach (var variant in variants)
            {
                var finalPrice = variant.Price;
                var originalPrice = variant.ComparePrice > finalPrice ? variant.ComparePrice : finalPrice;

                result.Add(new ProductShopViewModel
                {
                    Name = titles.TryGetValue("fa", out var faTitle) ? faTitle : string.Empty,
                    EnName = titles.TryGetValue("en", out var enTitle) ? enTitle : null,
                    Category = category,
                    Brand = brand,
                    Color = variant.Color ?? string.Empty,
                    Warranty = variant.Warranty,
                    PartNumber = string.IsNullOrWhiteSpace(variant.PartNumber) ? variant.VariantKey : variant.PartNumber,
                    Status = variant.InStock ? "in-stock" : "out-of-stock",
                    Seller = Name,
                    SellerLink = BaseUrl,
                    DeliveryType = "Online",
                    Price = originalPrice,
                    PriceWithDiscount = finalPrice,
                    PriceDiscountPercent = variant.Discount > 0 ? variant.Discount : CalculateDiscountPercent(originalPrice, finalPrice),
                    PriceUnit = "©?Ÿé",
                    Link = url,
                    IsInBox = variant.InStock
                });
            }

            return result;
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
        private List<GooshiOnlineModel> ExtractVariantsFromSelect(HtmlNode select, JToken? jsonLd, List<string> rejectionReasons)
        {
            var variants = new List<GooshiOnlineModel>();
            var productId = ExtractProductId(jsonLd);
            var optionNodes = select.SelectNodes(".//option") ?? Enumerable.Empty<HtmlNode>();
            var sawOption = false;

            foreach (var option in optionNodes)
            {
                sawOption = true;
                if (!TryParsePrice(option.GetAttributeValue("data-price", string.Empty), out var finalPrice) || finalPrice <= 0)
                {
                    AddRejectionOnce(rejectionReasons, "No data-price");
                    continue;
                }

                var comparePrice = 0L;
                if (TryParsePrice(option.GetAttributeValue("data-compare-price", string.Empty), out var cmp) && cmp > finalPrice)
                {
                    comparePrice = cmp;
                }

                var discount = 0;
                int.TryParse(option.GetAttributeValue("data-discount", string.Empty), out discount);

                var label = WebUtility.HtmlDecode(option.InnerText ?? string.Empty).Trim();
                var color = ResolveColorFromLabel(label);
                var warranty = ResolveWarrantyFromLabel(label);

                var dataSku = option.GetAttributeValue("data-sku", string.Empty).Trim();
                var partNumber = !string.IsNullOrWhiteSpace(dataSku) ? dataSku : ResolvePartNumberFromLabel(label);

                var variantKey = option.GetAttributeValue("value", string.Empty).Trim();
                var inStock = ResolveVariantInStock(option);

                variants.Add(new GooshiOnlineModel
                {
                    VariantKey = string.IsNullOrWhiteSpace(variantKey) ? dataSku : variantKey,
                    Color = color,
                    Warranty = warranty,
                    PartNumber = partNumber,
                    Price = finalPrice,
                    ComparePrice = comparePrice,
                    Discount = discount,
                    InStock = inStock,
                    ProductId = productId
                });
            }

            if (variants.Count == 0 && sawOption)
            {
                AddRejectionOnce(rejectionReasons, "No data-price");
            }

            return variants;
        }

        private HtmlNode? FindVariantSelect(HtmlDocument doc)
        {
            var direct = doc.DocumentNode.SelectSingleNode("//select[@id='variant']");
            if (direct != null)
            {
                return direct;
            }

            var selects = doc.DocumentNode.SelectNodes("//select");
            if (selects == null)
            {
                return null;
            }

            foreach (var select in selects)
            {
                var id = select.GetAttributeValue("id", string.Empty);
                var name = select.GetAttributeValue("name", string.Empty);
                var className = select.GetAttributeValue("class", string.Empty);
                var combined = $"{id} {name} {className}".ToLowerInvariant();
                if (combined.Contains("variant") || combined.Contains("product-variant"))
                {
                    return select;
                }
            }

            return null;
        }

        private bool IsChallengePage(HtmlDocument doc, bool hasVariantSelect, bool hasJsonLdProduct, out string reason)
        {
            var title = doc.DocumentNode.SelectSingleNode("//title")?.InnerText?.Trim() ?? string.Empty;
            var lowered = title.ToLowerInvariant();
            var challengeTokens = new[]
            {
                "just a moment",
                "access denied",
                "attention required",
                "cloudflare",
                "captcha",
                "verify you are human",
                "robot",
                "blocked"
            };

            if (challengeTokens.Any(token => lowered.Contains(token, StringComparison.OrdinalIgnoreCase)))
            {
                reason = "challenge-title";
                return true;
            }

            var hasH1 = doc.DocumentNode.SelectSingleNode("//h1") != null;
            if (!hasH1 && !hasVariantSelect && !hasJsonLdProduct)
            {
                reason = "missing-product-markers";
                return true;
            }

            reason = string.Empty;
            return false;
        }

        private GooshiOnlineModel? ExtractVariantFromJsonLd(
            HtmlDocument doc,
            JToken? jsonLd,
            List<string> rejectionReasons,
            out GooshiOnlinePriceSource priceSource)
        {
            priceSource = GooshiOnlinePriceSource.None;
            if (jsonLd == null)
            {
                return null;
            }

            var offers = jsonLd["offers"];
            if (offers == null)
            {
                return null;
            }

            var offer = offers.Type == JTokenType.Array ? offers.First : offers;
            if (offer == null)
            {
                return null;
            }

            var priceValue = ParsePriceToken(offer["price"]);
            var domPrice = TryFindFirstPrice(doc, new[]
            {
                "//span[contains(@class,'product-price')]",
                "//div[contains(@class,'product-price')]",
                "//h5[contains(@class,'product-price')]",
                "//span[contains(@class,'price')]",
                "//span[@itemprop='price']"
            });

            if (!priceValue.HasValue || priceValue.Value <= 0)
            {
                if (domPrice.HasValue && domPrice.Value > 0)
                {
                    AddRejectionOnce(rejectionReasons, "Catalog price not variant-bound");
                    priceSource = GooshiOnlinePriceSource.DomFallback;
                    priceValue = domPrice;
                }
                else
                {
                    return null;
                }
            }
            else
            {
                priceSource = GooshiOnlinePriceSource.JsonLd;
                priceValue = NormalizeJsonLdPrice(priceValue.Value, domPrice, rejectionReasons);
            }

            var availability = offer["availability"]?.ToString() ?? string.Empty;
            var inStock = true;
            if (availability.Contains("outofstock", StringComparison.OrdinalIgnoreCase))
            {
                inStock = false;
            }
            else if (availability.Contains("instock", StringComparison.OrdinalIgnoreCase))
            {
                inStock = true;
            }

            var productId = ExtractProductId(jsonLd);

            return new GooshiOnlineModel
            {
                VariantKey = productId ?? string.Empty,
                Color = string.Empty,
                Warranty = string.Empty,
                PartNumber = productId,
                Price = priceValue.Value,
                ComparePrice = priceValue.Value,
                Discount = 0,
                InStock = inStock,
                ProductId = productId
            };
        }

        private long NormalizeJsonLdPrice(long price, long? domPrice, List<string> rejectionReasons)
        {
            if (domPrice.HasValue && domPrice.Value > 0)
            {
                // JSON-LD may publish IRR while DOM shows IRT (10x drift).
                var ratio = (double)price / domPrice.Value;
                if (ratio > 9.5 && ratio < 10.5)
                {
                    AddRejectionOnce(rejectionReasons, "Scale mismatch");
                    return price / 10;
                }

                if (ratio > 0.095 && ratio < 0.105)
                {
                    AddRejectionOnce(rejectionReasons, "Scale mismatch");
                    return price * 10;
                }
            }

            return price;
        }

        private string? ExtractProductId(JToken? jsonLd)
        {
            return jsonLd?["sku"]?.ToString()
                   ?? jsonLd?["productID"]?.ToString()
                   ?? jsonLd?["mpn"]?.ToString();
        }

        private bool ResolveVariantInStock(HtmlNode option)
        {
            var stockText = option.GetAttributeValue("data-stock", null);
            if (!string.IsNullOrWhiteSpace(stockText) && TryParseInt(stockText, out var stock))
            {
                return stock > 0;
            }

            return !IsOptionDisabled(option);
        }

        private static bool IsOptionDisabled(HtmlNode option)
        {
            var disabled = option.GetAttributeValue("disabled", null);
            if (!string.IsNullOrWhiteSpace(disabled))
            {
                return true;
            }

            return option.Attributes.Any(attr => attr.Name.Equals("disabled", StringComparison.OrdinalIgnoreCase));
        }

        private string ResolveColorFromLabel(string label)
        {
            if (string.IsNullOrWhiteSpace(label))
            {
                return string.Empty;
            }

            var normalized = NormalizeWhitespace(label);
            var explicitColor = ExtractAfterKeyword(normalized, new[] { "color", "رنگ" });
            if (!string.IsNullOrWhiteSpace(explicitColor))
            {
                return NormalizeColor(explicitColor);
            }

            foreach (var segment in SplitLabelSegments(normalized))
            {
                var match = ResolveColorAlias(segment);
                if (!string.IsNullOrWhiteSpace(match))
                {
                    return NormalizeColor(match);
                }
            }

            return string.Empty;
        }

        private string ResolveWarrantyFromLabel(string label)
        {
            if (string.IsNullOrWhiteSpace(label))
            {
                return string.Empty;
            }

            var normalized = NormalizeWhitespace(label).PersianToEnglish();
            if (!ContainsWarrantyKeyword(normalized))
            {
                return string.Empty;
            }

            var match = Regex.Match(normalized, "\\d{1,3}");
            if (match.Success && int.TryParse(match.Value, out var months) && months > 0)
            {
                return $"{months} months";
            }

            return normalized.Trim();
        }

        private string? ResolvePartNumberFromLabel(string label)
        {
            if (string.IsNullOrWhiteSpace(label))
            {
                return null;
            }

            foreach (Match match in PartNumberRegex.Matches(label))
            {
                var token = match.Value.Trim();
                if (IsLikelyPartNumber(token))
                {
                    return token.ToUpperInvariant();
                }
            }

            return null;
        }

        private static bool IsLikelyPartNumber(string token)
        {
            if (token.Length < 4)
            {
                return false;
            }

            var hasLetter = token.Any(char.IsLetter);
            var hasDigit = token.Any(char.IsDigit);
            if (!hasLetter || !hasDigit)
            {
                return false;
            }

            if (Regex.IsMatch(token, "^\\d{2,}GB$", RegexOptions.IgnoreCase))
            {
                return false;
            }

            return true;
        }

        private static bool ContainsWarrantyKeyword(string text)
        {
            return text.Contains("warranty", StringComparison.OrdinalIgnoreCase)
                   || text.Contains("guarantee", StringComparison.OrdinalIgnoreCase)
                   || text.Contains("month", StringComparison.OrdinalIgnoreCase)
                   || text.Contains("ماه", StringComparison.OrdinalIgnoreCase)
                   || text.Contains("گارانتی", StringComparison.OrdinalIgnoreCase);
        }

        private static IEnumerable<string> SplitLabelSegments(string text)
        {
            return Regex.Split(text, "[\\-|/|،|,|;|\\|]")
                .Select(segment => segment.Trim())
                .Where(segment => !string.IsNullOrWhiteSpace(segment));
        }

        private static string ExtractAfterKeyword(string text, IEnumerable<string> keywords)
        {
            foreach (var keyword in keywords)
            {
                var index = text.IndexOf(keyword, StringComparison.OrdinalIgnoreCase);
                if (index < 0)
                {
                    continue;
                }

                var slice = text[(index + keyword.Length)..].Trim();
                if (slice.StartsWith(":", StringComparison.OrdinalIgnoreCase))
                {
                    slice = slice[1..].Trim();
                }

                var firstPart = SplitLabelSegments(slice).FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(firstPart))
                {
                    return firstPart;
                }
            }

            return string.Empty;
        }

        private string NormalizeColorLegacy(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            var cleaned = NormalizeWhitespace(raw);
            cleaned = Regex.Replace(cleaned, "[\\\"\\'\\/\\(\\)\\[\\]]", "");
            cleaned = cleaned.Replace("color", "", StringComparison.OrdinalIgnoreCase)
                .Replace("رنگ", "", StringComparison.OrdinalIgnoreCase)
                .Replace(":", "")
                .Trim();

            if (string.IsNullOrWhiteSpace(cleaned))
            {
                return string.Empty;
            }

            return ResolveColorAlias(cleaned) ?? cleaned;
        }

        private string? ResolveColorAlias(string value)
        {
            foreach (var kv in ColorAliasDictionary.Aliases)
            {
                if (string.Equals(kv.Key, value, StringComparison.OrdinalIgnoreCase))
                {
                    return kv.Key;
                }

                if (kv.Value == null)
                {
                    continue;
                }

                foreach (var alias in kv.Value)
                {
                    if (!string.IsNullOrWhiteSpace(alias) &&
                        value.Contains(alias, StringComparison.OrdinalIgnoreCase))
                    {
                        return kv.Key;
                    }
                }
            }

            return null;
        }

        private static string NormalizeWhitespace(string value)
        {
            return Regex.Replace(value, "\\s+", " ").Trim();
        }

        private static void AddRejectionOnce(List<string> rejectionReasons, string reason)
        {
            if (!rejectionReasons.Contains(reason, StringComparer.OrdinalIgnoreCase))
            {
                rejectionReasons.Add(reason);
            }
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
            var raw = token.ToString().PersianToEnglish();
            if (long.TryParse(raw, out var v)) return v;
            var digits = Regex.Matches(raw, "\\d+").Select(m => m.Value).Aggregate("", (a, b) => a + b);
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

            var normalized = text.PersianToEnglish();
            var digits = Regex.Matches(normalized, "\\d+").Select(m => m.Value).Aggregate("", (a, b) => a + b);
            if (string.IsNullOrWhiteSpace(digits))
            {
                return false;
            }

            return long.TryParse(digits, out price);
        }

        private bool TryParseInt(string? text, out int value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            var normalized = text.PersianToEnglish().Trim();

            // Check for negative sign before extracting digits
            var isNegative = normalized.StartsWith("-");

            var digits = Regex.Matches(normalized, "\\d+").Select(m => m.Value).Aggregate("", (a, b) => a + b);
            if (string.IsNullOrWhiteSpace(digits))
            {
                return false;
            }

            if (!int.TryParse(digits, out value))
            {
                return false;
            }

            // Apply negative sign if present
            if (isNegative)
            {
                value = -value;
            }

            return true;
        }

        private static int CalculateDiscountPercent(long originalPrice, long finalPrice)
        {
            if (originalPrice <= 0 || finalPrice <= 0 || originalPrice <= finalPrice)
            {
                return 0;
            }

            var percent = (int)Math.Round((originalPrice - finalPrice) *100m / originalPrice);
            return Math.Clamp(percent, 0,100);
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
