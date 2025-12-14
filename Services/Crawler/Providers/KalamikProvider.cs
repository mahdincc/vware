using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Base;
using Crawler.Infrastructure.Policies;
using Crawler.Interfaces;
using Crawler.Models.Shops;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using GiliX.Common;
using HtmlAgilityPack;
using Newtonsoft.Json.Linq;
using Serilog;

namespace Crawler.Providers
{
    public class KalamikProvider : BaseProvider, IShopFactory
    {
        private const string BaseAddress = "https://www.kalamik.com/";
        private const string DefaultUserAgent =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36";

        private static readonly KalamikPolicy Policy = KalamikPolicy.Shared;
        private static readonly CookieContainer CookieContainer = new();
        private static readonly HttpClientHandler HttpHandler = CreateHandler();
        private static readonly object HttpClientLock = new();
        private static HttpClient HttpClient = CreateHttpClient(HttpHandler);
        private static readonly SemaphoreSlim Semaphore = new(1, 1);
        private static readonly SemaphoreSlim SitemapProbeLock = new(1, 1);
        private static readonly Uri SitemapUri = new($"{BaseAddress}sitemap.xml");
        private readonly object _abortLock = new();
        private bool _runAborted;
        private bool _circuitLogEmitted;

        private static readonly string[] OutOfStockIndicators =
        {
            "ناموجود",
            "در انبار موجود نمیباشد",
            "اتمام موجودی",
            "موجود نیست",
            "ناموجود شد"
        };

        public string Name => "Kalamik";

        public ConsoleColor Color => ConsoleColor.DarkYellow;

        public string BaseUrl => BaseAddress;

        public bool IsActive { get; set; }

        public CrawlerOptions? Options { get; set; }

        public string? Username => null;

        public string? Password => null;

        public async Task<List<ProductShopViewModel>> GetDataAsync(string url)
        {
            var options = Options ?? new CrawlerOptions { Method = CrawlerMethod.HtmlAgilityPack };
            return options.Method == CrawlerMethod.Selenium
                ? await GetDataSeleniumAsync(url, options)
                : await GetDataHtmlAgilityPackAsync(url, options);
        }

        private async Task<List<ProductShopViewModel>> GetDataSeleniumAsync(string url, CrawlerOptions options)
        {
            Log.Warning("{Name}: Selenium path is not implemented for Kalamik. Falling back to HTML crawler.", GetThis());
            return await GetDataHtmlAgilityPackAsync(url, options);
        }

        private async Task<List<ProductShopViewModel>> GetDataHtmlAgilityPackAsync(string url, CrawlerOptions options)
        {
            await EnsureSitemapPreferenceAsync(CancellationToken.None);

            var normalizedUrl = Policy.NormalizeUrl(url);
            if (!Policy.IsUrlAllowed(normalizedUrl))
            {
                Log.Warning("Kalamik URL {Url} is outside the allowed scope; skipping.", normalizedUrl);
                return MapToProducts(KalamikCrawlResult.FromParseError(normalizedUrl, 0, "URL out of scope"), normalizedUrl);
            }

             if (IsRunAborted())
             {
                return MapToProducts(KalamikCrawlResult.FromBackoff(normalizedUrl, GetCircuitUntil()), normalizedUrl);
             }

            var crawlResult = await FetchProductWithRetriesAsync(normalizedUrl, options, CancellationToken.None);
            Policy.LogSummaryIfIdle();

            if (crawlResult.Status != KalamikCrawlStatus.Success)
            {
                return MapToProducts(crawlResult, normalizedUrl);
            }

            return await BuildProductsAsync(normalizedUrl, crawlResult, CancellationToken.None);
        }

        private async Task EnsureSitemapPreferenceAsync(CancellationToken cancellationToken)
        {
            if (!Policy.NeedsSitemapProbe)
            {
                return;
            }

            await SitemapProbeLock.WaitAsync(cancellationToken);
            try
            {
                if (!Policy.NeedsSitemapProbe)
                {
                    return;
                }

                var available = await TryProbeSitemapAsync(HttpMethod.Head, cancellationToken);
                if (!available)
                {
                    available = await TryProbeSitemapAsync(HttpMethod.Get, cancellationToken);
                }

                Policy.SetSitemapAvailability(available);
                if (available)
                {
                    Log.Information("Kalamik sitemap discovery enabled at {Url}", SitemapUri);
                }
                else
                {
                    Log.Warning("Kalamik sitemap is not accessible; continuing with manual discovery.");
                }
            }
            finally
            {
                SitemapProbeLock.Release();
            }
        }

