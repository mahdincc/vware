using System;
using System.Collections.Generic;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using Serilog;

namespace Crawler.Infrastructure;

/// <summary>
/// Creates Chrome WebDriver instances with stealth features to avoid bot detection.
/// Uses techniques from undetected-chromedriver and other anti-detection tools.
/// </summary>
public static class StealthChromeFactory
{
    private static readonly string[] UserAgents =
    {
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36",
        "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36"
    };

    private static int _userAgentIndex;
    private static readonly object Lock = new();

    // Browser pool for reusing drivers
    private static ChromeDriver? _pooledDriver;
    private static readonly object PoolLock = new();
    private static DateTime _pooledDriverCreatedAt;
    private static readonly TimeSpan DriverMaxAge = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Creates a stealth Chrome driver with anti-detection measures.
    /// </summary>
    /// <param name="headless">Run in headless mode (less stealthy)</param>
    /// <param name="showWindow">Show the browser window for manual CAPTCHA solving</param>
    /// <returns>Configured ChromeDriver</returns>
    public static ChromeDriver? Create(bool headless = true, bool showWindow = false)
    {
        try
        {
            var options = new ChromeOptions();

            // Use new headless mode which is less detectable
            if (headless && !showWindow)
            {
                options.AddArgument("--headless=new");
            }

            // Window size - use a common resolution
            options.AddArgument("--window-size=1920,1080");
            options.AddArgument("--start-maximized");

            // Disable automation indicators
            options.AddExcludedArgument("enable-automation");
            options.AddAdditionalChromeOption("useAutomationExtension", false);

            // Disable blink features that reveal automation
            options.AddArgument("--disable-blink-features=AutomationControlled");

            // Performance and stability
            options.AddArgument("--disable-extensions");
            options.AddArgument("--disable-gpu");
            options.AddArgument("--disable-dev-shm-usage");
            options.AddArgument("--no-sandbox");
            options.AddArgument("--disable-infobars");
            options.AddArgument("--disable-popup-blocking");

            // Logging
            options.AddArgument("--disable-logging");
            options.AddArgument("--log-level=3");
            options.AddArgument("--silent");

            // Language and locale (Persian for Kalamik)
            options.AddArgument("--lang=fa-IR");
            options.AddArgument("--accept-lang=fa-IR,fa;q=0.9,en-US;q=0.8,en;q=0.7");

            // Rotate User-Agent
            string userAgent;
            lock (Lock)
            {
                userAgent = UserAgents[_userAgentIndex];
                _userAgentIndex = (_userAgentIndex + 1) % UserAgents.Length;
            }
            options.AddArgument($"--user-agent={userAgent}");

            // Disable WebRTC leak
            options.AddArgument("--disable-webrtc");

            // Set platform
            options.PlatformName = "windows";
            options.BrowserVersion = "stable";
            options.PageLoadStrategy = PageLoadStrategy.Eager;
            options.Proxy = null;

            // Preferences to appear more human
            options.AddUserProfilePreference("credentials_enable_service", false);
            options.AddUserProfilePreference("profile.password_manager_enabled", false);

            var service = ChromeDriverService.CreateDefaultService();
            service.EnableVerboseLogging = false;
            service.SuppressInitialDiagnosticInformation = true;
            service.HideCommandPromptWindow = true;

            var driver = new ChromeDriver(service, options);

            // Execute stealth JavaScript to hide automation indicators
            InjectStealthScripts(driver);

            Log.Debug("Stealth Chrome driver created. Headless={Headless} UserAgent={UA}",
                headless && !showWindow,
                userAgent.Length > 50 ? userAgent[..50] + "..." : userAgent);

            return driver;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to create stealth Chrome driver");
            return null;
        }
    }

