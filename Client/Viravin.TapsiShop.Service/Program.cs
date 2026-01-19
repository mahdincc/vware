using Domains.ViewModels.TapsiShop;
using Application.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Serilog;
using Viravin.TapsiShop.Service.Cache;
using Viravin.TapsiShop.Service.Core;
using Viravin.TapsiShop.Service.Core.Qa;
using Viravin.TapsiShop.Service.Domain;
using Viravin.TapsiShop.Service.Helper;
using Viravin.TapsiShop.Service.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using Viravin.TapsiShop.Service.Services;
using Viravin.TapsiShop.Service.Services.Interfaces;
using System.Globalization;
using Microsoft.Extensions.Options;
using System.Threading;
using Viravin.TapsiShop.Service.Core.Locking;


namespace Viravin.TapsiShop.Service
{
    public class Program
    {
        public static bool IsAutoUpdate { get; private set; }
        private static readonly TimeSpan PriceUpdateInterval = TimeSpan.FromMinutes(5);

        public static async Task Main(string[] args)
        {
            Log.Logger = new LoggerConfiguration()
                .WriteTo.Console()
                .CreateBootstrapLogger();
            Log.Information("TapsiShop service starting. Args: {Args}", args);
            Console.OutputEncoding = System.Text.Encoding.Unicode;

            if (!TryParseDiffToleranceArgument(args, out var diffToleranceOverride, out var diffToleranceError))
            {
                Log.Error(diffToleranceError);
                Environment.ExitCode = 1;
                return;
            }

            var runMode = ParseRunMode(args);
            var pushOnlyDiffs = args.Any(a => string.Equals(a, "--push-only-diffs", StringComparison.OrdinalIgnoreCase));
            var reconcileFlag = args.Any(a => string.Equals(a, "--reconcile", StringComparison.OrdinalIgnoreCase));
            if (reconcileFlag)
            {
                var exitCode = await RunReconcileAsync(args, diffToleranceOverride);
                Environment.ExitCode = exitCode;
                return;
            }

            var webhookFlag = args.Any(a => string.Equals(a, "--webhook-listener", StringComparison.OrdinalIgnoreCase));
            if (webhookFlag)
            {
                var exitCode = await RunWebhookListenerAsync(args);
                Environment.ExitCode = exitCode;
                return;
            }

            var autoUpdateFlag = args.Any(a => string.Equals(a, "--tapsi-auto-update", StringComparison.OrdinalIgnoreCase));
            if (autoUpdateFlag)
            {
                IsAutoUpdate = true;
                Log.Information("Tapsi Auto-Update mode started (non-interactive).");
                var data = new CommandLineArgs
                {
                    Count = -1,
                    Type = Domain.Type.UpdatePrice,
                    RunMode = runMode,
                    PushOnlyDiffs = pushOnlyDiffs,
                    DiffToleranceRial = diffToleranceOverride
                };

                var exitCode = await RunAutoUpdateAsync(args, data);
                Environment.ExitCode = exitCode;
                return;
            }

            var syncFlag = args.Any(a => string.Equals(a, "--sync-tapsi-products", StringComparison.OrdinalIgnoreCase));
            if (syncFlag)
            {
                if (!TryParseMinScoreArgument(args, out var minScoreOverride, out var errorMessage))
                {
                    Log.Error(errorMessage);
                    Environment.ExitCode = 1;
                    return;
                }

                Log.Information("TapsiShop product sync flag detected. Starting the host that syncs SnappShop rows back to the robot sheet.");
                var exitCode = await RunTapsiProductsSyncAsync(args, minScoreOverride);
                Environment.ExitCode = exitCode;
                return;
            }

            // TapsiShopQA mode: QA-only pricing computation (no API calls)
            var tapsishopqaMode = ParseMode(args);
            if (string.Equals(tapsishopqaMode, "tapsishopqa", StringComparison.OrdinalIgnoreCase))
            {
                Log.Information("TapsiShopQA mode detected. Starting QA-only pricing computation.");
                var exitCode = await RunTapsiShopQaAsync(args);
                Environment.ExitCode = exitCode;
                return;
            }

            ConsoleKey input;
            do
            {
                Console.ResetColor();
                Console.Clear();
                Console.WriteLine();
                Console.Write("Welcome to the ");
                Console.BackgroundColor = ConsoleColor.Red;
                Console.ForegroundColor = ConsoleColor.White;
                Console.Write("VIRAVIN");
                Console.ResetColor();
                Console.Write(" price updater App. (SnappShop to TapsiShop) Ver 1.0.2");
                Console.WriteLine();
                Console.WriteLine();
                Console.WriteLine("Main Menu:");
                Console.WriteLine("1. Update the product count.");
                Console.WriteLine("2. Update the product price.");
                Console.WriteLine("0. Exit!");
                Console.WriteLine("Please select an option (choose 1, 2, or 0): ");

                input = Console.ReadKey().Key;
            } while (input != ConsoleKey.NumPad1 && input != ConsoleKey.NumPad2 &&
                     input != ConsoleKey.NumPad0 && input != ConsoleKey.D0 &&
                     input != ConsoleKey.D1 && input != ConsoleKey.D2);

            switch (input)
            {
                case ConsoleKey.NumPad1:
                case ConsoleKey.D1:
                    await UpdateProductCount(args);
                    break;
                case ConsoleKey.NumPad2:
                case ConsoleKey.D2:
                    await UpdateProductPrice(args, runMode, pushOnlyDiffs, diffToleranceOverride);
                    break;
                case ConsoleKey.NumPad0:
                case ConsoleKey.D0:
                    await ExitApp(args);
                    break;
            }

            //do
            //{
            //    Console.ResetColor();
            //    Console.Clear();
            //    Console.WriteLine();
            //    Console.Write("Welcome to the ");
            //    Console.BackgroundColor = ConsoleColor.Red;
            //    Console.ForegroundColor = ConsoleColor.White;
            //    Console.Write("VIRAVIN");
            //    Console.ResetColor();
            //    Console.Write(" product updater App. (SnappShop to TapsiShop) Ver 1.0.2");
            //    Console.WriteLine();
            //    Console.WriteLine();
            //    Console.WriteLine("Are you sure you want to update prices?  (Yes/No)");
            //    input = Console.ReadKey(true).Key;
            //} while (input != ConsoleKey.Y && input != ConsoleKey.N && input != ConsoleKey.Enter && input != ConsoleKey.Escape);

            //switch (input)
            //{
            //    case ConsoleKey.Y:
            //    case ConsoleKey.Enter:
            //        Console.WriteLine();
            //        Console.WriteLine("Starting to update prices from SnappShop to TapsiShop...");
            //        Console.WriteLine();
            //        DoCalculateAsync(args);
            //        break;
            //    case ConsoleKey.N:
            //    case ConsoleKey.Escape:
            //        Environment.Exit(0);
            //        break;
            //}
        }

