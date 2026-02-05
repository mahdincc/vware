using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Base;
using Crawler.Infrastructure;
using Crawler.Infrastructure.Policies;
using Crawler.Interfaces;
using Crawler.Models.Shops;
using Domains.Enums;
using Domains.Models.Crawler;
using Domains.ViewModels;
using GiliX.Common;
using HtmlAgilityPack;
using Newtonsoft.Json.Linq;
using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Serilog;

namespace Crawler.Providers
{
    public class KalamikProvider : BaseProvider, IShopFactory, ICancellableShopFactory
    {
        private const string BaseAddress = "https://www.kalamik.com/";

        // User-Agent rotation pool - helps avoid fingerprinting after session clear
        private static readonly string[] UserAgentPool =
        {
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:133.0) Gecko/20100101 Firefox/133.0",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:132.0) Gecko/20100101 Firefox/132.0",
            "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
            "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Safari/605.1.15"
        };

        private static int _userAgentIndex;
        private static readonly object _userAgentLock = new();

        private static string GetNextUserAgent()
        {
            lock (_userAgentLock)
            {
                var ua = UserAgentPool[_userAgentIndex];
                _userAgentIndex = (_userAgentIndex + 1) % UserAgentPool.Length;
                return ua;
            }
        }

        private static string CurrentUserAgent
        {
            get
            {
                lock (_userAgentLock)
                {
                    return UserAgentPool[_userAgentIndex];
                }
            }
        }

        private static readonly KalamikPolicy Policy = KalamikPolicy.Shared;
        private static readonly CookieContainer CookieContainer = new();
        private static readonly HttpClientHandler HttpHandler = CreateHandler();
        private static readonly object HttpClientLock = new();
        private static HttpClient HttpClient = CreateHttpClient(HttpHandler);
        private static readonly SemaphoreSlim Semaphore = new(1, 1);
        private static readonly SemaphoreSlim SitemapProbeLock = new(1, 1);
        private static readonly Uri SitemapUri = new($"{BaseAddress}sitemap.xml");
        private readonly object _warmupLock = new();
        private readonly Random _random = new();
        private DateTimeOffset _lastWarmupAt = DateTimeOffset.MinValue;
        private static readonly AsyncLocal<KalamikVariantPreferences?> VariantPreferenceContext = new();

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

        public IKalamikTelemetrySink? TelemetrySink { get; set; }

        public KalamikProviderBehavior Behavior { get; set; } = KalamikProviderBehavior.Default;

        internal bool HasReusableCookies => CookieContainer.Count > 0;

        /// <summary>
        /// Resets the circuit breaker and clears the session.
        /// Call this before crawling to bypass CAPTCHA cooldown periods.
        /// </summary>
        public static void ResetCircuitBreaker()
        {
            Policy.ResetForTesting();
            ClearSession();
            Log.Information("Kalamik circuit breaker reset and session cleared.");
        }

        /// <summary>
        /// Clears all cookies and forces a fresh session with rotated User-Agent.
        /// Called automatically when circuit breaker reopens after CAPTCHA-induced pause.
        /// </summary>
        public static void ClearSession()
        {
            lock (HttpClientLock)
            {
                try
                {
                    // Get all cookies for kalamik.com and remove them
                    var uri = new Uri(BaseAddress);
                    var cookies = CookieContainer.GetCookies(uri);
                    foreach (System.Net.Cookie cookie in cookies)
                    {
                        cookie.Expired = true;
                    }

                    // Rotate to next User-Agent to avoid fingerprinting
                    var newUserAgent = GetNextUserAgent();

                    // Recreate HTTP client with fresh cookies and new User-Agent
                    var oldClient = HttpClient;
                    HttpClient = CreateHttpClient(HttpHandler);
                    Log.Information(
                        "Kalamik session cleared - rotated to User-Agent: {UserAgent}",
                        newUserAgent.Length > 50 ? newUserAgent[..50] + "..." : newUserAgent);
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Error clearing Kalamik session cookies");
                }
            }
        }

        private void CheckAndClearSessionIfNeeded()
        {
            if (Policy.ConsumeSessionRefreshFlag())
            {
                ClearSession();
                lock (_warmupLock)
                {
                    _lastWarmupAt = DateTimeOffset.MinValue; // Force warmup after session clear
                }
            }
        }

        public IDisposable PushVariantPreferences(KalamikVariantPreferences? preferences)
        {
            return new VariantPreferenceScope(preferences);
        }

        private KalamikVariantPreferences? CurrentVariantPreferences => VariantPreferenceContext.Value;

        private KalamikProviderBehavior ResolveBehavior() => Behavior ?? KalamikProviderBehavior.Default;

        internal CrawlerOptions CreateRunOptions() => NormalizeOptions(Options);

        public Task<List<ProductShopViewModel>> GetDataAsync(string url)
        {
            return GetDataAsync(url, CancellationToken.None);
        }