        private async Task<bool> TryProbeSitemapAsync(HttpMethod method, CancellationToken cancellationToken)
        {
            var wait = await Policy.WaitForTurnAsync(KalamikRequestIntent.HtmlDocument, cancellationToken);
            if (!wait.CanProceed)
            {
                Log.Warning("Skipping Kalamik sitemap probe while circuit is open until {Until:O}", wait.CircuitUntil);
                return false;
            }

            Policy.RegisterAttempt();
            using var request = new HttpRequestMessage(method, SitemapUri);
            try
            {
                using var response = await SendAsync(request, cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    Policy.RecordSuccess();
                    return true;
                }

                Policy.RecordHttpFailure((int)response.StatusCode, countTowardsCircuit: false, retryable: false);
                return false;
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Error probing Kalamik sitemap via {Method}", method);
                Policy.RecordHttpFailure(0, countTowardsCircuit: false, retryable: false);
                return false;
            }
        }

        private async Task<KalamikCrawlResult> FetchProductWithRetriesAsync(
            string url,
            CrawlerOptions options,
            CancellationToken cancellationToken)
        {
            KalamikCrawlResult? lastResult = null;
            HttpStatusCode? lastStatusCode = null;
            var maxAttempts = Math.Max(options.RepeatCount + 1, KalamikPolicy.MaxTransientRetries);

            for (var attempt = 0; attempt < maxAttempts; attempt++)
            {
                if (IsCircuitBlocking(out var circuitUntil))
                {
                    AbortRunDueToCaptcha(circuitUntil);
                    return KalamikCrawlResult.FromBackoff(url, circuitUntil);
                }

                var (result, statusCode) = await FetchProductAsync(url, cancellationToken);
                lastResult = result;
                lastStatusCode = statusCode;

                if (result.Status == KalamikCrawlStatus.Success ||
                    result.Status == KalamikCrawlStatus.Captcha ||
                    result.Status == KalamikCrawlStatus.Backoff)
                {
                    break;
                }

                if (result.Status == KalamikCrawlStatus.HttpError &&
                    statusCode.HasValue &&
                    Policy.IsRetryable(statusCode.Value) &&
                    attempt + 1 < KalamikPolicy.MaxTransientRetries)
                {
                    Policy.RecordRetry();
                    continue;
                }

                if (attempt + 1 >= options.RepeatCount + 1)
                {
                    break;
                }
            }

            return lastResult ?? KalamikCrawlResult.FromParseError(url, 0, "No attempt executed");
        }

