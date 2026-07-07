using System.Net;
using System.Security.Authentication;
using Crawler.Models.Domains;
using Domains.Models.Crawler;
using GiliX.Common;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;
using Serilog;

namespace Crawler.Base
{
    public abstract class BaseProvider
    {
        private static readonly string[] RetryableKeywords = new[]
        {
            "too many requests",
            "established connection failed",
            "ssl connection",
            "connection attempt failed",
            "actively refused",
            "timed out"
        };

        /// <summary>
        /// Checks whether the error message indicates a transient/retryable failure.
        /// Consolidates the duplicated keyword lists from individual providers.
        /// </summary>
        public static bool IsRetryableError(string message)
        {
            if (string.IsNullOrEmpty(message))
                return false;

            var lower = message.ToLowerInvariant();
            return RetryableKeywords.Any(k => lower.Contains(k));
        }

        /// <summary>
        /// Structured logging helper for provider errors.
        /// </summary>
        public static void LogProviderError(string providerName, string url, Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
            {
                msg += ", Inner: " + ex.InnerException.Message;
            }
            Log.Error(ex, "{Provider} failed for {Url}: {Message}", providerName, url, msg);
        }

        /// <summary>
        /// Shared HttpClient with TLS 1.3 support for providers that require it (e.g. Digikala).
        /// </summary>
        private static readonly Lazy<HttpClient> _sharedTls13HttpClient = new(() =>
        {
            var handler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(10),
                PooledConnectionIdleTimeout = TimeSpan.FromMinutes(5),
                MaxConnectionsPerServer = 10,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                SslOptions = new System.Net.Security.SslClientAuthenticationOptions
                {
                    EnabledSslProtocols = SslProtocols.Tls13
                }
            };

            var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(30)
            };

            client.DefaultRequestHeaders.UserAgent.ParseAdd(
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US,en;q=0.9");

            return client;
        });

        /// <summary>
        /// Gets a shared HttpClient instance configured with TLS 1.3 support.
        /// </summary>
        protected static HttpClient SharedTls13HttpClient => _sharedTls13HttpClient.Value;

        /// <summary>
        /// Shared HttpClient for all providers to prevent socket exhaustion.
        /// HttpClient is designed to be long-lived and reused.
        /// </summary>
        private static readonly Lazy<HttpClient> _sharedHttpClient = new(() =>
        {
            var handler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(10),
                PooledConnectionIdleTimeout = TimeSpan.FromMinutes(5),
                MaxConnectionsPerServer = 10,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };

            var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(30)
            };

