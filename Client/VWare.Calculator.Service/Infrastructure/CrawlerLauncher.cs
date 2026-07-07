using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using Serilog;
using VWare.Calculator.Service.Base;

namespace VWare.Calculator.Service.Infrastructure
{
    /// <summary>
    /// Launches Crawler service when Calculator detects stale prices.
    /// Waits for Crawler to complete by polling for fresh prices.
    /// </summary>
    public class CrawlerLauncher : BaseClass
    {
        private static readonly Serilog.ILogger _logger = Log.ForContext<CrawlerLauncher>();
        private readonly SupplierOfferReader _offerReader;
        private readonly CrawlerLauncherSettings _settings;

        public CrawlerLauncher(
            SupplierOfferReader offerReader,
            IOptions<CrawlerLauncherSettings> settings)
        {
            _offerReader = offerReader;
            _settings = settings.Value;
        }

        /// <summary>
        /// Checks if prices are fresh (within 30 minutes).
        /// </summary>
        public async Task<bool> ArePricesFreshAsync(CancellationToken ct = default)
        {
            var recentShops = await _offerReader.GetRecentShopsFromNewSchemaAsync(ct);
            return recentShops != null && recentShops.Count > 0;
        }

        /// <summary>
        /// Launches Crawler and waits for fresh prices.
        /// Returns true if Crawler completed successfully and fresh prices are available.
        /// </summary>
        public async Task<CrawlerLaunchResult> LaunchCrawlerAndWaitAsync(CancellationToken ct = default)
        {
            _logger.Warning("{Method}: Prices are stale! Launching Crawler service...", GetThis());
            Console.WriteLine("=== PRICES ARE STALE ===");
            Console.WriteLine("Launching Crawler service automatically...");

            Process? crawlerProcess = null;

            try
            {
                // Resolve crawler project path
                var crawlerPath = ResolveCrawlerPath();
                if (crawlerPath == null)
                {
                    _logger.Error("{Method}: Could not find Crawler project path!", GetThis());
                    return CrawlerLaunchResult.Failed("Crawler project not found");
                }

                _logger.Information("{Method}: Starting Crawler from: {Path}", GetThis(), crawlerPath);
                Console.WriteLine($"Starting Crawler from: {crawlerPath}");

                // Start Crawler process
                var crawlerArgs = string.IsNullOrWhiteSpace(_settings.CrawlerArguments)
                    ? "run --configuration Release"
                    : $"run --configuration Release {_settings.CrawlerArguments}";

                _logger.Information("{Method}: Crawler command: dotnet {Args}", GetThis(), crawlerArgs);

                var startInfo = new ProcessStartInfo
                {
                    FileName = "dotnet",
                    Arguments = crawlerArgs,
                    WorkingDirectory = crawlerPath,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };

                crawlerProcess = Process.Start(startInfo);

                if (crawlerProcess == null)
                {
                    return CrawlerLaunchResult.Failed("Failed to start Crawler process");
                }

                _logger.Information("{Method}: Crawler started with PID {PID}. Waiting for completion...",
                    GetThis(), crawlerProcess.Id);
                Console.WriteLine($"Crawler started (PID: {crawlerProcess.Id}). Waiting for fresh prices...");

                // Poll for fresh prices
                var timeout = TimeSpan.FromMinutes(_settings.TimeoutMinutes);
                var pollInterval = TimeSpan.FromSeconds(_settings.PollIntervalSeconds);
                var deadline = DateTime.UtcNow + timeout;
                var pollCount = 0;

                while (DateTime.UtcNow < deadline)
                {
                    await Task.Delay(pollInterval, ct);
                    pollCount++;

                    // Check if process exited
                    if (crawlerProcess.HasExited)
                    {
                        _logger.Information("{Method}: Crawler process exited with code {Code}",
                            GetThis(), crawlerProcess.ExitCode);

                        if (crawlerProcess.ExitCode != 0)
                        {
                            return CrawlerLaunchResult.Failed($"Crawler exited with error code {crawlerProcess.ExitCode}");
                        }
                    }

                    // Check for fresh prices
                    var isFresh = await ArePricesFreshAsync(ct);

                    if (isFresh)
                    {
                        var elapsed = DateTime.UtcNow - (deadline - timeout);
                        _logger.Information("{Method}: Fresh prices detected after {Elapsed:F1} minutes ({Polls} polls).",
                            GetThis(), elapsed.TotalMinutes, pollCount);
                        Console.WriteLine($"Fresh prices available! (waited {elapsed.TotalMinutes:F1} minutes)");

                        return CrawlerLaunchResult.Success(elapsed);
                    }

                    // Progress log every 5 polls
                    if (pollCount % 5 == 0)
                    {
                        var remaining = deadline - DateTime.UtcNow;
                        _logger.Information("{Method}: Still waiting for Crawler... ({Remaining:F1} min remaining)",
                            GetThis(), remaining.TotalMinutes);
                        Console.WriteLine($"Waiting for Crawler... ({remaining.TotalMinutes:F1} min remaining)");
                    }
                }

                // Timeout reached
                _logger.Error("{Method}: Timeout waiting for Crawler after {Minutes} minutes!",
                    GetThis(), _settings.TimeoutMinutes);
                Console.WriteLine($"ERROR: Timeout after {_settings.TimeoutMinutes} minutes!");

                return CrawlerLaunchResult.TimedOut(timeout);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "{Method}: Exception while running Crawler", GetThis());
                return CrawlerLaunchResult.Failed($"Exception: {ex.Message}");
            }
            finally
            {
                // Ensure process is cleaned up
                if (crawlerProcess != null && !crawlerProcess.HasExited)
                {
                    try
                    {
                        crawlerProcess.Kill();
                        _logger.Warning("{Method}: Killed Crawler process due to timeout/error", GetThis());
                    }
                    catch { /* Ignore cleanup errors */ }
                }
                crawlerProcess?.Dispose();
            }
        }