        private async Task<(KalamikCrawlResult Result, HttpStatusCode? StatusCode)> FetchProductAsync(
            string url,
            CancellationToken cancellationToken)
        {
            if (IsCircuitBlocking(out var circuitUntil))
            {
                AbortRunDueToCaptcha(circuitUntil);
                return (KalamikCrawlResult.FromBackoff(url, circuitUntil), null);
            }

            var wait = await Policy.WaitForTurnAsync(KalamikRequestIntent.HtmlDocument, cancellationToken);
            if (!wait.CanProceed)
            {
                AbortRunDueToCaptcha(wait.CircuitUntil);
                return (KalamikCrawlResult.FromBackoff(url, wait.CircuitUntil), null);
            }

            Policy.RegisterAttempt();
            using var response = await GetAsync(url, cancellationToken);
            var statusCode = response.StatusCode;
            var body = await response.Content.ReadAsStringAsync(cancellationToken) ?? string.Empty;
            var bodyLength = body.Length;

            if (!response.IsSuccessStatusCode)
            {
                var retryable = Policy.IsRetryable(statusCode);
                Policy.RecordHttpFailure((int)statusCode, countTowardsCircuit: true, retryable);
                MaybeAbortDueToCircuit();
                Log.Warning("{Name}: URL: {Url} returned status {StatusCode}", GetThis(), url, statusCode);
                return (KalamikCrawlResult.FromHttpError(url, (int)statusCode, bodyLength, response.ReasonPhrase), statusCode);
            }

            var detection = Policy.DetectCaptcha(
                url,
                response.RequestMessage?.RequestUri?.AbsoluteUri,
                response.Content.Headers.ContentType?.MediaType,
                KalamikRequestIntent.HtmlDocument,
                body);

            if (detection.IsCaptcha)
            {
                var reason = detection.Reason ?? detection.Indicator ?? "captcha";
                Log.Warning("Kalamik CAPTCHA detected ({Severity}) for {Url}. Reason: {Reason}", detection.Severity, url, reason);
                return (HandleCaptchaResult(url, bodyLength, detection), statusCode);
            }

            var parsed = ParseProductHtml(url, body);
            if (parsed.Status == KalamikCrawlStatus.Success)
            {
                Policy.RecordSuccess();
            }
            else if (parsed.Status == KalamikCrawlStatus.Captcha)
            {
                Policy.RecordCaptcha("parser-detected", CaptchaSeverity.Soft);
            }
            else
            {
                Policy.RecordHttpFailure((int)statusCode, countTowardsCircuit: false, retryable: false);
            }

            return (parsed, statusCode);
        }

        private async Task<List<ProductShopViewModel>> BuildProductsAsync(
            string url,
            KalamikCrawlResult crawlResult,
            CancellationToken cancellationToken)
        {
            var products = new List<ProductShopViewModel>();

            if (crawlResult.ColorOptions.Count == 0)
            {
                products.Add(CreateBaseProduct(crawlResult, url));
                return products;
            }

            foreach (var color in crawlResult.ColorOptions)
            {
                if (IsRunAborted())
                {
                    return MapToProducts(KalamikCrawlResult.FromBackoff(url, GetCircuitUntil()), url);
                }

                var apiResult = await CallApiAsync(url, color.Id, cancellationToken);
                if (apiResult.Blocked)
                {
                    return MapToProducts(KalamikCrawlResult.FromCaptcha(url, crawlResult.RawHtmlLength), url);
                }

                var product = CreateBaseProduct(crawlResult, url);
                product.Color = color.Title;
                product.Warranty = string.IsNullOrWhiteSpace(apiResult.Warranty) ? product.Warranty : apiResult.Warranty;
                var price = apiResult.Price > 0 ? apiResult.Price : crawlResult.Price ?? 0;
                product.Price = (int)price;
                product.PriceWithDiscount = 0;
                product.PriceDiscountPercent = 0;
                product.PriceUnit = "IRT";
                if (crawlResult.Available.HasValue)
                {
                    product.Status = crawlResult.Available.Value ? "in-stock" : "out-of-stock";
                }
                products.Add(product);
            }

            return products;
        }

        private ProductShopViewModel CreateBaseProduct(KalamikCrawlResult crawlResult, string url)
        {
            var product = new ProductShopViewModel
            {
                Name = crawlResult.Title ?? string.Empty,
                EnName = crawlResult.EnglishTitle ?? string.Empty,
                Category = crawlResult.Category ?? string.Empty,
                Brand = crawlResult.Brand ?? string.Empty,
                Seller = Name,
                SellerLink = BaseUrl,
                DeliveryType = "Online",
                Link = url,
                Warranty = string.Empty,
                Price = crawlResult.Price ?? 0,
                PriceWithDiscount = 0,
                PriceDiscountPercent = 0,
                PriceUnit = "IRT",
                Color = string.Empty,
                IsInBox = true
            };

            if (crawlResult.Available.HasValue)
            {
                product.Status = crawlResult.Available.Value ? "in-stock" : "out-of-stock";
            }

            return product;
        }