        public async Task<List<ProductShopViewModel>> GetDataAsync(string url, CancellationToken cancellationToken)
        {
            var requestedMethod = Options?.Method ?? CrawlerMethod.HtmlAgilityPack;
            var options = CreateRunOptions();
            return requestedMethod == CrawlerMethod.Selenium
                ? await GetDataSeleniumAsync(url, options)
                : await GetDataHtmlAgilityPackAsync(url, options, cancellationToken);
        }

        public List<ProductShopViewModel> ParseHtmlSnapshot(string url, string html)
        {
            var parsed = ParseProductHtml(url, html);
            return MapToProducts(parsed, url);
        }

        private async Task<List<ProductShopViewModel>> GetDataSeleniumAsync(string url, CrawlerOptions options)
        {
            var normalizedUrl = Policy.NormalizeUrl(url);
            var showBrowser = options.ShowChrome;
            // Use pooled driver for headless mode (automation), fresh driver for manual CAPTCHA solving
            var usePooledDriver = !showBrowser;
            var driver = usePooledDriver
                ? StealthChromeFactory.GetOrCreatePooled(headless: true, showWindow: false)
                : StealthChromeFactory.Create(headless: false, showWindow: true);

            if (driver == null)
            {
                Log.Error("Kalamik: Failed to create stealth Chrome driver");
                return new List<ProductShopViewModel>
                {
                    new()
                    {
                        Status = "error",
                        Link = url,
                        Seller = Name,
                        SellerLink = BaseUrl
                    }
                };
            }

            try
            {
                Log.Information("Kalamik: Starting Selenium crawl for {Url}", normalizedUrl);

                // Navigate to the page
                driver.Navigate().GoToUrl(normalizedUrl);

                // Initial delay to let page load
                await StealthChromeFactory.HumanDelay(2000, 4000);

                // Check for CAPTCHA - but only if product content is NOT present
                // Many sites include reCAPTCHA scripts even when not actively showing a challenge
                var pageSource = driver.PageSource;
                var hasProductContent = pageSource.Contains("productPage") ||
                                        pageSource.Contains("product-title") ||
                                        pageSource.Contains("productPageSingle");
                var hasRecaptchaChallenge = pageSource.Contains("g-recaptcha") &&
                                            (pageSource.Contains("recaptcha-checkbox") ||
                                             pageSource.Contains("rc-anchor") ||
                                             pageSource.Contains("recaptcha-token"));

                // Only consider it a CAPTCHA if we see the challenge AND don't have product content
                var isCaptchaPage = hasRecaptchaChallenge && !hasProductContent;

                if (isCaptchaPage)
                {
                    if (showBrowser)
                    {
                        Log.Warning("Kalamik: CAPTCHA detected. Please solve it manually in the browser window.");

                        // Wait for user to solve CAPTCHA (up to 2 minutes)
                        var waitStart = DateTime.UtcNow;
                        var maxWait = TimeSpan.FromMinutes(2);

                        while (DateTime.UtcNow - waitStart < maxWait)
                        {
                            await Task.Delay(2000);
                            pageSource = driver.PageSource;

                            // Check if product content is now available (CAPTCHA solved or wasn't blocking)
                            var hasProduct = pageSource.Contains("productPage") ||
                                             pageSource.Contains("product-title") ||
                                             pageSource.Contains("productPageSingle");
                            if (hasProduct)
                            {
                                Log.Information("Kalamik: Product page is now accessible. Continuing...");
                                break;
                            }
                        }

                        // Re-check after wait - only fail if we still don't have product content
                        pageSource = driver.PageSource;
                        var hasProductFinal = pageSource.Contains("productPage") ||
                                              pageSource.Contains("product-title") ||
                                              pageSource.Contains("productPageSingle");
                        if (!hasProductFinal)
                        {
                            Log.Warning("Kalamik: CAPTCHA was not solved within timeout");
                            return CreateBlockedProducts(url, "captcha-timeout");
                        }
                    }
                    else
                    {
                        Log.Warning("Kalamik: CAPTCHA detected in headless mode. Try with --showChrome true for manual solving.");
                        return CreateBlockedProducts(url, "captcha-detected");
                    }
                }

                // Simulate human behavior
                await StealthChromeFactory.HumanScroll(driver);
                await StealthChromeFactory.HumanDelay(500, 1500);

                // Get final page source
                var html = driver.PageSource;

                // Parse using existing HTML parser
                var crawlResult = ParseProductHtml(normalizedUrl, html);

                if (crawlResult.Status != KalamikCrawlStatus.Success)
                {
                    Log.Warning("Kalamik Selenium: Parse failed for {Url}. Status={Status}", normalizedUrl, crawlResult.Status);
                    return MapToProducts(crawlResult, normalizedUrl);
                }

                // Build products (variant handling)
                return await BuildProductsSeleniumAsync(driver, normalizedUrl, crawlResult, options);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Kalamik: Selenium crawl failed for {Url}", url);
                return CreateBlockedProducts(url, ex.Message);
            }
            finally
            {
                // Only quit the driver if it's not pooled (i.e., showBrowser mode with fresh driver)
                if (!usePooledDriver)
                {
                    try
                    {
                        driver.Quit();
                    }
                    catch
                    {
                        // Ignore quit errors
                    }
                }
            }
        }

