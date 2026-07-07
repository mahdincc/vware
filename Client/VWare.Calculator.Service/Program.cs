using Application.Persistence;
using Domains.Models.Calculator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Serilog;
using VWare.Calculator.Service.Cache;
using VWare.Calculator.Service.Configuration;
using VWare.Calculator.Service.Helper;
using VWare.Calculator.Service.Infrastructure;
using VWare.Calculator.Service.Infrastructure.Qa;
using VWare.Calculator.Service.Infrastructure.Time;
using VWare.SnappShop.Client;

namespace VWare.Calculator.Service
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);

            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", Serilog.Events.LogEventLevel.Warning)
                .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning)
                .CreateBootstrapLogger();

            try
            {
                IHost app =
                    Host.CreateDefaultBuilder(args)
                    .ConfigureAppConfiguration((context, config) =>
                    {
                        //config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                        var env = context.HostingEnvironment;

                        config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
                              .AddJsonFile($"appsettings.{env.EnvironmentName}.json", optional: true, reloadOnChange: true)
                              .AddEnvironmentVariables();
                        //Console.WriteLine(env.EnvironmentName);
                    })
                    .ConfigureServices((context, services) =>
                    {
                        //var connectionString = context.Configuration.GetConnectionString("DefaultConnection");
                        //Console.WriteLine(connectionString);

                        services.AddDbContext<ApplicationDbContext>(options =>
                        {
                            var connectionString = context.Configuration.GetConnectionString("DefaultConnection");
                            options
                                .UseLazyLoadingProxies()
                                .UseSqlServer(connectionString);
                        });

                        services.AddHostedService<Worker>();
                        services.AddSingleton<CacheService>();
                        services.AddSingleton(typeof(GoogleSheetsHelper));
                        services.Configure<SettingsModel>(context.Configuration.GetSection("Settings"));
                        services.Configure<CalculatorFeatureFlags>(context.Configuration.GetSection(CalculatorFeatureFlags.SectionName));

                        // AppClock: Central time service for Tehran business timezone
                        services.Configure<AppClockOptions>(context.Configuration.GetSection("AppClock"));
                        services.AddSingleton<IAppClock, AppClock>();

                        services.AddSingleton<GoogleSheet>();
                        services.AddSingleton<Core>();
                        //services.AddScoped<Core>();
                        services.AddSingleton<SupplierOfferReader>();
                        services.AddSingleton<CalculatorRunTracker>();
                        services.Configure<CrawlerLauncherSettings>(context.Configuration.GetSection("CrawlerAutoTrigger"));
                        services.AddSingleton<CrawlerLauncher>();
                        services.AddSingleton<SuccessTracker>();
                        services.AddSingleton<SmartInventoryResetter>();
                        services.AddSingleton<Price>();
                        services.AddSingleton<Excel>();
                        services.AddSingleton<DbService>();
                        services.AddSingleton<SnappShopProductSyncService>();
                        services.AddSingleton<CsvDataReader>();
                        services.AddSingleton<SnappShopInventoryService>();

                        // SnappShop Client for automation API with OTP fallback
                        services.AddSingleton<SnappShopClientOptions>(sp =>
                        {
                            var cfg = sp.GetRequiredService<IConfiguration>();
                            return new SnappShopClientOptions
                            {
                                BaseUrl = cfg["SnappShop:BaseUrl"] ?? "https://apix.snappshop.ir",
                                AutomationBaseUrl = cfg["SnappShop:AutomationBaseUrl"] ?? "https://apix.snappshop.ir/automation/v1",
                                Token = cfg["SnappShop:Token"] ?? cfg["Settings:Calculator:SnappShop:Token"] ?? "",
                                VendorId = cfg["SnappShop:VendorId"] ?? cfg["Settings:Calculator:SnappShop:ShopCode"] ?? "q7eWZN",
                                ShopCode = cfg["SnappShop:ShopCode"] ?? cfg["Settings:Calculator:SnappShop:ShopCode"] ?? "q7eWZN",
                                UserAgent = cfg["SnappShop:UserAgent"] ?? "REPLACE_WITH_UNIQUE_CODE",
                                AuthMode = SnappShopAuthMode.TokenThenOtp,
                                OtpPhoneNumber = cfg["SnappShop:OtpPhoneNumber"]
                            };
                        });
                        services.AddSingleton<ISnappShopAuthProvider>(sp =>
                        {
                            var opts = sp.GetRequiredService<SnappShopClientOptions>();
                            return new SnappShopCompositeAuthProvider(
                                new SnappShopTokenAuthProvider(opts),
                                new SnappShopOtpAuthProvider(opts));
                        });
                        services.AddSingleton<ISnappShopClient>(sp =>
                        {
                            var auth = sp.GetRequiredService<ISnappShopAuthProvider>();
                            var opts = sp.GetRequiredService<SnappShopClientOptions>();
                            return new SnappShopClient(auth, opts);
                        });
                    })
                    .UseSerilog((hostingContext, services, loggerConfiguration) =>
                    {
                        loggerConfiguration
                            .ReadFrom.Configuration(hostingContext.Configuration) // ǐ� Serilog �� appsettings ��ϡ ��� �����
                            .Enrich.FromLogContext()
                            .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning)
                            .WriteTo.File(
                                Path.Combine(AppContext.BaseDirectory, "logs", "calculator-.log"),
                                rollingInterval: RollingInterval.Day,
                                retainedFileCountLimit: 14,
                                shared: true
                            );
                    })

                     .UseWindowsService(config =>
                     {
                         config.ServiceName = "V-Ware Calculator Service";
                     })
                    .Build();

                var configuration = app.Services.GetRequiredService<IConfiguration>();
                if (configuration.GetValue<bool>("Settings:EnableAutomaticDatabaseMigration"))
                {
                    try
                    {
                        using var scope = app.Services.CreateScope();
                        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                        Log.Information("Calculator: Applying automatic database migrations.");
                        await dbContext.Database.MigrateAsync();
                    }
                    catch (Exception ex)
                    {
                        Log.Error(ex, "Calculator: Automatic database migration failed.");
                        throw;
                    }
                }

                // Handle CLI commands
                if (args.Length > 0)
                {
                    var command = args[0].ToLowerInvariant();
                    switch (command)
                    {
                        case "--qa":
                        case "--export-qa":
                        case "qa":
                            await RunQaExportAsync(app.Services);
                            return;

                        case "--qa-mode":
                        case "qa-mode":
                            // Run full Calculator in QA mode (no SnappShop API updates)
                            await RunCalculatorQaModeAsync(app.Services);
                            return;

                        case "--sync-products":
                        case "sync-products":
                        case "sync":
                            await RunSyncProductsAsync(app.Services);
                            return;

                        case "--help":
                        case "-h":
                        case "help":
                            PrintHelp();
                            return;

                        case "--health":
                        case "health":
                            await RunHealthDiagnosticsAsync();
                            return;

                        default:
                            if (command.StartsWith("-"))
                            {
                                Log.Warning("Unknown command: {Command}. Use --help for available commands.", command);
                            }
                            break;
                    }
                }

                await app.RunAsync();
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

        /// <summary>
        /// Syncs SnappShop products from panel API to database.
        /// This is required before running the Calculator service.
        /// </summary>
        private static async Task RunSyncProductsAsync(IServiceProvider services)
        {
            Log.Warning("Calculator: Starting SnappShop products sync to database...");
            Log.Warning("Calculator: This will fetch products from SnappShop panel and save to DB.");

            try
            {
                using var scope = services.CreateScope();
                var core = scope.ServiceProvider.GetRequiredService<Core>();

                var success = await core.SyncSnappShopProductsToDBAsync();

                if (success)
                {
                    Log.Warning("Calculator: SnappShop products sync completed successfully!");
                }
                else
                {
                    Log.Error("Calculator: SnappShop products sync failed.");
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Calculator: SnappShop products sync failed with exception.");
            }
        }

        /// <summary>
        /// Runs the full Calculator pipeline in QA mode.
        /// This runs the complete pricing logic but writes to Google Sheets instead of SnappShop API.
        /// Uses the SnappShopQA tab in the main spreadsheet.
        /// </summary>
        private static async Task RunCalculatorQaModeAsync(IServiceProvider services)
        {
            Log.Warning("Calculator QA MODE: Starting full Calculator run in QA mode...");
            Log.Warning("Calculator QA MODE: SnappShop API calls are DISABLED");
            Log.Warning("Calculator QA MODE: Results will be written to Google Sheets SnappShopQA tab");

            try
            {
                using var scope = services.CreateScope();
                var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
                var settingsMonitor = scope.ServiceProvider.GetRequiredService<IOptionsMonitor<SettingsModel>>();

                // Override RunMode to QA for this execution
                var settings = settingsMonitor.CurrentValue;
                settings.RunMode = "QA";

                // Set the global guard mode
                SnappShopApiGuard.SetMode(RunMode.QA);

                Log.Warning("Calculator QA MODE: RunMode set to QA, SnappShopApiGuard activated");

                // Get the Core service and run the calculator
                var core = scope.ServiceProvider.GetRequiredService<Core>();
                await core.RunSnappShopUpdateAsync();

                Log.Warning("Calculator QA MODE: Run completed!");
                Log.Warning("Calculator QA MODE: Check SnappShopQA tab in Google Sheets for results");
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("QA mode"))
            {
                Log.Error("Calculator QA MODE: API guard triggered - {Message}", ex.Message);
                Log.Error("Calculator QA MODE: This means there's a code path that tried to call SnappShop API in QA mode!");
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Calculator QA MODE: Run failed with exception");
            }
        }

        /// <summary>
        /// Runs the QA export to Google Sheets.
        /// Uses the same data flow as the real Calculator:
        /// 1. Reads from "Robot - Data Model" sheet
        /// 2. Calls Price.GetPriceListFromCrawlerDBAsync() for supplier prices
        /// 3. Calculates final price using Engine
        /// 4. Exports to "SnappShop - Data Model" sheet
        /// </summary>
        private static async Task RunQaExportAsync(IServiceProvider services)
        {
            Log.Warning("Calculator QA: Starting QA export to Google Sheets...");
            Log.Warning("Calculator QA: Source sheet: Robot - Data Model");
            Log.Warning("Calculator QA: Target sheet: SnappShop - Data Model");

            try
            {
                using var scope = services.CreateScope();

                // Get all required services (same as real Calculator)
                var price = scope.ServiceProvider.GetRequiredService<Price>();
                var googleSheet = scope.ServiceProvider.GetRequiredService<GoogleSheet>();
                var settingsMonitor = scope.ServiceProvider.GetRequiredService<IOptionsMonitor<SettingsModel>>();

                var qaService = new CalculatorQaService(price, googleSheet, settingsMonitor);
                var exporter = new GoogleSheetsCalculatorQaExporter();

                // Build QA results using the same data flow as real Calculator
                Log.Warning("Calculator QA: Building pricing results from Robot - Data Model sheet...");
                var results = await qaService.BuildQaResultsAsync();

                if (!results.Any())
                {
                    Log.Warning("Calculator QA: No results found to export. Check sheet data and supplier prices.");
                    return;
                }

                Log.Warning("Calculator QA: Exporting {Count} results to Google Sheets...", results.Count);

                // Export to Google Sheets
                var exportResult = await exporter.ExportAsync(results);

                if (exportResult.Success)
                {
                    Log.Warning("Calculator QA: Export completed successfully!");
                    Log.Warning("Calculator QA: Matched: {Processed}, Not found in sheet: {NotFound}",
                        exportResult.RecordsProcessed, exportResult.RecordsNotFound);
                }
                else
                {
                    Log.Error("Calculator QA: Export failed. Error: {Error}", exportResult.Error);
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Calculator QA: Export failed with exception.");
            }
        }

        /// <summary>
        /// Prints CLI help information.
        /// </summary>
        private static void PrintHelp()
        {
            Console.WriteLine();
            Console.WriteLine("VWare Calculator Service - CLI Commands");
            Console.WriteLine("========================================");
            Console.WriteLine();
            Console.WriteLine("Usage: VWare.Calculator.Service.exe [command]");
            Console.WriteLine();
            Console.WriteLine("Commands:");
            Console.WriteLine("  (no args)        Run the Calculator service normally (Live mode)");
            Console.WriteLine("  --qa-mode        Run full Calculator in QA mode (no SnappShop API updates)");
            Console.WriteLine("                   Results written to SnappShopQA tab in Google Sheets");
            Console.WriteLine("  --sync-products  Sync SnappShop products from panel API to database");
            Console.WriteLine("                   (Required before first run or after product changes)");
            Console.WriteLine("  --qa             Export QA data to Google Sheets (legacy, SnappShop - Data Model)");
            Console.WriteLine("  --export-qa      Same as --qa");
            Console.WriteLine("  --health         Generate health diagnostics report for troubleshooting");
            Console.WriteLine("  --help, -h       Show this help message");
            Console.WriteLine();
            Console.WriteLine("Run Modes:");
            Console.WriteLine("  Live (default)   Updates SnappShop panel via API");
            Console.WriteLine("  QA               Runs full pipeline but writes to Google Sheets instead");
            Console.WriteLine("                   Set 'RunMode': 'QA' in appsettings.json or use --qa-mode");
            Console.WriteLine();
            Console.WriteLine("Examples:");
            Console.WriteLine("  VWare.Calculator.Service.exe                  # Run as service (Live mode)");
            Console.WriteLine("  VWare.Calculator.Service.exe --qa-mode        # Run once in QA mode");
            Console.WriteLine("  VWare.Calculator.Service.exe --sync-products  # Sync products to DB first");
            Console.WriteLine("  VWare.Calculator.Service.exe --qa             # Legacy QA export");
            Console.WriteLine("  VWare.Calculator.Service.exe --health         # Generate diagnostics");
            Console.WriteLine();
        }

        /// <summary>
        /// Generates health diagnostics report for troubleshooting.
        /// </summary>
        private static async Task RunHealthDiagnosticsAsync()
        {
            Console.WriteLine("VWare Calculator - Generating Health Diagnostics...");
            Console.WriteLine();

            try
            {
                var baseDir = AppContext.BaseDirectory;
                var version = typeof(Program).Assembly.GetName().Version?.ToString() ?? "0.0.0";

                var collector = new VWare.Diagnostics.Collectors.CalculatorHealthCollector(baseDir, "output", "logs", "input");

                // Collect health report
                var report = await collector.CollectAsync(version);

                // Collect log tail
                var logTail = await collector.CollectLogTailAsync();

                // Collect sample failures
                var failures = await collector.CollectSampleFailuresAsync();

                // Generate text report
                var textReport = collector.GenerateTextReport(report);

                // Ensure diagnostics directory exists
                var diagnosticsDir = Path.Combine(baseDir, "diagnostics");
                Directory.CreateDirectory(diagnosticsDir);

                // Write outputs
                var jsonPath = Path.Combine(diagnosticsDir, "calculator-health.json");
                var txtPath = Path.Combine(diagnosticsDir, "calculator-health.txt");
                var logTailPath = Path.Combine(diagnosticsDir, "calculator-logs-tail.txt");
                var failuresPath = Path.Combine(diagnosticsDir, "calculator-sample-failures.jsonl");

                var jsonOptions = new System.Text.Json.JsonSerializerOptions { WriteIndented = true };
                await File.WriteAllTextAsync(jsonPath, System.Text.Json.JsonSerializer.Serialize(report, jsonOptions));
                await File.WriteAllTextAsync(txtPath, textReport);
                await File.WriteAllTextAsync(logTailPath, logTail);

                if (failures.Count > 0)
                {
                    var failuresJson = string.Join(Environment.NewLine,
                        failures.Select(f => System.Text.Json.JsonSerializer.Serialize(f, jsonOptions)));
                    await File.WriteAllTextAsync(failuresPath, failuresJson);
                }

                Console.WriteLine("Health diagnostics generated:");
                Console.WriteLine($"  {jsonPath}");
                Console.WriteLine($"  {txtPath}");
                Console.WriteLine($"  {logTailPath}");
                if (failures.Count > 0)
                    Console.WriteLine($"  {failuresPath}");

                Console.WriteLine();
                Console.WriteLine(textReport);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Error generating health diagnostics");
                Console.Error.WriteLine($"Error generating health diagnostics: {ex.Message}");
            }
        }
    }
}