        private static async Task ExitApp(string[] args)
        {
            ConsoleKey input;
            bool first = true;
            do
            {
                if (first)
                {
                    first = false;
                    Console.WriteLine();
                    Console.WriteLine();
                    Console.Write("Are you sure you want to Exit?  (Yes/No)");
                }
                input = Console.ReadKey(true).Key;
            } while (input != ConsoleKey.Y && input != ConsoleKey.N);
            switch (input)
            {
                case ConsoleKey.Y:
                    Console.WriteLine();
                    Console.WriteLine("Exiting the application...");
                    Console.WriteLine();
                    Environment.Exit(0);
                    break;
                case ConsoleKey.N:
                    Console.ResetColor();
                    Console.Clear();
                    await Main(args);
                    break;
            }
        }

        private static async Task UpdateProductCount(string[] args)
        {
            int number = -1;
            string input = "";
            do
            {
                Console.ResetColor();
                Console.Clear();
                Console.WriteLine();
                Console.Write("Welcome to the ");
                Console.BackgroundColor = ConsoleColor.Red;
                Console.ForegroundColor = ConsoleColor.White;
                Console.Write("VIRAVIN");
                Console.ResetColor();
                Console.Write(" product updater App. (SnappShop to TapsiShop) Ver 1.0.2");
                Console.WriteLine();
                Console.WriteLine();
                Console.BackgroundColor = ConsoleColor.Blue;
                Console.ForegroundColor = ConsoleColor.White;
                Console.WriteLine("1. Update the product count.");
                Console.ResetColor();
                Console.WriteLine();
                Console.WriteLine("Please enter a number between 0 and 10000 or write 'R/r' to return main menu: ");
                input = Console.ReadLine();
                if (input.Equals("r", StringComparison.CurrentCultureIgnoreCase))
                {
                    await Main(args);
                    return;
                }
                try
                {
                    number = int.Parse(input);
                }
                catch
                {
                    number = -1;
                }
            } while (number < 0 || number > 10000);

            //SetCustomProductCountAsync();
            Console.WriteLine();
            Console.WriteLine("Please wait...");

            CommandLineArgs data = new CommandLineArgs
            {
                Count = number,
                Type = Domain.Type.UpdateCount
            };

            Log.Information("TapsiShop command selected. Type={CommandType}, Count={Count}", data.Type, data.Count);

            await DoCalculateAsync(args, data);
        }