        private async Task<List<ProductShopViewModel>> BuildProductsSeleniumAsync(
            OpenQA.Selenium.Chrome.ChromeDriver driver,
            string url,
            KalamikCrawlResult crawlResult,
            CrawlerOptions options)
        {
            var products = new List<ProductShopViewModel>();
            var preferences = CurrentVariantPreferences;

            if (crawlResult.ColorOptions.Count == 0)
            {
                products.Add(CreateBaseProduct(crawlResult, url));
                return products;
            }

            // For Selenium, we click on color options to get variant prices
            foreach (var color in crawlResult.ColorOptions)
            {
                try
                {
                    // Try to click the color option
                    var colorSelector = $"//input[@type='radio' and @data-val='{color.Id}']";
                    var colorElements = driver.FindElements(By.XPath(colorSelector));

                    if (colorElements.Count > 0)
                    {
                        var colorElement = colorElements[0];
                        var parentLabel = colorElement.FindElement(By.XPath("./.."));

                        // Click via JavaScript to avoid interception issues
                        driver.ExecuteScript("arguments[0].click();", parentLabel);
                        await StealthChromeFactory.HumanDelay(1000, 2000);

                        // Wait for price to update
                        var wait = new WebDriverWait(driver, TimeSpan.FromSeconds(5));
                        try
                        {
                            wait.Until(d =>
                            {
                                var priceEl = d.FindElements(By.CssSelector(".product-price-load-show .productPage__item__price--new span"));
                                return priceEl.Count > 0 && !string.IsNullOrWhiteSpace(priceEl[0].Text);
                            });
                        }
                        catch (WebDriverTimeoutException)
                        {
                            // Continue with what we have
                        }

                        // Extract price from page
                        var priceElements = driver.FindElements(By.CssSelector(".product-price-load-show .productPage__item__price--new span"));
                        var price = 0;
                        if (priceElements.Count > 0)
                        {
                            var priceText = priceElements[0].Text;
                            var parsed = TryParsePrice(priceText);
                            if (parsed.HasValue)
                            {
                                price = parsed.Value;
                            }
                        }

                        // Fall back to JSON-LD price if variant price not found
                        if (price <= 0 && crawlResult.Price.HasValue)
                        {
                            price = crawlResult.Price.Value;
                        }

                        var product = CreateBaseProduct(crawlResult, url);
                        product.Color = color.Title;
                        product.Price = price;
                        product.PriceUnit = "IRT";

                        if (price <= 0)
                        {
                            Log.Warning("Kalamik Selenium: No price for {Url} color={Color}", url, color.Title);
                        }

                        products.Add(product);
                    }
                    else
                    {
                        // Color element not found, use base product with color name
                        var product = CreateBaseProduct(crawlResult, url);
                        product.Color = color.Title;
                        products.Add(product);
                    }
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Kalamik Selenium: Error getting variant for color {Color}", color.Title);
                    var product = CreateBaseProduct(crawlResult, url);
                    product.Color = color.Title;
                    products.Add(product);
                }

                // Small delay between variants
                await StealthChromeFactory.HumanDelay(300, 800);
            }

            // If no products were added, add base product
            if (products.Count == 0)
            {
                products.Add(CreateBaseProduct(crawlResult, url));
            }

            return products;
        }

        private List<ProductShopViewModel> CreateBlockedProducts(string url, string reason)
        {
            return new List<ProductShopViewModel>
            {
                new()
                {
                    Status = "blocked",
                    Link = url,
                    Seller = Name,
                    SellerLink = BaseUrl,
                    Name = string.Empty,
                    Price = 0,
                    PriceUnit = "IRT"
                }
            };
        }

        private async Task<List<ProductShopViewModel>> GetDataHtmlAgilityPackAsync(string url, CrawlerOptions options, CancellationToken cancellationToken = default)
        {
            var normalizedUrl = Policy.NormalizeUrl(url);
            var warmupFailure = await EnsureWarmupSequenceAsync(normalizedUrl, cancellationToken);
            if (warmupFailure != null)
            {
                return MapToProducts(warmupFailure, normalizedUrl);
            }

            var crawlResult = await CrawlProductCoreAsync(normalizedUrl, options, cancellationToken);
            if (crawlResult.Status != KalamikCrawlStatus.Success)
            {
                return MapToProducts(crawlResult, normalizedUrl);
            }

            return await BuildProductsAsync(normalizedUrl, crawlResult, cancellationToken);
        }

        internal Task<KalamikCrawlResult> CrawlProductCoreAsync(string url, CrawlerOptions options, CancellationToken cancellationToken)
        {
            return CrawlAsync(url, KalamikUrlKind.Product, options, cancellationToken);
        }