        private string? ResolveCrawlerPath()
        {
            // Try configured path first
            if (!string.IsNullOrEmpty(_settings.CrawlerProjectPath))
            {
                var configuredPath = Path.GetFullPath(_settings.CrawlerProjectPath);
                if (Directory.Exists(configuredPath))
                {
                    return configuredPath;
                }
            }

            // Try relative paths from current directory
            var candidates = new[]
            {
                "../VWare.Crawler.Service",
                "../../VWare.Crawler.Service",
                "../Client/VWare.Crawler.Service",
                Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "VWare.Crawler.Service")
            };

            foreach (var candidate in candidates)
            {
                var fullPath = Path.GetFullPath(candidate);
                if (Directory.Exists(fullPath) && File.Exists(Path.Combine(fullPath, "VWare.Crawler.Service.csproj")))
                {
                    return fullPath;
                }
            }

            return null;
        }
    }

    public class CrawlerLauncherSettings
    {
        /// <summary>
        /// Maximum time to wait for Crawler to complete (minutes). Default: 35
        /// </summary>
        public int TimeoutMinutes { get; set; } = 35;

        /// <summary>
        /// How often to check for fresh prices (seconds). Default: 30
        /// </summary>
        public int PollIntervalSeconds { get; set; } = 30;

        /// <summary>
        /// Path to Crawler project. Default: auto-detect
        /// </summary>
        public string? CrawlerProjectPath { get; set; }

        /// <summary>
        /// Additional arguments to pass to the Crawler (after 'dotnet run').
        /// Example: "-- --source Live --useDb true --max 999999"
        /// </summary>
        public string? CrawlerArguments { get; set; }
    }

    public class CrawlerLaunchResult
    {
        public bool IsSuccess { get; private set; }
        public bool IsTimeout { get; private set; }
        public string? ErrorMessage { get; private set; }
        public TimeSpan? Duration { get; private set; }

        public static CrawlerLaunchResult Success(TimeSpan duration) => new()
        {
            IsSuccess = true,
            Duration = duration
        };

        public static CrawlerLaunchResult Failed(string error) => new()
        {
            IsSuccess = false,
            ErrorMessage = error
        };

        public static CrawlerLaunchResult TimedOut(TimeSpan timeout) => new()
        {
            IsSuccess = false,
            IsTimeout = true,
            ErrorMessage = $"Timeout after {timeout.TotalMinutes:F0} minutes",
            Duration = timeout
        };
    }
}