    /// <summary>
    /// Injects JavaScript to hide automation indicators.
    /// </summary>
    private static void InjectStealthScripts(ChromeDriver driver)
    {
        try
        {
            // Override navigator.webdriver
            driver.ExecuteCdpCommand("Page.addScriptToEvaluateOnNewDocument", new Dictionary<string, object>
            {
                ["source"] = @"
                    Object.defineProperty(navigator, 'webdriver', {
                        get: () => undefined
                    });

                    // Override plugins
                    Object.defineProperty(navigator, 'plugins', {
                        get: () => [1, 2, 3, 4, 5]
                    });

                    // Override languages
                    Object.defineProperty(navigator, 'languages', {
                        get: () => ['fa-IR', 'fa', 'en-US', 'en']
                    });

                    // Hide chrome automation properties
                    window.chrome = {
                        runtime: {}
                    };

                    // Override permissions query
                    const originalQuery = window.navigator.permissions.query;
                    window.navigator.permissions.query = (parameters) => (
                        parameters.name === 'notifications' ?
                            Promise.resolve({ state: Notification.permission }) :
                            originalQuery(parameters)
                    );
                "
            });
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to inject stealth scripts (may not affect functionality)");
        }
    }

    /// <summary>
    /// Adds a random delay to simulate human behavior.
    /// </summary>
    public static async Task HumanDelay(int minMs = 500, int maxMs = 2000)
    {
        var random = new Random();
        var delay = random.Next(minMs, maxMs);
        await Task.Delay(delay);
    }

    /// <summary>
    /// Scrolls the page to simulate human reading behavior.
    /// </summary>
    public static async Task HumanScroll(ChromeDriver driver)
    {
        try
        {
            var random = new Random();
            var scrollAmount = random.Next(200, 500);
            driver.ExecuteScript($"window.scrollBy(0, {scrollAmount});");
            await HumanDelay(300, 800);
        }
        catch
        {
            // Ignore scroll errors
        }
    }

    /// <summary>
    /// Gets a pooled ChromeDriver or creates a new one if none exists or the existing one is too old.
    /// Eliminates 2-5 second browser startup overhead for sequential requests.
    /// </summary>
    /// <param name="headless">Run in headless mode</param>
    /// <param name="showWindow">Show the browser window</param>
    /// <returns>Pooled or new ChromeDriver</returns>
    public static ChromeDriver? GetOrCreatePooled(bool headless = true, bool showWindow = false)
    {
        lock (PoolLock)
        {
            if (_pooledDriver != null)
            {
                try
                {
                    // Check if driver is still alive and not too old
                    if (DateTime.UtcNow - _pooledDriverCreatedAt < DriverMaxAge)
                    {
                        // Navigate to blank page to reset state and clear cookies for new session
                        _pooledDriver.Navigate().GoToUrl("about:blank");
                        Log.Debug("Reusing pooled Chrome driver (age={Age:F1}min)",
                            (DateTime.UtcNow - _pooledDriverCreatedAt).TotalMinutes);
                        return _pooledDriver;
                    }

                    // Driver is too old, dispose it
                    Log.Debug("Pooled Chrome driver expired, creating new one");
                    try { _pooledDriver.Quit(); } catch { }
                }
                catch (Exception ex)
                {
                    // Driver is dead, need to create a new one
                    Log.Warning(ex, "Pooled Chrome driver is dead, creating new one");
                    try { _pooledDriver.Quit(); } catch { }
                }
                _pooledDriver = null;
            }

            // Create a new driver and pool it
            _pooledDriver = Create(headless, showWindow);
            _pooledDriverCreatedAt = DateTime.UtcNow;
            Log.Debug("Created new pooled Chrome driver");
            return _pooledDriver;
        }
    }

    /// <summary>
    /// Releases the pooled browser instance. Call this during application shutdown.
    /// </summary>
    public static void ReleasePooled()
    {
        lock (PoolLock)
        {
            if (_pooledDriver != null)
            {
                try
                {
                    _pooledDriver.Quit();
                    Log.Debug("Released pooled Chrome driver");
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Error releasing pooled Chrome driver");
                }
                _pooledDriver = null;
            }
        }
    }

    /// <summary>
    /// Invalidates the pooled driver (e.g., after CAPTCHA detection).
    /// Next GetOrCreatePooled call will create a fresh driver.
    /// </summary>
    public static void InvalidatePooled()
    {
        lock (PoolLock)
        {
            if (_pooledDriver != null)
            {
                try { _pooledDriver.Quit(); } catch { }
                _pooledDriver = null;
                Log.Debug("Invalidated pooled Chrome driver");
            }
        }
    }
}