        private async Task<KalamikCrawlResult?> EnsureWarmupSequenceAsync(string normalizedProductUrl, CancellationToken cancellationToken)
        {
            // Check if session refresh is needed (after circuit breaker cooldown from CAPTCHA)
            CheckAndClearSessionIfNeeded();

            var behavior = ResolveBehavior();
            if (!behavior.EnableWarmup)
            {
                return null;
            }

            var hasWarmupTargets = (behavior.WarmupUrls?.Count ?? 0) > 0 || (behavior.ListUrls?.Count ?? 0) > 0;
            if (!hasWarmupTargets)
            {
                return null;
            }

            var now = DateTimeOffset.UtcNow;
            var shouldRun = false;
            lock (_warmupLock)
            {
                shouldRun = now - _lastWarmupAt >= behavior.WarmupReuseWindow;
            }

            if (!shouldRun)
            {
                return null;
            }

            KalamikCrawlResult? failure = null;

            foreach (var url in behavior.WarmupUrls ?? Array.Empty<string>())
            {
                var trimmed = url?.Trim();
                if (string.IsNullOrWhiteSpace(trimmed))
                {
                    continue;
                }

                var result = await CrawlWarmupAsync(trimmed, KalamikUrlKind.WarmUp, cancellationToken);
                if (result.Status != KalamikCrawlStatus.Success)
                {
                    failure = CloneWarmupFailure(result, normalizedProductUrl, "warmup");
                    break;
                }
            }

            if (failure == null && behavior.EnableListTraversal)
            {
                foreach (var listUrl in behavior.ListUrls ?? Array.Empty<string>())
                {
                    var trimmed = listUrl?.Trim();
                    if (string.IsNullOrWhiteSpace(trimmed))
                    {
                        continue;
                    }

                    var result = await CrawlWarmupAsync(trimmed, KalamikUrlKind.List, cancellationToken);
                    if (result.Status != KalamikCrawlStatus.Success)
                    {
                        failure = CloneWarmupFailure(result, normalizedProductUrl, "list");
                        break;
                    }
                }
            }

            if (failure == null)
            {
                lock (_warmupLock)
                {
                    _lastWarmupAt = now;
                }
            }

            return failure;
        }

        internal Task<KalamikCrawlResult> CrawlWarmupAsync(string url, KalamikUrlKind kind, CancellationToken cancellationToken)
        {
            var options = CreateRunOptions();
            return CrawlAsync(url, kind, options, cancellationToken);
        }

        private static KalamikCrawlResult CloneWarmupFailure(KalamikCrawlResult source, string normalizedProductUrl, string phase)
        {
            return new KalamikCrawlResult
            {
                Status = source.Status,
                Url = normalizedProductUrl,
                ErrorMessage = string.IsNullOrWhiteSpace(source.ErrorMessage)
                    ? $"Kalamik {phase} request blocked."
                    : source.ErrorMessage,
                RawHtmlLength = source.RawHtmlLength
            };
        }

        private async Task<KalamikCrawlResult> CrawlAsync(
            string url,
            KalamikUrlKind kind,
            CrawlerOptions options,
            CancellationToken cancellationToken)
        {
            var behavior = ResolveBehavior();
            if (behavior.EnableSitemapDiscovery)
            {
                await EnsureSitemapPreferenceAsync(cancellationToken);
            }

            var normalizedUrl = Policy.NormalizeUrl(url);
            if (!Policy.IsUrlAllowed(normalizedUrl, kind))
            {
                var scopeMessage = kind == KalamikUrlKind.Product ? "URL out of scope" : $"URL out of scope for {kind}";
                Log.Warning("Kalamik URL {Url} is outside the allowed scope for {Kind}; skipping.", normalizedUrl, kind);
                return KalamikCrawlResult.FromParseError(normalizedUrl, 0, scopeMessage);
            }

            var result = kind == KalamikUrlKind.Product
                ? await FetchProductWithRetriesAsync(normalizedUrl, options, cancellationToken)
                : await FetchWarmupAsync(normalizedUrl, kind, cancellationToken);

            Policy.LogSummaryIfIdle();
            return result;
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

        private async Task<KalamikCrawlResult> FetchWarmupAsync(string url, KalamikUrlKind kind, CancellationToken cancellationToken)
        {
            var stopwatch = Stopwatch.StartNew();
            if (IsCircuitBlocking(out var circuitUntil))
            {
                stopwatch.Stop();
                var backoff = KalamikCrawlResult.FromBackoff(url, circuitUntil);
                EmitTelemetry(backoff, kind, stopwatch.Elapsed, null, attempt: 1);
                return backoff;
            }

            var wait = await Policy.WaitForTurnAsync(KalamikRequestIntent.HtmlDocument, cancellationToken);
            if (!wait.CanProceed)
            {
                stopwatch.Stop();
                var blocked = KalamikCrawlResult.FromBackoff(url, wait.CircuitUntil);
                EmitTelemetry(blocked, kind, stopwatch.Elapsed, null, attempt: 1);
                return blocked;
            }

            Policy.RegisterAttempt();
            try
            {
                using var response = await GetAsync(url, cancellationToken);
                var statusCode = response.StatusCode;
                var body = await response.Content.ReadAsStringAsync(cancellationToken) ?? string.Empty;
                var bodyLength = body.Length;

                KalamikCrawlResult result;
                if (!response.IsSuccessStatusCode)
                {
                    var retryable = Policy.IsRetryable(statusCode);
                    Policy.RecordHttpFailure((int)statusCode, countTowardsCircuit: true, retryable);
                    result = KalamikCrawlResult.FromHttpError(url, (int)statusCode, bodyLength, response.ReasonPhrase);
                }
                else
                {
                    var detection = Policy.DetectCaptcha(
                        url,
                        response.RequestMessage?.RequestUri?.AbsoluteUri,
                        response.Content.Headers.ContentType?.MediaType,
                        KalamikRequestIntent.HtmlDocument,
                        body);

                    if (detection.IsCaptcha)
                    {
                        result = HandleCaptchaResult(url, bodyLength, detection);
                    }
                    else
                    {
                        Policy.RecordSuccess();
                        result = KalamikCrawlResult.FromWarmupSuccess(url, bodyLength);
                    }
                }

                stopwatch.Stop();
                EmitTelemetry(result, kind, stopwatch.Elapsed, statusCode, attempt: 1);
                return result;
            }
            catch (Exception ex)
            {
                Policy.RecordHttpFailure(0, countTowardsCircuit: false, retryable: false);
                Log.Warning(ex, "Kalamik warm-up request failed for {Url}", url);
                var result = KalamikCrawlResult.FromParseError(url, 0, ex.Message);
                stopwatch.Stop();
                EmitTelemetry(result, kind, stopwatch.Elapsed, null, attempt: 1);
                return result;
            }
        }

        private async Task<KalamikCrawlResult> FetchProductWithRetriesAsync(
            string url,
            CrawlerOptions options,
            CancellationToken cancellationToken)
        {
            KalamikCrawlResult? lastResult = null;
            HttpStatusCode? lastStatusCode = null;
            var attemptLimit = Math.Max(1, Math.Min(options.RepeatCount + 1, KalamikPolicy.MaxProductAttempts));

            for (var attempt = 0; attempt < attemptLimit; attempt++)
            {
                var (result, statusCode) = await FetchProductAsync(url, attempt + 1, cancellationToken);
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
                    attempt + 1 < attemptLimit)
                {
                    Policy.RecordRetry();
                    continue;
                }
            }

            return lastResult ?? KalamikCrawlResult.FromParseError(url, 0, "No attempt executed");
        }