        private static async Task UpdateProductPrice(string[] args, TapsiRunMode runMode, bool pushOnlyDiffs, decimal? diffToleranceOverride)
        {
            ConsoleKey input;
            do
            {
                Console.ResetColor();
                Console.Clear();
                Console.WriteLine();
                Console.Write("Welcome to the ");
                Console.BackgroundColor = ConsoleColor.Red;
                Console.ForegroundColor = ConsoleColor.White;
                Console.Write("VIRAVIN");
                Console.ResetColor();
                Console.Write(" product updater App. (SnappShop to TapsiShop) Ver 1.0.2");
                Console.WriteLine();
                Console.WriteLine();
                Console.BackgroundColor = ConsoleColor.Blue;
                Console.ForegroundColor = ConsoleColor.White;
                Console.WriteLine("2. Update the product price.");
                Console.ResetColor();
                Console.WriteLine();
                Console.WriteLine("Are you sure you want to update prices?  (Yes/No)");
                input = Console.ReadKey().Key;
            } while (input != ConsoleKey.Y && input != ConsoleKey.N);

            switch (input)
            {
                case ConsoleKey.Y:
                    Console.WriteLine();
                    Console.WriteLine("Starting to update prices from SnappShop to TapsiShop...");
                    Console.WriteLine();

                    CommandLineArgs data = new CommandLineArgs
                    {
                        Count = -1,
                        Type = Domain.Type.UpdatePrice,
                        RunMode = runMode,
                        PushOnlyDiffs = pushOnlyDiffs,
                        DiffToleranceRial = diffToleranceOverride
                    };

                    Log.Information("TapsiShop command selected. Type={CommandType}, Count={Count}", data.Type, data.Count);

                    // Enable auto-update mode so Worker does not show menu messages
                    IsAutoUpdate = true;

                    // Infinite loop: update prices every 5 minutes
                    while (true)
                    {
                        Log.Information("Scheduled TapsiShop price update run started.");
                        await DoCalculateAsync(args, data);
                        Log.Information("Scheduled TapsiShop price update run completed. Next run in {Minutes} minutes.", PriceUpdateInterval.TotalMinutes);

                        Console.WriteLine();
                        var tehranTime = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,
                            TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time"));
                        Console.WriteLine($"[{tehranTime:yyyy-MM-dd HH:mm:ss}] Price update finished.");
                        Console.WriteLine($"Next run in {PriceUpdateInterval.TotalMinutes} minutes.");
                        Console.WriteLine("Press Ctrl+C to stop the auto-update loop.");
                        Console.WriteLine();

                        await Task.Delay(PriceUpdateInterval);
                    }

                    break;
                case ConsoleKey.N:
                    Console.ResetColor();
                    Console.Clear();
                    await Main(args);
                    break;
            }
        }

        private static async Task DoCalculateAsync(string[] args, CommandLineArgs data)
        {
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);

            Log.Logger = new LoggerConfiguration()
                .WriteTo.Console()
                .CreateBootstrapLogger();

            //Log.Information("Starting up");