        private List<ProductShopViewModel> MapToProducts(KalamikCrawlResult result, string url)
        {
            var products = new List<ProductShopViewModel>();
            if (result.Status == KalamikCrawlStatus.Success)
            {
                products.Add(CreateBaseProduct(result, url));
                return products;
            }

            var blockedProduct = new ProductShopViewModel
            {
                Name = result.Title ?? string.Empty,
                EnName = result.EnglishTitle ?? string.Empty,
                Category = result.Category ?? string.Empty,
                Brand = result.Brand ?? string.Empty,
                Seller = Name,
                SellerLink = BaseUrl,
                DeliveryType = "Online",
                Link = url,
                Warranty = string.Empty,
                Price = 0,
                PriceWithDiscount = 0,
                PriceDiscountPercent = 0,
                PriceUnit = "IRT",
                Color = string.Empty,
                Status = result.IsBlocked ? "blocked" : "error",
                IsInBox = true
            };
            products.Add(blockedProduct);
            return products;
        }

        private KalamikCrawlResult HandleCaptchaResult(string url, int rawHtmlLength, CaptchaDetectionResult detection)
        {
            ApplyCaptchaPolicy(detection);
            if (detection.Severity == CaptchaSeverity.Hard)
            {
                return KalamikCrawlResult.FromBackoff(url, GetCircuitUntil());
            }

            return KalamikCrawlResult.FromCaptcha(url, rawHtmlLength);
        }

        private void ApplyCaptchaPolicy(CaptchaDetectionResult detection)
        {
            var reason = detection.Reason ?? detection.Indicator ?? "captcha";
            Policy.RecordCaptcha(reason, detection.Severity);
            if (detection.Severity == CaptchaSeverity.Hard)
            {
                AbortRunDueToCaptcha();
            }
        }

        internal KalamikCrawlResult ParseProductHtml(string url, string html)
        {
            if (string.IsNullOrWhiteSpace(html))
            {
                return KalamikCrawlResult.FromParseError(url, 0, "Empty response body");
            }

            var detection = Policy.DetectCaptcha(url, url, "text/html", KalamikRequestIntent.HtmlDocument, html);
            if (detection.IsCaptcha)
            {
                return KalamikCrawlResult.FromCaptcha(url, html.Length);
            }

            try
            {
                var document = new HtmlDocument();
                document.LoadHtml(html);

                var jsonLd = ParseJsonLd(document);

                var title = GetFirstNonEmpty(
                    jsonLd?.Name,
                    ExtractInnerText(document, "//h1[contains(@class,'product-title')]"),
                    ExtractInnerText(document, "//div[contains(@class,'productPageSingle')]//span[contains(@class,'innerPageTitle')]"));

                var englishTitle = GetFirstNonEmpty(
                    jsonLd?.AlternateName,
                    ExtractInnerText(document, "//div[contains(@class,'productPageSingle')]//h2[contains(@class,'innerPageSubTitle')]"));

                var category = ExtractInnerText(document, "//div[contains(@class,'productPage__data--cat')]//a");
                var sku = GetFirstNonEmpty(
                    jsonLd?.Sku,
                    ExtractInnerText(document, "//div[contains(@class,'productPage__data--code')]//span[contains(@class,'code_product')]"));
                var brand = GetFirstNonEmpty(jsonLd?.Brand, ExtractBrand(document));
                var price = TryParsePrice(jsonLd?.Price) ?? TryExtractPriceFromPage(document);
                var available = DetermineAvailability(jsonLd?.Availability, price, document);
                var colors = ExtractColors(document);

                return KalamikCrawlResult.FromSuccess(
                    url,
                    title,
                    englishTitle,
                    category,
                    brand,
                    sku,
                    price,
                    available,
                    colors,
                    html.Length);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "{Name}: Parse error for Kalamik URL {Url}", GetThis(), url);
                return KalamikCrawlResult.FromParseError(url, html.Length, ex.Message);
            }
        }

        private static string? ExtractInnerText(HtmlDocument document, string xpath)
        {
            var node = document.DocumentNode.SelectSingleNode(xpath);
            return node != null ? WebUtility.HtmlDecode(node.InnerText).Trim() : null;
        }

        private static string GetFirstNonEmpty(params string?[] values)
        {
            foreach (var value in values)
            {
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }

            return string.Empty;
        }

        private static string ExtractBrand(HtmlDocument document)
        {
            var brandElement = document.DocumentNode.SelectSingleNode("//li[div[contains(@class,'stl_r')] and div[contains(@class,'stl_l')]]/div[contains(@class,'stl_l')]");
            return brandElement != null ? WebUtility.HtmlDecode(brandElement.InnerText).Trim() : string.Empty;
        }