        private async Task<(KalamikCrawlResult Result, HttpStatusCode? StatusCode)> FetchProductAsync(
            string url,
            int attempt,
            CancellationToken cancellationToken)
        {
            var stopwatch = Stopwatch.StartNew();
            if (IsCircuitBlocking(out var circuitUntil))
            {
                stopwatch.Stop();
                var backoff = KalamikCrawlResult.FromBackoff(url, circuitUntil);
                EmitTelemetry(backoff, KalamikUrlKind.Product, stopwatch.Elapsed, null, attempt);
                return (backoff, null);
            }

            var wait = await Policy.WaitForTurnAsync(KalamikRequestIntent.HtmlDocument, cancellationToken);
            if (!wait.CanProceed)
            {
                stopwatch.Stop();
                var blocked = KalamikCrawlResult.FromBackoff(url, wait.CircuitUntil);
                EmitTelemetry(blocked, KalamikUrlKind.Product, stopwatch.Elapsed, null, attempt);
                return (blocked, null);
            }

            Policy.RegisterAttempt();
            try
            {
                using var response = await GetAsync(url, cancellationToken);
                var statusCode = response.StatusCode;
                var body = await response.Content.ReadAsStringAsync(cancellationToken) ?? string.Empty;
                var bodyLength = body.Length;

                KalamikCrawlResult result;
                if (!response.IsSuccessStatusCode)
                {
                    var retryable = Policy.IsRetryable(statusCode);
                    Policy.RecordHttpFailure((int)statusCode, countTowardsCircuit: true, retryable);
                    Log.Warning("{Name}: URL: {Url} returned status {StatusCode}", GetThis(), url, statusCode);
                    result = KalamikCrawlResult.FromHttpError(url, (int)statusCode, bodyLength, response.ReasonPhrase);
                }
                else
                {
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
                        result = HandleCaptchaResult(url, bodyLength, detection);
                    }
                    else
                    {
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

                        result = parsed;
                    }
                }

                stopwatch.Stop();
                EmitTelemetry(result, KalamikUrlKind.Product, stopwatch.Elapsed, statusCode, attempt);
                return (result, statusCode);
            }
            catch (Exception ex)
            {
                Policy.RecordHttpFailure(0, countTowardsCircuit: false, retryable: false);
                Log.Warning(ex, "Kalamik request failed for {Url}", url);
                var result = KalamikCrawlResult.FromParseError(url, 0, ex.Message);
                stopwatch.Stop();
                EmitTelemetry(result, KalamikUrlKind.Product, stopwatch.Elapsed, null, attempt);
                return (result, null);
            }
        }

        private async Task<List<ProductShopViewModel>> BuildProductsAsync(
            string url,
            KalamikCrawlResult crawlResult,
            CancellationToken cancellationToken)
        {
            var products = new List<ProductShopViewModel>();
            var behavior = ResolveBehavior();
            var preferences = CurrentVariantPreferences;

            if (crawlResult.ColorOptions.Count == 0)
            {
                products.Add(CreateBaseProduct(crawlResult, url));
                return products;
            }

            var targetColors = SelectVariantTargets(crawlResult.ColorOptions, behavior.VariantMode, preferences?.DesiredColorTitle);
            if (targetColors.Count == 0)
            {
                products.Add(CreateBaseProduct(crawlResult, url));
                return products;
            }

            for (var index = 0; index < targetColors.Count; index++)
            {
                var color = targetColors[index];
                var apiResult = await CallApiAsync(url, color, preferences, cancellationToken);
                if (apiResult.Blocked)
                {
                    return MapToProducts(KalamikCrawlResult.FromCaptcha(url, crawlResult.RawHtmlLength), url);
                }

                var product = CreateBaseProduct(crawlResult, url);
                product.Color = color.Title;
                product.Warranty = string.IsNullOrWhiteSpace(apiResult.Warranty) ? product.Warranty : apiResult.Warranty;

                // Use API price if available, otherwise fall back to JSON-LD price from initial page load
                var price = apiResult.Price > 0 ? apiResult.Price : crawlResult.Price ?? 0;
                if (price <= 0 && crawlResult.Price.HasValue && crawlResult.Price.Value > 0)
                {
                    // Extra fallback: if API returned 0 but we have JSON-LD price, use it
                    price = crawlResult.Price.Value;
                    Log.Debug("Kalamik: Using JSON-LD price {Price} as fallback for color {Color}", price, color.Title);
                }

                product.Price = (int)price;
                product.PriceWithDiscount = 0;
                product.PriceDiscountPercent = 0;
                product.PriceUnit = "IRT";
                if (crawlResult.Available.HasValue)
                {
                    product.Status = crawlResult.Available.Value ? "in-stock" : "out-of-stock";
                }

                if (price <= 0)
                {
                    Log.Warning("Kalamik: No price found for {Url} color={Color}. API price={ApiPrice}, JSON-LD price={JsonLdPrice}",
                        url, color.Title, apiResult.Price, crawlResult.Price);
                }

                products.Add(product);

                if (behavior.VariantMode == KalamikVariantMode.All && index + 1 < targetColors.Count)
                {
                    await DelayBetweenVariantsAsync(behavior, cancellationToken);
                }
            }

            return products;
        }

        private static IReadOnlyList<KalamikColorOption> SelectVariantTargets(
            IReadOnlyList<KalamikColorOption> options,
            KalamikVariantMode mode,
            string? desiredColorTitle)
        {
            if (options == null || options.Count == 0)
            {
                return Array.Empty<KalamikColorOption>();
            }

            if (mode == KalamikVariantMode.All)
            {
                return options;
            }

            var preferred = KalamikVariantUtils.FindPreferredColor(options, desiredColorTitle);
            if (preferred != null)
            {
                return new[] { preferred };
            }

            var selected = options.FirstOrDefault(o => o.IsDefault) ?? options[0];
            return new[] { selected };
        }

        private async Task DelayBetweenVariantsAsync(KalamikProviderBehavior behavior, CancellationToken cancellationToken)
        {
            if (behavior.VariantDelayMax <= TimeSpan.Zero)
            {
                return;
            }

            var min = behavior.VariantDelayMin < TimeSpan.Zero ? TimeSpan.Zero : behavior.VariantDelayMin;
            var max = behavior.VariantDelayMax < min ? min : behavior.VariantDelayMax;
            if (max <= TimeSpan.Zero)
            {
                return;
            }

            var baseMs = min.TotalMilliseconds;
            var jitterMs = max.TotalMilliseconds - min.TotalMilliseconds;
            var delayMs = jitterMs > 1d ? baseMs + (_random.NextDouble() * jitterMs) : baseMs;
            var delay = TimeSpan.FromMilliseconds(delayMs);
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, cancellationToken);
            }
        }

        private void EmitTelemetry(
            KalamikCrawlResult result,
            KalamikUrlKind kind,
            TimeSpan duration,
            HttpStatusCode? statusCode,
            int attempt,
            string? color = null,
            string? warranty = null,
            int? warrantyMonths = null,
            string? variantId = null,
            decimal? overridePrice = null)
        {
            var sink = TelemetrySink;
            if (sink == null)
            {
                return;
            }

            var snapshot = Policy.CaptureHostState();
            var packet = new KalamikTelemetryPacket
            {
                Timestamp = DateTimeOffset.UtcNow,
                Kind = kind,
                Outcome = MapOutcome(result),
                Url = result.Url,
                Duration = duration,
                CookieReuse = HasReusableCookies,
                HostState = snapshot,
                Attempt = attempt,
                StatusCode = statusCode,
                Message = result.ErrorMessage,
                Price = overridePrice ?? (result.Price.HasValue ? result.Price.Value : (decimal?)null),
                Available = result.Available,
                Color = color,
                Warranty = warranty,
                WarrantyMonths = warrantyMonths,
                VariantId = variantId,
                VariantTitle = color,
                Sku = result.Sku,
                Mpn = result.Mpn,
                RawHtmlLength = result.RawHtmlLength
            };

            sink.Publish(packet);
        }

        private static KalamikLabOutcomeType MapOutcome(KalamikCrawlResult result)
        {
            if (result.Status == KalamikCrawlStatus.ParseError &&
                !string.IsNullOrWhiteSpace(result.ErrorMessage) &&
                result.ErrorMessage.Contains("out of scope", StringComparison.OrdinalIgnoreCase))
            {
                return KalamikLabOutcomeType.OutOfScope;
            }

            return result.Status switch
            {
                KalamikCrawlStatus.Success => KalamikLabOutcomeType.Success,
                KalamikCrawlStatus.Captcha => KalamikLabOutcomeType.Captcha,
                KalamikCrawlStatus.Backoff => KalamikLabOutcomeType.Backoff,
                KalamikCrawlStatus.HttpError => KalamikLabOutcomeType.HttpError,
                KalamikCrawlStatus.ParseError => KalamikLabOutcomeType.ParseFail,
                _ => KalamikLabOutcomeType.NetworkError
            };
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
                PartNumber = GetFirstNonEmpty(crawlResult.Sku, crawlResult.Mpn),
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
                var mpn = GetFirstNonEmpty(
                    jsonLd?.Mpn,
                    ExtractInnerText(document, "//span[contains(@class,'code_product')]"));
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
                    mpn,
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

            var defaultAssigned = false;
            foreach (var colorElement in colorElements)
            {
                var color = new KalamikColorOption
                {
                    Title = WebUtility.HtmlDecode(colorElement.GetAttributeValue("data-title", string.Empty)).Trim(),
                    Id = colorElement.GetAttributeValue("data-val", string.Empty),
                    IsDefault = !string.IsNullOrWhiteSpace(colorElement.GetAttributeValue("checked", string.Empty)) ||
                                colorElement.GetAttributeValue("aria-checked", string.Empty)
                                    .Equals("true", StringComparison.OrdinalIgnoreCase)
                };
                if (!string.IsNullOrWhiteSpace(color.Id))
                {
                    colors.Add(color);
                    defaultAssigned |= color.IsDefault;
                }
            }

            if (!defaultAssigned && colors.Count > 0)
            {
                colors[0].IsDefault = true;
            }

            return colors;
        }

        private static IReadOnlyList<KalamikWarrantyOption> ExtractWarrantyOptions(HtmlDocument document)
        {
            var nodes = document.DocumentNode.SelectNodes("//div[contains(@class,'product-price-load-show')]//select[@id='attr']/option");
            if (nodes == null || nodes.Count == 0)
            {
                return Array.Empty<KalamikWarrantyOption>();
            }

            var options = new List<KalamikWarrantyOption>();
            foreach (var node in nodes)
            {
                var label = WebUtility.HtmlDecode(node.InnerText).Trim();
                var isSelected = !string.IsNullOrWhiteSpace(node.GetAttributeValue("selected", string.Empty));
                var months = KalamikVariantUtils.ExtractWarrantyMonths(label);
                options.Add(new KalamikWarrantyOption(label, months, isSelected));
            }

            return options;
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
                        Mpn = productToken.Value<string>("mpn"),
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

        private async Task<KalamikModel> CallApiAsync(
            string url,
            KalamikColorOption color,
            KalamikVariantPreferences? preferences,
            CancellationToken cancellationToken)
        {
            var result = new KalamikModel
            {
                Price = 0,
                Warranty = string.Empty,
                Success = false
            };

            var colorId = color.Id?.Trim();
            // Use colorId as attributesid too - Kalamik combines color+warranty in a single ID
            var apiUrl = $"{url}?attributesid={colorId}&colorid={colorId}&ajax=ok&action=price_show";
            var stopwatch = Stopwatch.StartNew();

            if (string.IsNullOrWhiteSpace(colorId))
            {
                result.Blocked = true;
                result.FailureReason = "missing-color-id";
                var failure = KalamikCrawlResult.FromParseError(apiUrl, 0, result.FailureReason);
                EmitTelemetry(failure, KalamikUrlKind.VariantApi, stopwatch.Elapsed, null, attempt: 1, color.Title, result.Warranty, result.WarrantyMonths, colorId);
                return result;
            }

            if (IsCircuitBlocking(out var circuitUntil))
            {
                stopwatch.Stop();
                result.Blocked = true;
                result.FailureReason = "Circuit open";
                var backoff = KalamikCrawlResult.FromBackoff(apiUrl, circuitUntil);
                EmitTelemetry(backoff, KalamikUrlKind.VariantApi, stopwatch.Elapsed, null, attempt: 1, color.Title, result.Warranty, result.WarrantyMonths, colorId);
                return result;
            }

            var wait = await Policy.WaitForTurnAsync(KalamikRequestIntent.HtmlDocument, cancellationToken);
            if (!wait.CanProceed)
            {
                stopwatch.Stop();
                result.Blocked = true;
                result.FailureReason = wait.Reason;
                var blocked = KalamikCrawlResult.FromBackoff(apiUrl, wait.CircuitUntil);
                EmitTelemetry(blocked, KalamikUrlKind.VariantApi, stopwatch.Elapsed, null, attempt: 1, color.Title, result.Warranty, result.WarrantyMonths, colorId);
                return result;
            }

            Policy.RegisterAttempt();
            try
            {
                using var response = await GetAsync(apiUrl, cancellationToken);
                var statusCode = response.StatusCode;
                if (!response.IsSuccessStatusCode)
                {
                    Policy.RecordHttpFailure((int)response.StatusCode, countTowardsCircuit: true, retryable: Policy.IsRetryable(response.StatusCode));
                    result.FailureReason = $"HTTP {(int)response.StatusCode}";
                    stopwatch.Stop();
                    var error = KalamikCrawlResult.FromHttpError(apiUrl, (int)response.StatusCode, 0, response.ReasonPhrase);
                    EmitTelemetry(error, KalamikUrlKind.VariantApi, stopwatch.Elapsed, statusCode, attempt: 1, color.Title, result.Warranty, result.WarrantyMonths, colorId);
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
                    stopwatch.Stop();
                    var captchaResult = HandleCaptchaResult(apiUrl, responseBody?.Length ?? 0, detection);
                    EmitTelemetry(captchaResult, KalamikUrlKind.VariantApi, stopwatch.Elapsed, statusCode, attempt: 1, color.Title, result.Warranty, result.WarrantyMonths, colorId);
                    return result;
                }

                var htmlDocument = new HtmlDocument();
                htmlDocument.LoadHtml(responseBody);

                var warrantyOptions = ExtractWarrantyOptions(htmlDocument);
                var selectedWarranty = KalamikVariantUtils.SelectWarrantyOption(warrantyOptions, preferences?.DesiredWarrantyMonths);
                if (selectedWarranty != null)
                {
                    result.Warranty = selectedWarranty.Label;
                    result.WarrantyMonths = selectedWarranty.Months;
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
                stopwatch.Stop();
                var telemetryResult = new KalamikCrawlResult
                {
                    Status = result.Success ? KalamikCrawlStatus.Success : KalamikCrawlStatus.ParseError,
                    Url = apiUrl,
                    Price = result.Price > 0 ? (int?)result.Price : null,
                    RawHtmlLength = responseBody.Length,
                    ErrorMessage = result.Success ? null : "variant-price-missing"
                };
                var variantPrice = result.Price > 0 ? (decimal?)result.Price : null;
                EmitTelemetry(telemetryResult, KalamikUrlKind.VariantApi, stopwatch.Elapsed, statusCode, attempt: 1, color.Title, result.Warranty, result.WarrantyMonths, colorId, variantPrice);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "{Name}: Error fetching Kalamik color price {Url}", GetThis(), apiUrl);
                Policy.RecordHttpFailure(0, countTowardsCircuit: true, retryable: true);
                result.FailureReason = ex.Message;
                stopwatch.Stop();
                var resultPacket = KalamikCrawlResult.FromParseError(apiUrl, 0, ex.Message);
                EmitTelemetry(resultPacket, KalamikUrlKind.VariantApi, stopwatch.Elapsed, null, attempt: 1, color.Title, result.Warranty, result.WarrantyMonths, colorId);
            }

            return result;
        }

        private bool IsCircuitBlocking(out DateTimeOffset? until)
        {
            if (Policy.TryGetCircuitState(out var circuitUntil, out _))
            {
                until = circuitUntil;
                return true;
            }

            until = null;
            return false;
        }

        private static DateTimeOffset? GetCircuitUntil()
        {
            return Policy.TryGetCircuitState(out var until, out _) ? until : null;
        }

        internal void ResetAbortStateForTesting()
        {
            lock (_warmupLock)
            {
                _lastWarmupAt = DateTimeOffset.MinValue;
            }
        }

        private static CrawlerOptions NormalizeOptions(CrawlerOptions? options)
        {
            var repeatCount = options?.RepeatCount ?? 1;
            return new CrawlerOptions
            {
                Method = options?.Method ?? CrawlerMethod.HtmlAgilityPack,
                RepeatCount = Math.Max(1, repeatCount),
                Delay = options?.Delay ?? 0m,
                ShowChrome = options?.ShowChrome ?? false,
                BatchSizeForRunTasks = 1
            };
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

            // Use current User-Agent from rotation pool
            client.DefaultRequestHeaders.UserAgent.ParseAdd(CurrentUserAgent);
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
                    CookieContainer.Add(new System.Net.Cookie("site_lang", "fa", "/", ".kalamik.com"));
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

            public string? Mpn { get; set; }

            public string? Price { get; set; }

            public string? Availability { get; set; }

            public string? PriceCurrency { get; set; }

            public string? Brand { get; set; }
        }

        private sealed class VariantPreferenceScope : IDisposable
        {
            private readonly KalamikVariantPreferences? _previous;

            public VariantPreferenceScope(KalamikVariantPreferences? next)
            {
                _previous = VariantPreferenceContext.Value;
                VariantPreferenceContext.Value = next;
            }

            public void Dispose()
            {
                VariantPreferenceContext.Value = _previous;
            }
        }
    }
}