            client.DefaultRequestHeaders.UserAgent.ParseAdd(
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
            client.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
            client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US,en;q=0.9,fa;q=0.8");

            return client;
        });

        /// <summary>
        /// Gets the shared HttpClient instance. Use this instead of creating new HttpClient instances.
        /// </summary>
        protected static HttpClient SharedHttpClient => _sharedHttpClient.Value;

        public string GetThis([System.Runtime.CompilerServices.CallerMemberName] string memberName = "")
        {
            return this.GetType().FullName + "." + memberName + "()";
        }

        private ChromeDriver? GetChromeDriver(bool showChrome)
        {
            try
            {
                var chromeOption = new ChromeOptions();
                //chromeOption.BinaryLocation = "D:\\TestProjects\\chrome-headless-shell-win64\\chrome-headless-shell.exe";
                if (!showChrome)
                {
                    chromeOption.AddArguments("headless");
                    chromeOption.AddArgument("--headless");
                }
                //chromeOption.PageLoadStrategy = OpenQA.Selenium.PageLoadStrategy.Normal;
                chromeOption.PageLoadStrategy = OpenQA.Selenium.PageLoadStrategy.Eager;

                //chromeOption.AddArguments("--blink-settings=imagesEnabled=false");
                //chromeOption.AddUserProfilePreference("profile.default_content_setting_values.images", 2);

                chromeOption.PlatformName = "windows";
                chromeOption.BrowserVersion = "stable";
                chromeOption.AddArguments("start-maximized"); // open Browser in maximized mode
                chromeOption.AddArguments("--disable-extensions"); // disabling extensions
                chromeOption.AddArguments("--disable-gpu"); // applicable to windows os only
                chromeOption.AddArguments("--disable-dev-shm-usage"); // overcome limited resource problems
                chromeOption.AddArguments("--no-sandbox"); // Bypass OS security model
                                                           //chromeOption.AddArguments(new List<string>() { "no-sandbox", "headless", "disable-gpu" });
                chromeOption.AddArguments("disable-infobars");
                chromeOption.AddExcludedArgument("enable-automation");
                chromeOption.AddAdditionalChromeOption("useAutomationExtension", false);
                chromeOption.Proxy = null;
                chromeOption.AddArguments("--disable-logging");
                chromeOption.AddArguments("--silent");
                chromeOption.AddArguments("--log-level=3");
                chromeOption.AddArgument("--user-agent=Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/95.0.4638.69 Safari/537.36");
                //chromeOption.AddArgument("user-data-dir=C:\\Users\\amine\\AppData\\Local\\Google\\Chrome\\User Data");

                var chromeService = ChromeDriverService.CreateDefaultService();
                chromeService.EnableVerboseLogging = false;
                chromeService.DisableBuildCheck = false;
                chromeService.SuppressInitialDiagnosticInformation = true;
                chromeService.HideCommandPromptWindow = true;

                return new ChromeDriver(chromeService, chromeOption);
            }
            catch (Exception ex) 
            {
                Log.Error(ex, ex.Message);
                return null;
            }
        }

        public async Task<ChromeDriver?> InitializeCrawler(string url, CrawlerOptions options, CrawlerLocators locators)
        {
            ChromeDriver? driver = GetChromeDriver(options.ShowChrome);
            if (driver == null)
            {
                return null;
            }
            url = url.UrlCorrection();
            bool find = false;
            WebDriverWait wait = new WebDriverWait(driver, TimeSpan.FromSeconds(1));
            int index = 0;
            do
            {
                try
                {
                    if (index == 0)
                    {
                        driver.Navigate().GoToUrl(url);
                    }
                    if (index > 0)
                    {
                        await driver.Navigate().RefreshAsync();
                    }

                    await Task.Delay((int)(options.Delay * 1000));

                    string currentUrl = driver.Url.UrlCorrection();
                    currentUrl = (currentUrl.EndsWith("/")) ? currentUrl.Substring(0, currentUrl.Length - 1) : currentUrl;
                    string initialUrl = (url.EndsWith("/")) ? url.Substring(0, url.Length - 1) : url;
                    if (!currentUrl.Equals(initialUrl, StringComparison.OrdinalIgnoreCase))
                    {
                        find = false;
                        index = options.RepeatCount;
                        break;
                    }

                    try
                    {
                        IWebElement unavailableDivElement = wait.Until(SeleniumExtras.WaitHelpers.ExpectedConditions.ElementExists(locators.ByUnavailable));
                        find = false;
                        index = options.RepeatCount;
                        break;
                    }
                    catch (WebDriverTimeoutException)
                    {
                        Log.Debug("InitializeCrawler: Unavailable element not found (expected) for {Url}", url);
                    }
                    catch (NoSuchElementException)
                    {
                        Log.Debug("InitializeCrawler: Unavailable element not present for {Url}", url);
                    }

                    IWebElement titleDivElement = wait.Until(SeleniumExtras.WaitHelpers.ExpectedConditions.ElementExists(locators.ByMain));
                    if (string.IsNullOrEmpty(titleDivElement.Text))
                    {
                        index++;
                    }
                    else
                    {
                        find = true;
                        index = options.RepeatCount;
                    }
                }
                catch (WebDriverTimeoutException)
                {
                    index++;

                    try
                    {
                        IWebElement error404DivElement = wait.Until(SeleniumExtras.WaitHelpers.ExpectedConditions.ElementExists(locators.ByError404));
                        find = false;
                        index = options.RepeatCount;
                    }
                    catch (WebDriverTimeoutException)
                    {
                        Log.Debug("InitializeCrawler: 404 element not found (expected) for {Url}", url);
                    }
                    catch (NoSuchElementException)
                    {
                        Log.Debug("InitializeCrawler: 404 element not present for {Url}", url);
                    }
                }
                catch (NoSuchElementException)
                {
                    index++;
                    Log.Debug("InitializeCrawler: Main element not found for {Url}, attempt {Attempt}", url, index);
                }
            }
            while (index < options.RepeatCount);

            if (find)
            {
                return driver;
            }

            driver.Quit();
            return null;
        }

        public string? GetElementVisibility(IWebDriver driver, IWebElement element)
        {
            try
            {
                return ((IJavaScriptExecutor)driver)
                        .ExecuteScript(
                                "return window.getComputedStyle(arguments[0], null).getPropertyValue('visibility');",
                                element
                        ).ToString();
            }
            catch (InvalidOperationException ex)
            {
                Log.Debug(ex, "GetElementVisibility: Script execution failed");
                return null;
            }
            catch (StaleElementReferenceException ex)
            {
                Log.Debug(ex, "GetElementVisibility: Stale element");
                return null;
            }
        }

        public bool RetryingFindClick(ChromeDriver driver, By by)
        {
            bool result = false;
            int attempts = 0;
            while (attempts < 2)
            {
                try
                {
                    driver.FindElement(by).Click();
                    result = true;
                    break;
                }
                catch (StaleElementReferenceException)
                {
                    // Handle exception if needed
                }
                attempts++;
            }
            return result;
        }
    }
}