            try
            {
                Log.Information("TapsiShop host building.");

                using IHost app =
                    Host.CreateDefaultBuilder(args)
                    .ConfigureAppConfiguration((context, config) =>
                    {
                        config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                        config.AddCommandLine(args);
                    })
                    .ConfigureHostConfiguration(configHost =>
                    {
                        configHost.SetBasePath(Directory.GetCurrentDirectory());
                        configHost.AddJsonFile("hostsettings.json", optional: true);
                        configHost.AddEnvironmentVariables(prefix: "PREFIX_");
                        configHost.AddCommandLine(args);
                    })
                    .ConfigureServices((context, services) =>
                      {
                          services.AddDbContext<ApplicationDbContext>(options =>
                          {
                              var cs = context.Configuration.GetConnectionString("DefaultConnection");
                              if (string.IsNullOrWhiteSpace(cs))
                                  cs = context.Configuration.GetConnectionString("VWareDB");

                              if (string.IsNullOrWhiteSpace(cs))
                              {
                                  throw new InvalidOperationException(
                                      "Connection string 'DefaultConnection' or 'VWareDB' is not configured. Check appsettings.json.");
                              }

                              options.UseLazyLoadingProxies()
                                     .UseSqlServer(cs);
                          });

                          services.AddSingleton<CacheService>();
                          services.AddSingleton(typeof(GoogleSheetsHelper));
                          services.Configure<SettingsViewModel>(context.Configuration.GetSection("Settings"));
                          services.Configure<TapsiIndependentPriceOptions>(context.Configuration.GetSection("TapsiIndependentPrice"));
                          services.Configure<TapsiPricingOptions>(context.Configuration.GetSection("TapsiPricing"));
                          services.Configure<GoogleSheetOptions>(context.Configuration.GetSection("GoogleSheet"));
                          services.Configure<TapsiApiOptions>(context.Configuration.GetSection("TapsiApi"));
                          services.Configure<TapsiShopOptions>(context.Configuration.GetSection("TapsiShop"));
                          services.Configure<TapsiTokenStoreOptions>(context.Configuration.GetSection("TapsiTokenStore"));
                          services.Configure<SupplierPriceColumnsOptions>(context.Configuration.GetSection("SupplierPriceColumns"));
                          ConfigureCategoryPricingServices(context, services);
                           services.AddHttpClient();
                           // register tapsi catalog reader
                           services.AddTapsiCatalogReader();

                          services.AddSingleton<ITapsiPriceCalculator, TapsiPriceCalculator>();
                          services.AddSingleton<ITapsiSupplierPriceProvider, TapsiSupplierPriceProvider>();
                          services.AddSingleton<ITapsiPricingEngine, TapsiPricingEngine>();
                          services.AddSingleton<ITapsiPricingInputMapper, TapsiPricingInputMapper>();
                          services.AddSingleton<ITapsiTokenStore, FileTapsiTokenStore>();
                          services.AddSingleton<TapsiTokenManager>();
                          services.AddSingleton<TapsiPriceVerificationService>();
                          services.AddSingleton<ClearTapsiStock>();
                          // QA sink for Google Sheets export
                          services.AddTapsiQaSink(context.Configuration);
                           // state persistence removed; use live catalog snapshot instead
                           // services.AddSingleton<ITapsiAutoUpdateStateStore, FileTapsiAutoUpdateStateStore>();
                           // TapsiCatalogReader and ITapsiShopApiClient are registered by AddTapsiCatalogReader()
                          // P1: Run-level concurrency lock
                          services.Configure<RunLockOptions>(context.Configuration.GetSection("RunLock"));
                          services.AddSingleton<IRunLock, FileRunLock>();
                          services.AddSingleton<Worker>();
                      })
                     .UseSerilog((hostingContext, services, loggerConfiguration) => loggerConfiguration
                         .ReadFrom.Configuration(hostingContext.Configuration))
                    .UseWindowsService(config =>
                    {
                        config.ServiceName = "Viravin TapsiShop Service";
                    })
                    .Build();

                Log.Information("TapsiShop host built. Resolving Worker.");

                //var settings = host.Services.GetRequiredService<IConfiguration>().GetSection("Settings").Get<SettingsViewModel>();

                //host.Run();

                //Log.Information("Stopped cleanly");

                var worker = app.Services.GetRequiredService<Worker>();
                try
                {
                    Log.Information("TapsiShop Worker.StartAsync starting.");
                    await worker.StartAsync(data);
                    Log.Information("TapsiShop Worker.StartAsync completed.");
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "TapsiShop service crashed in Worker.StartAsync.");
                    throw;
                }

            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "An unhandled exception occured during bootstrapping");
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }

        private static async Task<int> RunAutoUpdateAsync(string[] args, CommandLineArgs data)
        {
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);

            try
            {
                Log.Information("TapsiShop host building (auto-update).");

                using IHost app =
                    Host.CreateDefaultBuilder(args)
                        .ConfigureAppConfiguration((context, config) =>
                        {
                            config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                            config.AddCommandLine(args);
                        })
                        .ConfigureHostConfiguration(configHost =>
                        {
                            configHost.SetBasePath(Directory.GetCurrentDirectory());
                            configHost.AddJsonFile("hostsettings.json", optional: true);
                            configHost.AddEnvironmentVariables(prefix: "PREFIX_");
                            configHost.AddCommandLine(args);
                        })
                     .ConfigureServices((context, services) =>
                          {
                              services.AddDbContext<ApplicationDbContext>(options =>
                              {
                                  var cs = context.Configuration.GetConnectionString("DefaultConnection");
                                  if (string.IsNullOrWhiteSpace(cs))
                                      cs = context.Configuration.GetConnectionString("VWareDB");

                                  if (string.IsNullOrWhiteSpace(cs))
                                  {
                                      throw new InvalidOperationException(
                                          "Connection string 'DefaultConnection' or 'VWareDB' is not configured. Check appsettings.json.");
                                  }

                                  options.UseLazyLoadingProxies()
                                         .UseSqlServer(cs);
                              });

                             services.AddSingleton<CacheService>();
                             services.AddSingleton(typeof(GoogleSheetsHelper));
                             services.Configure<SettingsViewModel>(context.Configuration.GetSection("Settings"));
                             services.Configure<TapsiIndependentPriceOptions>(context.Configuration.GetSection("TapsiIndependentPrice"));
                             services.Configure<TapsiPricingOptions>(context.Configuration.GetSection("TapsiPricing"));
                             services.Configure<GoogleSheetOptions>(context.Configuration.GetSection("GoogleSheet"));
                             services.Configure<TapsiApiOptions>(context.Configuration.GetSection("TapsiApi"));
                             services.Configure<TapsiShopOptions>(context.Configuration.GetSection("TapsiShop"));
                             services.Configure<TapsiTokenStoreOptions>(context.Configuration.GetSection("TapsiTokenStore"));
                             services.Configure<SupplierPriceColumnsOptions>(context.Configuration.GetSection("SupplierPriceColumns"));
                              ConfigureCategoryPricingServices(context, services);
                             services.AddHttpClient();
                             // register tapsi catalog reader and typed client for auto-update path
                             services.AddTapsiCatalogReader();

                              services.AddSingleton<ITapsiPriceCalculator, TapsiPriceCalculator>();
                              services.AddSingleton<ITapsiSupplierPriceProvider, TapsiSupplierPriceProvider>();
                              services.AddSingleton<ITapsiPricingEngine, TapsiPricingEngine>();
                              services.AddSingleton<ITapsiPricingInputMapper, TapsiPricingInputMapper>();
                              services.AddSingleton<ITapsiTokenStore, FileTapsiTokenStore>();
                              services.AddSingleton<TapsiTokenManager>();
                              services.AddSingleton<TapsiPriceVerificationService>();
                              services.AddSingleton<ClearTapsiStock>();
                              // QA sink for Google Sheets export
                              services.AddTapsiQaSink(context.Configuration);
                           // legacy state store removed: services.AddSingleton<ITapsiAutoUpdateStateStore, FileTapsiAutoUpdateStateStore>();
                              // P1: Run-level concurrency lock
                              services.Configure<RunLockOptions>(context.Configuration.GetSection("RunLock"));
                              services.AddSingleton<IRunLock, FileRunLock>();
                              services.AddSingleton<Worker>();
                          })
                        .UseSerilog((hostingContext, services, loggerConfiguration) => loggerConfiguration
                            .ReadFrom.Configuration(hostingContext.Configuration))
                        .UseWindowsService(config =>
                        {
                            config.ServiceName = "Viravin TapsiShop Service";
                        })
                        .Build();

                Log.Information("TapsiShop host built (auto-update). Resolving Worker.");

                var worker = app.Services.GetRequiredService<Worker>();
                var verifier = app.Services.GetRequiredService<TapsiPriceVerificationService>();

                try
                {
                    Log.Information("TapsiShop Worker.StartAsync starting (auto-update).");
                    await worker.StartAsync(data);
                    Log.Information("TapsiShop Worker.StartAsync completed (auto-update).");
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "TapsiShop service crashed in Worker.StartAsync (auto-update).");
                    return 1;
                }

                try
                {
                    Log.Information("Tapsi verification starting (auto-update).");
                    var summary = await verifier.VerifyAsync();
                    Log.Information(
                        "Tapsi verification summary: Checked={CheckedSkuCount}, Ok={VerifiedOkCount}, Mismatch={MismatchCount}, MissingDbPrice={MissingDbPriceCount}, MissingTapsi={MissingTapsiProductCount}",
                        summary.CheckedSkuCount,
                        summary.VerifiedOkCount,
                        summary.MismatchCount,
                        summary.MissingDbPriceCount,
                        summary.MissingTapsiProductCount);

                    if (summary.MismatchCount > 0)
                    {
                        return 1;
                    }

                    return 0;
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Tapsi verification failed (auto-update).");
                    return 1;
                }
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "An unhandled exception occured during auto-update bootstrapping");
                return 1;
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }

        private static async Task<int> RunTapsiProductsSyncAsync(string[] args, double? cliMinScore)
        {
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            try
            {
                Log.Information("TapsiShop product sync starting.");

                using IHost app =
                    Host.CreateDefaultBuilder(args)
                        .ConfigureAppConfiguration((context, config) =>
                        {
                            config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                            config.AddCommandLine(args);
                        })
                        .ConfigureServices((context, services) =>
                        {
                            services.AddDbContext<ApplicationDbContext>(options =>
                            {
                                var cs = context.Configuration.GetConnectionString("DefaultConnection");
                                if (string.IsNullOrWhiteSpace(cs))
                                    cs = context.Configuration.GetConnectionString("VWareDB");

                                if (string.IsNullOrWhiteSpace(cs))
                                {
                                    throw new InvalidOperationException(
                                        "Connection string 'DefaultConnection' or 'VWareDB' is not configured. Check appsettings.json.");
                                }

                                options.UseLazyLoadingProxies()
                                       .UseSqlServer(cs);
                            });

                            services.AddSingleton<CacheService>();
                            services.AddSingleton(typeof(GoogleSheetsHelper));
                            services.Configure<SettingsViewModel>(context.Configuration.GetSection("Settings"));
                            services.Configure<GoogleSheetOptions>(context.Configuration.GetSection("GoogleSheet"));
                            services.Configure<RobotSheetSyncOptions>(context.Configuration.GetSection("RobotSheet"));
                            services.Configure<TapsiShopOptions>(context.Configuration.GetSection("TapsiShop"));
                            services.Configure<TapsiApiOptions>(context.Configuration.GetSection("TapsiApi"));
                            services.Configure<TapsiPricingOptions>(context.Configuration.GetSection("TapsiPricing"));
                            services.Configure<TapsiTokenStoreOptions>(context.Configuration.GetSection("TapsiTokenStore"));
                            services.Configure<SupplierPriceColumnsOptions>(context.Configuration.GetSection("SupplierPriceColumns"));
                            services.AddHttpClient<ITapsiShopApiClient, TapsiShopApiClient>();
                            services.AddSingleton<ITapsiTokenStore, FileTapsiTokenStore>();
                            services.AddSingleton<TapsiTokenManager>();
                            services.AddSingleton<IRobotSheetClient, RobotSheetClient>();
                            services.AddSingleton(new TapsiSyncSettings
                            {
                                MinScoreForMatch = ResolveMinScoreThreshold(context.Configuration, cliMinScore)
                            });
                            services.AddSingleton<ITapsiProductsSyncService, TapsiProductsSyncService>();
                        })
                        .UseSerilog((hostingContext, _, loggerConfiguration) => loggerConfiguration
                            .ReadFrom.Configuration(hostingContext.Configuration))
                        .Build();

                var syncSettings = app.Services.GetRequiredService<TapsiSyncSettings>();
                Log.Information("Using minimum similarity score threshold of {MinScore}% for HSIN/SKU updates.", syncSettings.MinScoreForMatch);

                var syncService = app.Services.GetRequiredService<ITapsiProductsSyncService>();
                await syncService.SyncProductsToRobotSheetAsync();

                Log.Information("TapsiShop product sync completed.");
                return 0;
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "TapsiShop product sync failed.");
                return 1;
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }

        private static void ConfigureCategoryPricingServices(HostBuilderContext context, IServiceCollection services)
        {
            services.Configure<TapsiSupplierSourcingOptions>(context.Configuration.GetSection("TapsiSupplierSourcing"));
            services.Configure<TapsiCategorySourceOptions>(context.Configuration.GetSection("TapsiCategorySource"));
            services.Configure<TapsiCategoryPricingOptions>(context.Configuration.GetSection("TapsiCategoryPricing"));

            var mappingsSection = context.Configuration.GetSection("TapsiCategoryMappings");
            var rawMappings = mappingsSection.Get<Dictionary<string, string>>() ?? new Dictionary<string, string>();
            var normalizedMappings = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var entry in rawMappings)
            {
                var key = entry.Key?.Trim();
                var value = entry.Value?.Trim();
                if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(value))
                {
                    continue;
                }

                normalizedMappings[key] = value;
            }

            services.AddSingleton<IReadOnlyDictionary<string, string>>(normalizedMappings);
            services.AddSingleton<ICategoryProfileResolver, CategoryProfileResolver>();
        }

        private static bool TryParseMinScoreArgument(string[] args, out double? minScoreOverride, out string? errorMessage)
        {
            minScoreOverride = null;
            errorMessage = null;

            for (var i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], "--min-score", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (i + 1 >= args.Length)
                {
                    errorMessage = "Missing value for --min-score; specify a number between 0 and 100.";
                    return false;
                }

                var rawValue = args[i + 1];
                if (!double.TryParse(rawValue, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed))
                {
                    errorMessage = $"Invalid --min-score value '{rawValue}'; expected a number between 0 and 100.";
                    return false;
                }

                if (parsed < 0 || parsed > 100)
                {
                    errorMessage = $"--min-score value {parsed} is out of range; supply a number between 0 and 100.";
                    return false;
                }

                minScoreOverride = parsed;
                return true;
            }

            return true;
        }

        private static double ResolveMinScoreThreshold(IConfiguration configuration, double? cliOverride)
        {
            var configured = configuration.GetValue<double?>("TapsiSync:MinScoreForMatch");
            var resolved = cliOverride ?? configured ?? 95d;
            return Math.Clamp(resolved, 0d, 100d);
        }

        private static TapsiRunMode ParseRunMode(string[] args)
        {
            if (args.Any(a => string.Equals(a, "--qa-mode", StringComparison.OrdinalIgnoreCase)) ||
                args.Any(a => string.Equals(a, "--dry-run", StringComparison.OrdinalIgnoreCase)))
            {
                return TapsiRunMode.QA;
            }

            if (args.Any(a => string.Equals(a, "--verify", StringComparison.OrdinalIgnoreCase)))
            {
                return TapsiRunMode.Verify;
            }

            return TapsiRunMode.Live;
        }

        private static bool TryParseDiffToleranceArgument(string[] args, out decimal? diffToleranceOverride, out string? errorMessage)
        {
            diffToleranceOverride = null;
            errorMessage = null;

            for (var i = 0; i < args.Length; i++)
            {
                if (!string.Equals(args[i], "--diff-tolerance-rial", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (i + 1 >= args.Length)
                {
                    errorMessage = "Missing value for --diff-tolerance-rial; supply a non-negative number.";
                    return false;
                }

                var rawValue = args[i + 1];
                if (!decimal.TryParse(rawValue, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed))
                {
                    errorMessage = $"Invalid --diff-tolerance-rial value '{rawValue}'; expected a number.";
                    return false;
                }

                if (parsed < 0)
                {
                    errorMessage = $"--diff-tolerance-rial value {parsed} is negative; supply a non-negative number.";
                    return false;
                }

                diffToleranceOverride = parsed;
                return true;
            }

            return true;
        }

        private static async Task<int> RunReconcileAsync(string[] args, decimal? diffToleranceOverride)
        {
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            try
            {
                Log.Information("TapsiShop reconciliation starting.");

                using IHost app =
                    Host.CreateDefaultBuilder(args)
                        .ConfigureAppConfiguration((context, config) =>
                        {
                            config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                            config.AddCommandLine(args);
                        })
                        .ConfigureServices((context, services) =>
                        {
                            services.AddDbContext<ApplicationDbContext>(options =>
                            {
                                var cs = context.Configuration.GetConnectionString("DefaultConnection");
                                if (string.IsNullOrWhiteSpace(cs))
                                    cs = context.Configuration.GetConnectionString("VWareDB");

                                if (string.IsNullOrWhiteSpace(cs))
                                {
                                    throw new InvalidOperationException(
                                        "Connection string 'DefaultConnection' or 'VWareDB' is not configured. Check appsettings.json.");
                                }

                                options.UseLazyLoadingProxies()
                                       .UseSqlServer(cs);
                            });

                            services.AddSingleton(typeof(GoogleSheetsHelper));
                            services.Configure<SettingsViewModel>(context.Configuration.GetSection("Settings"));
                            services.Configure<TapsiIndependentPriceOptions>(context.Configuration.GetSection("TapsiIndependentPrice"));
                            services.Configure<TapsiPricingOptions>(context.Configuration.GetSection("TapsiPricing"));
                            services.Configure<GoogleSheetOptions>(context.Configuration.GetSection("GoogleSheet"));
                            services.Configure<TapsiApiOptions>(context.Configuration.GetSection("TapsiApi"));
                            services.Configure<TapsiShopOptions>(context.Configuration.GetSection("TapsiShop"));
                            services.Configure<TapsiTokenStoreOptions>(context.Configuration.GetSection("TapsiTokenStore"));
                            services.Configure<SupplierPriceColumnsOptions>(context.Configuration.GetSection("SupplierPriceColumns"));
                            ConfigureCategoryPricingServices(context, services);

                            services.AddHttpClient();
                            services.AddTapsiCatalogReader();
                            services.AddSingleton<ITapsiTokenStore, FileTapsiTokenStore>();
                            services.AddSingleton<TapsiTokenManager>();
                            services.AddSingleton<ITapsiSupplierPriceProvider, TapsiSupplierPriceProvider>();
                            services.AddSingleton<ITapsiPricingEngine, TapsiPricingEngine>();
                            services.AddSingleton<ITapsiPricingInputMapper, TapsiPricingInputMapper>();
                            services.AddSingleton<TapsiPriceVerificationService>();
                        })
                        .UseSerilog((hostingContext, _, loggerConfiguration) => loggerConfiguration
                            .ReadFrom.Configuration(hostingContext.Configuration))
                        .Build();

                var verifier = app.Services.GetRequiredService<TapsiPriceVerificationService>();
                var apiOptions = app.Services.GetRequiredService<IOptions<TapsiApiOptions>>().Value;
                var tolerance = diffToleranceOverride ?? apiOptions.DiffToleranceRial;
                var report = await verifier.BuildReconciliationReportAsync(apiOptions.ReconcileTopDiffs, tolerance);

                if (apiOptions.ReportEnabled)
                {
                    var reportPath = TapsiReportWriter.WriteReconciliationReport(report, apiOptions.ReportDirectory, $"{apiOptions.ReportPrefix}-reconcile");
                    if (!string.IsNullOrWhiteSpace(reportPath))
                    {
                        Log.Information("Tapsi reconciliation report written to {ReportPath}", reportPath);
                    }
                }

                Log.Information(
                    "Tapsi reconciliation summary: Checked={CheckedSkuCount}, Match={MatchCount}, Mismatch={MismatchCount}, MissingDbPrice={MissingDbPriceCount}, MissingTapsi={MissingTapsiProductCount}",
                    report.CheckedSkuCount,
                    report.MatchCount,
                    report.MismatchCount,
                    report.MissingDbPriceCount,
                    report.MissingTapsiProductCount);

                return report.MismatchCount > 0 ? 1 : 0;
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "TapsiShop reconciliation failed.");
                return 1;
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }

        private static async Task<int> RunWebhookListenerAsync(string[] args)
        {
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            try
            {
                Log.Information("TapsiShop webhook listener starting.");

                using IHost app =
                    Host.CreateDefaultBuilder(args)
                        .ConfigureAppConfiguration((context, config) =>
                        {
                            config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                            config.AddCommandLine(args);
                        })
                        .ConfigureServices((context, services) =>
                        {
                            services.Configure<SettingsViewModel>(context.Configuration.GetSection("Settings"));
                            services.Configure<TapsiWebhookOptions>(context.Configuration.GetSection("TapsiWebhook"));
                            services.AddSingleton<TapsiWebhookListener>();
                        })
                        .UseSerilog((hostingContext, _, loggerConfiguration) => loggerConfiguration
                            .ReadFrom.Configuration(hostingContext.Configuration))
                        .Build();

                var listener = app.Services.GetRequiredService<TapsiWebhookListener>();
                using var cts = new CancellationTokenSource();
                Console.CancelKeyPress += (_, e) =>
                {
                    e.Cancel = true;
                    cts.Cancel();
                    Log.Information("TapsiShop webhook listener stopping (Ctrl+C).");
                };

                await listener.RunAsync(cts.Token);
                return 0;
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "TapsiShop webhook listener failed.");
                return 1;
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }

        /// <summary>
        /// Parses the --mode=VALUE argument.
        /// </summary>
        private static string? ParseMode(string[] args)
        {
            foreach (var arg in args)
            {
                if (arg.StartsWith("--mode=", StringComparison.OrdinalIgnoreCase))
                {
                    return arg.Substring("--mode=".Length).Trim();
                }

                // Also support --mode VALUE format
                var idx = Array.IndexOf(args, arg);
                if (string.Equals(arg, "--mode", StringComparison.OrdinalIgnoreCase) && idx + 1 < args.Length)
                {
                    return args[idx + 1].Trim();
                }
            }

            return null;
        }

        /// <summary>
        /// Runs TapsiShopQA mode: QA-only pricing computation with Google Sheet I/O.
        /// NO Tapsi API calls are made in this mode.
        /// </summary>
        private static async Task<int> RunTapsiShopQaAsync(string[] args)
        {
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            try
            {
                Log.Information("TapsiShopQA mode starting.");

                // CRITICAL: Set guard mode FIRST before any service resolution
                TapsiApiGuard.SetMode(TapsiRunMode.QA);

                using IHost app =
                    Host.CreateDefaultBuilder(args)
                        .ConfigureAppConfiguration((context, config) =>
                        {
                            config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                            config.AddCommandLine(args);
                        })
                        .ConfigureServices((context, services) =>
                        {
                            services.AddDbContext<ApplicationDbContext>(options =>
                            {
                                var cs = context.Configuration.GetConnectionString("DefaultConnection");
                                if (string.IsNullOrWhiteSpace(cs))
                                    cs = context.Configuration.GetConnectionString("VWareDB");

                                if (string.IsNullOrWhiteSpace(cs))
                                {
                                    throw new InvalidOperationException(
                                        "Connection string 'DefaultConnection' or 'VWareDB' is not configured. Check appsettings.json.");
                                }

                                options.UseLazyLoadingProxies()
                                       .UseSqlServer(cs);
                            });

                            services.AddSingleton<CacheService>();
                            services.AddSingleton(typeof(GoogleSheetsHelper));
                            services.Configure<SettingsViewModel>(context.Configuration.GetSection("Settings"));
                            services.Configure<TapsiIndependentPriceOptions>(context.Configuration.GetSection("TapsiIndependentPrice"));
                            services.Configure<TapsiPricingOptions>(context.Configuration.GetSection("TapsiPricing"));
                            services.Configure<GoogleSheetOptions>(context.Configuration.GetSection("GoogleSheet"));
                            services.Configure<TapsiApiOptions>(context.Configuration.GetSection("TapsiApi"));
                            services.Configure<TapsiShopOptions>(context.Configuration.GetSection("TapsiShop"));
                            services.Configure<TapsiTokenStoreOptions>(context.Configuration.GetSection("TapsiTokenStore"));
                            services.Configure<SupplierPriceColumnsOptions>(context.Configuration.GetSection("SupplierPriceColumns"));
                            services.Configure<TapsiShopQaOptions>(context.Configuration.GetSection("TapsiShopQa"));
                            ConfigureCategoryPricingServices(context, services);

                            services.AddHttpClient();
                            services.AddTapsiCatalogReader();

                            services.AddSingleton<ITapsiPriceCalculator, TapsiPriceCalculator>();
                            services.AddSingleton<ITapsiSupplierPriceProvider, TapsiSupplierPriceProvider>();
                            services.AddSingleton<ITapsiPricingEngine, TapsiPricingEngine>();
                            services.AddSingleton<ITapsiPricingInputMapper, TapsiPricingInputMapper>();
                            services.AddSingleton<ITapsiTokenStore, FileTapsiTokenStore>();
                            services.AddSingleton<TapsiTokenManager>();

                            // QA-specific lock
                            services.Configure<RunLockOptions>(opt =>
                            {
                                var qaOpts = context.Configuration.GetSection("TapsiShopQa").Get<TapsiShopQaOptions>();
                                opt.LockFilePath = qaOpts?.LockFilePath ?? Path.Combine("Cache", "Locks", "TapsiShopQA.lock");
                                opt.Enabled = true;
                            });
                            services.AddSingleton<IRunLock, FileRunLock>();

                            // Register the QA runner
                            services.AddScoped<TapsiShopQaRunner>();
                        })
                        .UseSerilog((hostingContext, _, loggerConfiguration) => loggerConfiguration
                            .ReadFrom.Configuration(hostingContext.Configuration))
                        .Build();

                Log.Information("TapsiShopQA host built. Resolving runner.");

                using var scope = app.Services.CreateScope();
                var runner = scope.ServiceProvider.GetRequiredService<TapsiShopQaRunner>();

                using var cts = new CancellationTokenSource();
                Console.CancelKeyPress += (_, e) =>
                {
                    e.Cancel = true;
                    cts.Cancel();
                    Log.Information("TapsiShopQA stopping (Ctrl+C).");
                };

                var summary = await runner.RunAsync(cts.Token);

                Log.Information(
                    "TapsiShopQA completed. RunId={RunId}, Total={Total}, Enabled={Enabled}, Processed={Processed}, " +
                    "Allowed={Allowed}, Blocked={Blocked}, Errors={Errors}, Written={Written}",
                    summary.RunId,
                    summary.TotalRows,
                    summary.EnabledRows,
                    summary.ProcessedRows,
                    summary.AllowedRows,
                    summary.BlockedRows,
                    summary.ErroredRows,
                    summary.RowsWritten);

                // Return non-zero if there were errors
                return summary.ErroredRows > 0 ? 1 : 0;
            }
            catch (OperationCanceledException)
            {
                Log.Warning("TapsiShopQA was cancelled.");
                return 130; // Standard SIGINT exit code
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "TapsiShopQA failed.");
                return 1;
            }
            finally
            {
                Log.CloseAndFlush();
            }
        }
    }
}