        private static List<KalamikColorOption> ExtractColors(HtmlDocument document)
        {
            var colors = new List<KalamikColorOption>();
            var colorElements = document.DocumentNode.SelectNodes("//label[contains(@class,'colorBox__label')]//input[@type='radio']");
            if (colorElements == null)
            {
                return colors;
            }

            foreach (var colorElement in colorElements)
            {
                var color = new KalamikColorOption
                {
                    Title = WebUtility.HtmlDecode(colorElement.GetAttributeValue("data-title", string.Empty)).Trim(),
                    Id = colorElement.GetAttributeValue("data-val", string.Empty)
                };
                if (!string.IsNullOrWhiteSpace(color.Id))
                {
                    colors.Add(color);
                }
            }

            return colors;
        }

        private static bool? DetermineAvailability(string? availabilityFromJsonLd, int? price, HtmlDocument document)
        {
            if (!string.IsNullOrWhiteSpace(availabilityFromJsonLd))
            {
                if (availabilityFromJsonLd.Contains("instock", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (availabilityFromJsonLd.Contains("outofstock", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            var innerText = document.DocumentNode.InnerText;
            foreach (var keyword in OutOfStockIndicators)
            {
                if (innerText.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            var button = document.DocumentNode.SelectSingleNode("//button[contains(@class,'buy_link')]");
            if (button != null)
            {
                var classValue = button.GetAttributeValue("class", string.Empty);
                if (classValue.Contains("disabled", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }

            if (price.HasValue && price.Value > 0)
            {
                return true;
            }

            return null;
        }

        private static int? TryExtractPriceFromPage(HtmlDocument document)
        {
            var priceNode = document.DocumentNode.SelectSingleNode("//div[contains(@class,'productPage__item__price')]//span[contains(@class,'productPage__item__price--new')]/span");
            if (priceNode == null)
            {
                return null;
            }

            var priceText = WebUtility.HtmlDecode(priceNode.InnerText);
            return TryParsePrice(priceText);
        }

        private static int? TryParsePrice(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            var normalizedDigits = NormalizeDigits(raw);
            return int.TryParse(normalizedDigits, NumberStyles.Integer, CultureInfo.InvariantCulture, out var price) ? price : null;
        }

        private static string NormalizeDigits(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var english = value.PersianToEnglish();
            var digitsOnly = new string(english.Where(char.IsDigit).ToArray());
            return digitsOnly;
        }

        private static JsonLdProduct? ParseJsonLd(HtmlDocument document)
        {
            var scriptNodes = document.DocumentNode.SelectNodes("//script[@type='application/ld+json']");
            if (scriptNodes == null)
            {
                return null;
            }

            foreach (var script in scriptNodes)
            {
                var json = script.InnerText;
                if (string.IsNullOrWhiteSpace(json))
                {
                    continue;
                }

                try
                {
                    var token = JToken.Parse(json);
                    var productToken = FindProductNode(token);
                    if (productToken == null)
                    {
                        continue;
                    }

                    var offersToken = productToken["offers"];
                    var offer = offersToken switch
                    {
                        JArray arr when arr.Any() => arr.First(),
                        JObject obj => obj,
                        _ => null
                    };

                    var availability = offer?["availability"]?.ToString();
                    var price = offer?["price"]?.ToString();
                    var priceCurrency = offer?["priceCurrency"]?.ToString();

                    return new JsonLdProduct
                    {
                        Name = productToken.Value<string>("name"),
                        AlternateName = productToken.Value<string>("alternateName"),
                        Sku = productToken.Value<string>("sku"),
                        Price = price,
                        Availability = availability,
                        PriceCurrency = priceCurrency,
                        Brand = productToken.SelectToken("brand.name")?.ToString()
                    };
                }
                catch
                {
                }
            }

            return null;
        }

        private static JToken? FindProductNode(JToken token)
        {
            if (token == null)
            {
                return null;
            }

            if (token.Type == JTokenType.Object)
            {
                var typeToken = token["@type"];
                if (typeToken != null)
                {
                    if (typeToken.Type == JTokenType.String && typeToken.ToString().Equals("Product", StringComparison.OrdinalIgnoreCase))
                    {
                        return token;
                    }

                    if (typeToken.Type == JTokenType.Array && typeToken.Any(t => t.ToString().Equals("Product", StringComparison.OrdinalIgnoreCase)))
                    {
                        return token;
                    }
                }
            }

            foreach (var child in token.Children())
            {
                var found = FindProductNode(child);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private async Task<KalamikModel> CallApiAsync(string url, string colorId, CancellationToken cancellationToken)
        {
            var result = new KalamikModel
            {
                Price = 0,
                Warranty = string.Empty,
                Success = false
            };

            var apiUrl = $"{url}?attributesid=0&colorid={colorId}&ajax=ok&action=price_show";
            if (IsCircuitBlocking(out var circuitUntil))
            {
                AbortRunDueToCaptcha(circuitUntil);
                result.Blocked = true;
                result.FailureReason = "Circuit open";
                return result;
            }

            var wait = await Policy.WaitForTurnAsync(KalamikRequestIntent.HtmlDocument, cancellationToken);
            if (!wait.CanProceed)
            {
                AbortRunDueToCaptcha(wait.CircuitUntil);
                result.Blocked = true;
                result.FailureReason = wait.Reason;
                return result;
            }

            Policy.RegisterAttempt();
            try
            {
                using var response = await GetAsync(apiUrl, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    Policy.RecordHttpFailure((int)response.StatusCode, countTowardsCircuit: true, retryable: Policy.IsRetryable(response.StatusCode));
                    MaybeAbortDueToCircuit();
                    result.FailureReason = $"HTTP {(int)response.StatusCode}";
                    return result;
                }

                var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
                var detection = Policy.DetectCaptcha(apiUrl, response.RequestMessage?.RequestUri?.AbsoluteUri, response.Content.Headers.ContentType?.MediaType, KalamikRequestIntent.HtmlDocument, responseBody);
                if (detection.IsCaptcha)
                {
                    var reason = detection.Reason ?? detection.Indicator ?? "captcha";
                    Log.Warning("Kalamik CAPTCHA detected ({Severity}) during price fetch (color {ColorId}). Url: {Url}. Reason: {Reason}", detection.Severity, colorId, apiUrl, reason);
                    ApplyCaptchaPolicy(detection);
                    result.Blocked = true;
                    result.FailureReason = reason;
                    return result;
                }

                var htmlDocument = new HtmlDocument();
                htmlDocument.LoadHtml(responseBody);

                var warrantyElement = htmlDocument.DocumentNode.SelectSingleNode("//div[contains(@class,'product-price-load-show')]//select[@id='attr']/option");
                if (warrantyElement != null)
                {
                    result.Warranty = warrantyElement.InnerText.Trim();
                }

                var priceElement = htmlDocument.DocumentNode.SelectSingleNode("//div[contains(@class,'product-price-load-show')]//div[contains(@class,'productPage__item__price')]//span[contains(@class,'productPage__item__price--new')]/span");
                if (priceElement != null)
                {
                    var priceText = WebUtility.HtmlDecode(priceElement.InnerText);
                    var parsedPrice = TryParsePrice(priceText);
                    if (parsedPrice.HasValue)
                    {
                        result.Price = parsedPrice.Value;
                    }
                }

                result.Success = result.Price > 0;
                Policy.RecordSuccess();
            }
            catch (Exception ex)
            {
                Log.Error(ex, "{Name}: Error fetching Kalamik color price {Url}", GetThis(), apiUrl);
                Policy.RecordHttpFailure(0, countTowardsCircuit: true, retryable: true);
                MaybeAbortDueToCircuit();
                result.FailureReason = ex.Message;
            }

            return result;
        }

        private bool IsCircuitBlocking(out DateTimeOffset? until)
        {
            lock (_abortLock)
            {
                if (_runAborted)
                {
                    until = GetCircuitUntilUnlocked();
                    return true;
                }
            }

            if (Policy.TryGetCircuitState(out var circuitUntil, out _))
            {
                until = circuitUntil;
                return true;
            }

            until = null;
            return false;
        }

        private DateTimeOffset? GetCircuitUntil()
        {
            lock (_abortLock)
            {
                return GetCircuitUntilUnlocked();
            }
        }

        private DateTimeOffset? GetCircuitUntilUnlocked()
        {
            if (Policy.TryGetCircuitState(out var until, out _))
            {
                return until;
            }

            return null;
        }

        private bool IsRunAborted()
        {
            lock (_abortLock)
            {
                return _runAborted;
            }
        }

        private void AbortRunDueToCaptcha(DateTimeOffset? until = null)
        {
            lock (_abortLock)
            {
                _runAborted = true;
                if (_circuitLogEmitted)
                {
                    return;
                }

                until ??= GetCircuitUntilUnlocked() ?? DateTimeOffset.UtcNow;
                Log.Warning("Kalamik aborted due to CAPTCHA; circuit open until {Utc}", until.Value.ToString("O", CultureInfo.InvariantCulture));
                _circuitLogEmitted = true;
            }
        }

        private void MaybeAbortDueToCircuit()
        {
            if (Policy.TryGetCircuitState(out var until, out _) && until > DateTimeOffset.UtcNow)
            {
                AbortRunDueToCaptcha(until);
            }
        }

        internal void ResetAbortStateForTesting()
        {
            lock (_abortLock)
            {
                _runAborted = false;
                _circuitLogEmitted = false;
            }
        }

        private static HttpClientHandler CreateHandler()
        {
            return new HttpClientHandler
            {
                CookieContainer = CookieContainer,
                UseCookies = true,
                AutomaticDecompression = DecompressionMethods.Brotli | DecompressionMethods.GZip | DecompressionMethods.Deflate,
                AllowAutoRedirect = true
            };
        }

        private static HttpClient CreateHttpClient(HttpMessageHandler handler)
        {
            EnsureLanguageCookie();

            var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(60)
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd(DefaultUserAgent);
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
            client.DefaultRequestHeaders.AcceptEncoding.Clear();
            client.DefaultRequestHeaders.AcceptEncoding.ParseAdd("gzip");
            client.DefaultRequestHeaders.AcceptEncoding.ParseAdd("deflate");
            client.DefaultRequestHeaders.AcceptEncoding.ParseAdd("br");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "fa-IR,fa;q=0.9,en-US;q=0.8,en;q=0.7");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Connection", "keep-alive");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Upgrade-Insecure-Requests", "1");
            client.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue { NoCache = false };
            return client;
        }

        private static void EnsureLanguageCookie()
        {
            try
            {
                var uri = new Uri(BaseAddress);
                var cookies = CookieContainer.GetCookies(uri);
                var hasLang = cookies.Any(c => c.Name.Equals("site_lang", StringComparison.OrdinalIgnoreCase));
                if (!hasLang)
                {
                    CookieContainer.Add(new Cookie("site_lang", "fa", "/", ".kalamik.com"));
                }
            }
            catch
            {
            }
        }

        private static async Task<HttpResponseMessage> GetAsync(string url, CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Referrer ??= new Uri(BaseAddress);
            return await SendAsync(request, cancellationToken);
        }

        private static async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Semaphore.WaitAsync(cancellationToken);
            try
            {
                return await HttpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
            }
            finally
            {
                Semaphore.Release();
            }
        }

        internal static IDisposable UseHttpClientForTesting(HttpClient client)
        {
            return new HttpClientScope(client);
        }

        private sealed class HttpClientScope : IDisposable
        {
            private readonly HttpClient _previousClient;
            private bool _disposed;

            public HttpClientScope(HttpClient newClient)
            {
                lock (HttpClientLock)
                {
                    _previousClient = HttpClient;
                    HttpClient = newClient;
                }
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                lock (HttpClientLock)
                {
                    HttpClient = _previousClient;
                }

                _disposed = true;
            }
        }

        private class JsonLdProduct
        {
            public string? Name { get; set; }

            public string? AlternateName { get; set; }

            public string? Sku { get; set; }

            public string? Price { get; set; }

            public string? Availability { get; set; }

            public string? PriceCurrency { get; set; }

            public string? Brand { get; set; }
        }
    }
}
