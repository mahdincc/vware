using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using Application.Persistence;
using Crawler.Clients;
using Crawler.Infrastructure;
using Crawler.Providers;
using Domains.Enums;
using Domains.Models.Calculator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Serilog;
using VWare.Crawler.Service;
using VWare.Crawler.Service.Configuration;
using VWare.Crawler.Service.Execution;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Sinks;
using VWare.Crawler.Service.Core.AI;
using VWare.Crawler.Service.Shops;
using VWare.Crawler.Service.Sources;
using VWare.Crawler.Service.CrawlerGenerator;
using VWare.Crawler.Service.Core.AI.Training;

var cli = CrawlCliOptions.Parse(args);
if (cli.ShowHelp)
{
    PrintUsage();
    return 0;
}

// Handle link filler mode separately
if (cli.LinkFiller)
{
    return await RunLinkFillerAsync(args, cli);
}

// Handle crawler generator mode separately
if (cli.GenerateCrawler)
{
    return await RunCrawlerGeneratorAsync(args, cli);
}

// Handle link matcher training mode separately
if (cli.TrainLinkMatcher)
{
    return await RunLinkMatcherTrainingAsync(args, cli);
}

var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
var configuration = BuildConfiguration(environment, cli);
Mobile140ApiClientOptions.Default = configuration.GetSection("Mobile140").Get<Mobile140ApiClientOptions>() ?? new Mobile140ApiClientOptions();
var defaultConnectionString = configuration.GetConnectionString("DefaultConnection");
var activeDatabaseName = ExtractDatabaseName(defaultConnectionString);

var settings = configuration.GetSection("CrawlerService").Get<CrawlerServiceSettings>() ?? new CrawlerServiceSettings();
ApplyCliOverrides(settings, cli);

var source = ParseSource(settings.Source);

Shop? shopFilter = null;
if (!string.IsNullOrWhiteSpace(cli.Shop))
{
    if (!Enum.TryParse(cli.Shop, true, out Shop parsedShop))
    {
        Console.WriteLine($"Unsupported shop '{cli.Shop}'.");
        return 1;
    }

    shopFilter = parsedShop;
}

var seeds = ParseSeeds(cli.Seeds);
if (source == VWare.Crawler.Service.Domain.CrawlSource.Fixtures && !shopFilter.HasValue)
{
    Console.WriteLine("Missing --shop argument for Fixtures mode.");
    PrintUsage();
    return 1;
}

if (source == VWare.Crawler.Service.Domain.CrawlSource.Seeds && !shopFilter.HasValue)
{
    Console.WriteLine("Missing --shop argument for Seeds mode.");
    PrintUsage();
    return 1;
}

if (source == VWare.Crawler.Service.Domain.CrawlSource.Seeds && seeds.Count == 0)
{
    Console.WriteLine("Missing --seeds argument for Seeds mode.");
    PrintUsage();
    return 1;
}

var max = settings.Max ?? 0;
if (cli.Smoke && max <= 0)
{
    max = 5;
}
var correlationId = string.IsNullOrWhiteSpace(cli.CorrelationId)
    ? Guid.NewGuid().ToString("N")
    : cli.CorrelationId;
var runId = Guid.NewGuid().ToString("N");

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(configuration)
    .Enrich.FromLogContext()
    .CreateLogger();

Log.Information("VWare.Crawler.Service connecting to database {Database}", activeDatabaseName ?? "unknown");

// Reset circuit breaker if requested
if (cli.ResetCircuit)
{
    KalamikProvider.ResetCircuitBreaker();
}

try
{
    var host = Host.CreateDefaultBuilder(args)
        .ConfigureLogging(logging => logging.ClearProviders())
        .UseSerilog((context, _, loggerConfiguration) =>
        {
            loggerConfiguration
                .ReadFrom.Configuration(context.Configuration)
                .Enrich.FromLogContext();
        })
        .ConfigureServices((context, services) =>
        {
            var runRequest = new VWare.Crawler.Service.Domain.CrawlRunRequest
            {
                Source = source,
                ShopFilter = shopFilter,
                Max = max,
                Variants = settings.Variants,
                UseDb = settings.UseDb,
                OutputPath = settings.OutputPath,
                FixturesPath = settings.FixturesPath,
                ConnectionString = defaultConnectionString,
                RunKey = null,
                Seeds = seeds.Count == 0 ? null : seeds,
                CorrelationId = correlationId,
                RunId = runId,
                Environment = context.HostingEnvironment.EnvironmentName,
                IsSmokeRun = cli.Smoke
            };

            services.AddSingleton(settings);
            services.Configure<SettingsModel>(configuration.GetSection("Settings"));
            services.AddSingleton<GoogleSheetsHelper>();
            services.AddSingleton<GoogleSheetClient>();
            services.AddSingleton<GoogleSheetRobotDataModelReader>();
            services.AddSingleton<ShopRuntimeProfileResolver>();
            services.AddSingleton<ShopMappingResolver>();
            services.AddSingleton<SupplierPriceSelector>();
            services.Configure<SnappShopWarrantyOptions>(configuration.GetSection("SnappShopWarranty"));
            services.AddScoped<SupplierOfferPricePersister>();
            services.AddSingleton<FixtureCrawlProvider>();
            services.AddSingleton<ShopThrottle>(sp => new ShopThrottle(settings.Throttling));
            services.AddSingleton<ShopParserRegistry>();
            services.AddSingleton<INormalizer, DefaultNormalizer>();
            services.AddSingleton<KalamikProvider>();
            services.AddSingleton<IShopPageParser, KalamikFixtureParser>();
            services.AddSingleton<IShopPageParser, SnappShopFixtureParser>();
            services.AddSingleton<IShopPageParser, GooshiOnlineFixtureParser>();
            services.AddSingleton<IShopPageParser, Mobile140FixtureParser>();
            services.AddSingleton<MethodExecutorResolver>();
            services.AddSingleton<IMethodExecutor, LiveMethodExecutor>();
            services.AddSingleton<IMethodExecutor, FixtureMethodExecutor>();
            services.AddSingleton<IShopCrawler, ShopCrawler>();
            services.AddScoped<InputSourceResolver>();
            services.AddScoped<RobotSheetInputSource>();
            services.AddScoped<FixtureInputSource>();
            services.AddScoped<SeedInputSource>();
            services.AddScoped<IInputSource>(sp => sp.GetRequiredService<RobotSheetInputSource>());
            services.AddScoped<IInputSource>(sp => sp.GetRequiredService<FixtureInputSource>());
            services.AddScoped<IInputSource>(sp => sp.GetRequiredService<SeedInputSource>());
            services.AddScoped<RobotSheetResultSink>();
            services.AddScoped<CrawlResultSink>();
            services.AddScoped<CrawlPipeline>();
            services.Configure<CrawlersQaOptions>(configuration.GetSection("CrawlersQA"));

            // Claude AI services for product matching
            services.Configure<ClaudeOptions>(configuration.GetSection(ClaudeOptions.SectionName));
            services.AddSingleton<IClaudeClient, ClaudeClient>();
            services.AddSingleton<ILinkMatcher, ClaudeLinkMatcher>();
            services.AddSingleton<ICrawlerQaExporter>(sp =>
            {
                var options = sp.GetRequiredService<IOptions<CrawlersQaOptions>>().Value;
                if (!options.Enabled)
                {
                    var logger = sp.GetRequiredService<ILogger<GoogleSheetsCrawlerQaExporter>>();
                    logger.LogWarning("Crawler QA export is disabled (CrawlersQA:Enabled=false).");
                    return NullCrawlerQaExporter.Instance;
                }

                return ActivatorUtilities.CreateInstance<GoogleSheetsCrawlerQaExporter>(sp);
            });

            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(configuration.GetConnectionString("DefaultConnection")));

            // Configure HttpClient factory with connection pooling for crawler requests
            services.AddHttpClient("CrawlerClient", client =>
            {
                client.Timeout = TimeSpan.FromSeconds(30);
                client.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
                client.DefaultRequestHeaders.Add("Accept-Language", "fa-IR,fa;q=0.9,en-US;q=0.8,en;q=0.7");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                MaxConnectionsPerServer = 10,
                EnableMultipleHttp2Connections = true
            });

            services.AddScoped<ICrawlRepository, CrawlerRepository>();
            services.AddScoped<ISnappShopWarrantyResolver, SnappShopWarrantyResolver>();
            services.AddSingleton(runRequest);
            services.AddHostedService<CrawlerWorker>();
        })
        .Build();

    await ValidateStartupAsync(host.Services);
    await host.RunAsync();
    return 0;
}
catch (Exception ex)
{
    Log.Fatal(ex, "Crawler service terminated unexpectedly.");
    return 1;
}
finally
{
    // Clean up pooled browser instance
    StealthChromeFactory.ReleasePooled();
    Log.CloseAndFlush();
}

static IConfigurationRoot BuildConfiguration(string environment, CrawlCliOptions cli)
{
    var builder = new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
        .AddJsonFile($"appsettings.{environment}.json", optional: true, reloadOnChange: false)
        .AddEnvironmentVariables(prefix: "VWARE_CRAWLER_");

    if (!string.IsNullOrWhiteSpace(cli.ConnectionString))
    {
        var overrides = new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = cli.ConnectionString
        };
        builder.AddInMemoryCollection(overrides);
    }

    return builder.Build();
}

static void ApplyCliOverrides(CrawlerServiceSettings settings, CrawlCliOptions cli)
{
    if (!string.IsNullOrWhiteSpace(cli.Source))
    {
        settings.Source = cli.Source!;
    }

    if (!string.IsNullOrWhiteSpace(cli.FixturesPath))
    {
        settings.FixturesPath = cli.FixturesPath;
    }

    if (cli.Max.HasValue)
    {
        settings.Max = cli.Max.Value;
    }

    if (!string.IsNullOrWhiteSpace(cli.Output))
    {
        settings.OutputPath = cli.Output;
    }

    if (!string.IsNullOrWhiteSpace(cli.Variants))
    {
        settings.Variants = cli.Variants;
    }

    if (cli.UseDb.HasValue)
    {
        settings.UseDb = cli.UseDb.Value;
    }
}

static VWare.Crawler.Service.Domain.CrawlSource ParseSource(string? source)
{
    if (string.IsNullOrWhiteSpace(source))
    {
        return VWare.Crawler.Service.Domain.CrawlSource.Live;
    }

    if (string.Equals(source, "fixtures", StringComparison.OrdinalIgnoreCase))
    {
        return VWare.Crawler.Service.Domain.CrawlSource.Fixtures;
    }

    if (string.Equals(source, "seeds", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(source, "seed", StringComparison.OrdinalIgnoreCase))
    {
        return VWare.Crawler.Service.Domain.CrawlSource.Seeds;
    }

    return VWare.Crawler.Service.Domain.CrawlSource.Live;
}

static List<string> ParseSeeds(string? seeds)
{
    if (string.IsNullOrWhiteSpace(seeds))
    {
        return new List<string>();
    }

    return seeds
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(seed => !string.IsNullOrWhiteSpace(seed))
        .ToList();
}

static async Task ValidateStartupAsync(IServiceProvider services)
{
    using var scope = services.CreateScope();
    var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
    var shopsSection = configuration.GetSection("CrawlerService:Shops");
    if (shopsSection.Exists() && shopsSection.GetChildren().Any())
    {
        throw new InvalidOperationException(
            "CrawlerService.Shops is no longer supported. Remove the CrawlerService:Shops block and use Settings.Calculator.* only.");
    }

    var settings = scope.ServiceProvider.GetRequiredService<IOptions<SettingsModel>>().Value;
    var resolver = scope.ServiceProvider.GetRequiredService<ShopRuntimeProfileResolver>();
    var profiles = resolver.Build(settings);
    var invalid = profiles.Values
        .Where(profile => profile.IsActive && !ShopMethodSupport.IsSupported(profile.Shop, profile.Method))
        .Select(profile => $"{profile.Shop} ({profile.Method})")
        .ToList();

    if (invalid.Count > 0)
    {
        var message = $"Unsupported crawler method for active shops: {string.Join(", ", invalid)}.";
        throw new InvalidOperationException(message);
    }

    var runRequest = scope.ServiceProvider.GetRequiredService<VWare.Crawler.Service.Domain.CrawlRunRequest>();
    if (runRequest.UseDb)
    {
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger("CrawlerStartup");
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        try
        {
            if (!await dbContext.Database.CanConnectAsync())
            {
                throw new InvalidOperationException("Cannot connect to the crawler database.");
            }

            var pending = (await dbContext.Database.GetPendingMigrationsAsync()).ToList();
            if (pending.Count > 0)
            {
                if (settings.EnableAutomaticDatabaseMigration)
                {
                    logger.LogInformation(
                        "Applying {Count} pending database migrations for crawler service.",
                        pending.Count);
                    await dbContext.Database.MigrateAsync();
                }
                else
                {
                    throw new InvalidOperationException(
                        "Crawler database has pending migrations. Run: dotnet ef database update --project Domains/Persistence --startup-project Client/VWare.Crawler.Service");
                }
            }
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "Crawler database is not ready. Apply migrations or disable DB writes with --useDb false.",
                ex);
        }
    }

    await Task.CompletedTask;
}

static void PrintUsage()
{
    Console.WriteLine("VWare.Crawler.Service usage:");
    Console.WriteLine();
    Console.WriteLine("CRAWLER MODE:");
    Console.WriteLine("  --shop <name>             Shop enum name (required for Fixtures).");
    Console.WriteLine("  --source Fixtures|Live|Seeds  Crawl source (Live uses Robot sheet).");
    Console.WriteLine("  --fixturesPath <path>     Fixtures root or file path.");
    Console.WriteLine("  --max <N>                 Max pages/rows to crawl.");
    Console.WriteLine("  --output <path>           Output JSONL path.");
    Console.WriteLine("  --variants <value>        Variant mode hint.");
    Console.WriteLine("  --useDb true|false        Enable DB persistence.");
    Console.WriteLine("  --seeds <csv>             Comma-separated seed URLs (Seeds mode).");
    Console.WriteLine("  --correlationId <id>      Override correlation id.");
    Console.WriteLine("  --smoke                   Run a smoke crawl with no DB writes.");
    Console.WriteLine("  --connectionString <cs>   Override DB connection string.");
    Console.WriteLine("  --resetCircuit            Reset circuit breaker before crawling (clears CAPTCHA cooldown).");
    Console.WriteLine();
    Console.WriteLine("LINK FILLER MODE:");
    Console.WriteLine("  --linkfiller              Run in link filler mode (auto-fill supplier links).");
    Console.WriteLine("  --shop <name>             Target shop to find links for (required).");
    Console.WriteLine("  --max <N>                 Max products to process (0 = unlimited).");
    Console.WriteLine("  --minconfidence <score>   Minimum confidence score 0-10 (default: 7.0).");
    Console.WriteLine();
    Console.WriteLine("CRAWLER GENERATOR MODE:");
    Console.WriteLine("  --generate-crawler        Run in crawler generator mode.");
    Console.WriteLine("  --shop <name>             New shop name (required).");
    Console.WriteLine("  --record-url <url>        Product URL to record HAR from.");
    Console.WriteLine("  --har-file <path>         Path to existing HAR file to analyze.");
    Console.WriteLine("  --output-dir <path>       Output directory for generated code.");
    Console.WriteLine("  --no-headless             Show browser window during recording.");
    Console.WriteLine();
    Console.WriteLine("EXAMPLES:");
    Console.WriteLine("  # Crawler mode");
    Console.WriteLine("  dotnet run --source Live --max 50");
    Console.WriteLine();
    Console.WriteLine("  # Link filler mode");
    Console.WriteLine("  dotnet run --linkfiller --shop Mobile140");
    Console.WriteLine("  dotnet run --linkfiller --shop Farnaa --max 10 --minconfidence 8.0");
    Console.WriteLine();
    Console.WriteLine("  # Crawler generator mode (record HAR)");
    Console.WriteLine("  dotnet run --generate-crawler --shop NewShop --record-url \"https://newshop.ir/product/123\"");
    Console.WriteLine("  dotnet run --generate-crawler --shop NewShop --record-url \"https://newshop.ir/product/123\" --no-headless");
    Console.WriteLine();
    Console.WriteLine("  # Crawler generator mode (analyze existing HAR)");
    Console.WriteLine("  dotnet run --generate-crawler --shop NewShop --har-file \"./hars/newshop.har\"");
    Console.WriteLine();
    Console.WriteLine("LINK MATCHER TRAINING MODE:");
    Console.WriteLine("  --train-linkmatcher       Run link matcher training from CSV data.");
    Console.WriteLine("  --shop <name>             Target shop to train matcher for (required).");
    Console.WriteLine("  --training-data <path>    Path to CSV training data (default: Data/V ware - Robot - Data Model.csv).");
    Console.WriteLine("  --validation-samples <N>  Number of samples for validation (default: all).");
    Console.WriteLine("  --compare-ai              Compare trained matcher with AI matcher.");
    Console.WriteLine();
    Console.WriteLine("  # Train link matcher for Mobile140");
    Console.WriteLine("  dotnet run --train-linkmatcher --shop Mobile140");
    Console.WriteLine("  dotnet run --train-linkmatcher --shop Mobile140 --validation-samples 100 --compare-ai");
}

static async Task<int> RunLinkFillerAsync(string[] args, CrawlCliOptions cli)
{
    // Validate required arguments
    if (string.IsNullOrWhiteSpace(cli.Shop))
    {
        Console.WriteLine("Error: --shop is required for link filler mode.");
        Console.WriteLine("Example: dotnet run --linkfiller --shop Mobile140");
        return 1;
    }

    if (!Enum.TryParse(cli.Shop, true, out Shop targetShop))
    {
        Console.WriteLine($"Error: Unknown shop '{cli.Shop}'.");
        Console.WriteLine("Available shops: Mobile140, GooshiOnline, Farnaa, Lipak, TechnoLife");
        return 1;
    }

    var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
    var configuration = BuildConfiguration(environment, cli);

    Log.Logger = new LoggerConfiguration()
        .ReadFrom.Configuration(configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    Log.Information("Starting Link Filler for {Shop}", targetShop);

    try
    {
        var services = new ServiceCollection();

        // Register configuration
        services.AddSingleton<IConfiguration>(configuration);
        services.Configure<SettingsModel>(configuration.GetSection("Settings"));
        services.Configure<ClaudeOptions>(configuration.GetSection(ClaudeOptions.SectionName));

        // Register logging
        services.AddLogging(builder => builder.AddSerilog(dispose: true));

        // Register Google Sheets services
        services.AddSingleton<GoogleSheetsHelper>();
        services.AddSingleton<GoogleSheetClient>();
        services.AddSingleton<GoogleSheetRobotDataModelReader>();

        // Register Claude AI services
        services.AddSingleton<IClaudeClient, ClaudeClient>();
        services.AddSingleton<ILinkMatcher, ClaudeLinkMatcher>();

        // Register HttpClient factory
        services.AddHttpClient("CrawlerClient", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
            client.DefaultRequestHeaders.Add("Accept-Language", "fa-IR,fa;q=0.9,en-US;q=0.8,en;q=0.7");
        });

        // Register link filler
        services.AddSingleton<LinkFillerRunner>();

        var serviceProvider = services.BuildServiceProvider();

        // Run the link filler
        var linkFiller = serviceProvider.GetRequiredService<LinkFillerRunner>();
        var max = cli.Max ?? 0;

        var result = await linkFiller.RunAsync(
            targetShop,
            maxProducts: max,
            minConfidence: cli.MinConfidence,
            cancellationToken: default);

        // Print summary
        Console.WriteLine();
        Console.WriteLine("=== Link Filler Summary ===");
        Console.WriteLine($"Target Shop: {result.TargetShop}");
        Console.WriteLine($"Total Rows:  {result.TotalRows}");
        Console.WriteLine($"Filled:      {result.Filled}");
        Console.WriteLine($"Skipped:     {result.Skipped}");
        Console.WriteLine($"Errors:      {result.Errors}");

        if (!string.IsNullOrEmpty(result.Error))
        {
            Console.WriteLine($"Error:       {result.Error}");
            return 1;
        }

        if (result.FilledLinks.Count > 0)
        {
            Console.WriteLine();
            Console.WriteLine("Filled Links:");
            foreach (var link in result.FilledLinks)
            {
                Console.WriteLine($"  Row {link.RowNumber}: {link.SourceTitle}");
                Console.WriteLine($"    -> {link.MatchedUrl} (score: {link.ConfidenceScore:F1})");
            }
        }

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Link filler terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static async Task<int> RunCrawlerGeneratorAsync(string[] args, CrawlCliOptions cli)
{
    // Validate required arguments
    if (string.IsNullOrWhiteSpace(cli.Shop))
    {
        Console.WriteLine("Error: --shop is required for crawler generator mode.");
        Console.WriteLine("Example: dotnet run --generate-crawler --shop NewShop --record-url \"https://newshop.ir/product/123\"");
        return 1;
    }

    if (string.IsNullOrWhiteSpace(cli.RecordUrl) &&
        string.IsNullOrWhiteSpace(cli.HarFile) &&
        string.IsNullOrWhiteSpace(cli.FixtureFile) &&
        !cli.Optimize)
    {
        Console.WriteLine("Error: One of --record-url, --har-file, --fixture-file, or --optimize is required.");
        Console.WriteLine("Examples:");
        Console.WriteLine("  Record from URL:      dotnet run --generate-crawler --shop NewShop --record-url \"https://...\"");
        Console.WriteLine("  Analyze HAR file:     dotnet run --generate-crawler --shop NewShop --har-file \"./file.har\"");
        Console.WriteLine("  Analyze fixture:      dotnet run --generate-crawler --shop Snappshop --fixture-file \"./Fixtures/Snappshop/product.txt\"");
        Console.WriteLine("  Optimize existing:    dotnet run --generate-crawler --shop Snappshop --optimize");
        return 1;
    }

    var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
    var configuration = BuildConfiguration(environment, cli);

    Log.Logger = new LoggerConfiguration()
        .ReadFrom.Configuration(configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    Log.Information("Starting Crawler Generator for {Shop}", cli.Shop);

    try
    {
        var services = new ServiceCollection();

        // Register configuration
        services.AddSingleton<IConfiguration>(configuration);
        services.Configure<CrawlerGeneratorOptions>(configuration.GetSection(CrawlerGeneratorOptions.SectionName));

        // Apply CLI overrides to options
        services.PostConfigure<CrawlerGeneratorOptions>(options =>
        {
            options.Headless = cli.Headless;
            if (!string.IsNullOrWhiteSpace(cli.OutputDir))
            {
                options.CodeOutputDirectory = cli.OutputDir;
            }
        });

        // Register logging
        services.AddLogging(builder => builder.AddSerilog(dispose: true));

        // Register Claude AI services
        services.Configure<ClaudeOptions>(configuration.GetSection(ClaudeOptions.SectionName));
        services.AddSingleton<IClaudeClient, ClaudeClient>();
        services.AddSingleton<IHarAnalyzer, ClaudeHarAnalyzer>();

        // Register crawler generator services
        services.AddSingleton<HarRecorder>();
        services.AddSingleton<HarParser>();
        services.AddSingleton<CrawlerCodeGenerator>();
        services.AddSingleton<CrawlerGeneratorRunner>();

        var serviceProvider = services.BuildServiceProvider();

        // Run the crawler generator
        var generator = serviceProvider.GetRequiredService<CrawlerGeneratorRunner>();

        // Handle optimize mode separately
        if (cli.Optimize)
        {
            var fixturesPath = cli.FixturesPath
                ?? Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "Test", "VWare.Crawler.Lab", "Fixtures"));

            var optimizeResult = await generator.OptimizeExistingCrawlerAsync(cli.Shop, fixturesPath, cancellationToken: default);

            // Print optimization summary
            Console.WriteLine();
            Console.WriteLine("=== Crawler Optimization Summary ===");
            Console.WriteLine($"Shop:              {optimizeResult.ShopName}");
            Console.WriteLine($"Duration:          {optimizeResult.Duration.TotalSeconds:F1}s");
            Console.WriteLine($"Fixtures Analyzed: {optimizeResult.SuccessfulAnalyses}/{optimizeResult.TotalFixtures}");

            if (optimizeResult.ExistingParserPath != null)
            {
                Console.WriteLine($"Existing Parser:   {optimizeResult.ExistingParserPath}");
            }

            if (optimizeResult.Suggestions.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("=== Optimization Suggestions ===");
                foreach (var suggestion in optimizeResult.Suggestions)
                {
                    var priority = suggestion.Priority switch
                    {
                        SuggestionPriority.Critical => "[CRITICAL]",
                        SuggestionPriority.High => "[HIGH]",
                        SuggestionPriority.Medium => "[MEDIUM]",
                        _ => "[LOW]"
                    };
                    Console.WriteLine($"{priority} {suggestion.Title}");
                    Console.WriteLine($"  {suggestion.Description}");
                    if (!string.IsNullOrEmpty(suggestion.CodeSnippet))
                    {
                        Console.WriteLine();
                        Console.WriteLine("  Code:");
                        foreach (var line in suggestion.CodeSnippet.Split('\n').Take(10))
                        {
                            Console.WriteLine($"    {line}");
                        }
                        Console.WriteLine();
                    }
                }
            }

            if (!optimizeResult.Success)
            {
                Console.WriteLine($"Error: {optimizeResult.Error}");
                return 1;
            }

            return 0;
        }

        CrawlerGeneratorResult result;

        if (!string.IsNullOrWhiteSpace(cli.RecordUrl))
        {
            // Record mode: record HAR from URL
            result = await generator.RecordAndAnalyzeAsync(
                cli.Shop,
                cli.RecordUrl,
                cancellationToken: default);
        }
        else if (!string.IsNullOrWhiteSpace(cli.FixtureFile))
        {
            // Fixture mode: analyze existing fixture file
            result = await generator.AnalyzeFixtureFileAsync(cli.Shop, cli.FixtureFile, cancellationToken: default);
        }
        else
        {
            // HAR mode: analyze existing HAR file
            result = await generator.AnalyzeHarFileAsync(cli.Shop, cli.HarFile!, cancellationToken: default);
        }

        // Print summary
        Console.WriteLine();
        Console.WriteLine("=== Crawler Generator Summary ===");
        Console.WriteLine($"Shop:        {result.ShopName}");
        Console.WriteLine($"URL:         {result.ProductUrl ?? "N/A"}");
        Console.WriteLine($"Duration:    {result.Duration.TotalSeconds:F1}s");

        if (result.RecordingResult != null)
        {
            Console.WriteLine($"HAR File:    {result.RecordingResult.HarPath}");
            Console.WriteLine($"Screenshot:  {result.RecordingResult.ScreenshotPath}");
            Console.WriteLine($"HTML File:   {result.RecordingResult.HtmlPath}");
            Console.WriteLine($"Requests:    {result.RecordingResult.RequestCount}");
            Console.WriteLine($"Responses:   {result.RecordingResult.ResponseCount}");
        }

        if (result.AnalysisData != null)
        {
            Console.WriteLine();
            Console.WriteLine("=== HAR Analysis ===");
            Console.WriteLine($"Total Entries:     {result.AnalysisData.Entries.Count}");
            Console.WriteLine($"API Requests:      {result.AnalysisData.ApiRequests.Count}");
            Console.WriteLine($"HTML Requests:     {result.AnalysisData.HtmlRequests.Count}");
            Console.WriteLine($"Product APIs:      {result.AnalysisData.ProductApiCandidates.Count}");

            if (result.AnalysisData.ProductApiCandidates.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("Potential Product API Endpoints:");
                foreach (var api in result.AnalysisData.ProductApiCandidates.Take(5))
                {
                    Console.WriteLine($"  {api.Method} {api.Url}");
                }
            }
        }

        // Show AI analysis results
        if (result.AiAnalysis != null)
        {
            Console.WriteLine();
            Console.WriteLine("=== AI Analysis Results ===");
            if (result.AiAnalysis.Success)
            {
                Console.WriteLine($"Recommended Method: {result.AiAnalysis.RecommendedMethod}");
                Console.WriteLine($"Confidence:         {result.AiAnalysis.Confidence:F1}/10");
                Console.WriteLine($"Requires JS:        {result.AiAnalysis.RequiresJavaScript}");

                if (!string.IsNullOrEmpty(result.AiAnalysis.Reasoning))
                {
                    Console.WriteLine($"Reasoning:          {result.AiAnalysis.Reasoning}");
                }

                if (!string.IsNullOrEmpty(result.AiAnalysis.AntiBotNotes))
                {
                    Console.WriteLine($"Anti-Bot Notes:     {result.AiAnalysis.AntiBotNotes}");
                }

                if (result.AiAnalysis.ApiEndpoint != null)
                {
                    Console.WriteLine();
                    Console.WriteLine("API Endpoint:");
                    Console.WriteLine($"  Pattern: {result.AiAnalysis.ApiEndpoint.EndpointPattern}");
                    Console.WriteLine($"  Method:  {result.AiAnalysis.ApiEndpoint.Method}");
                }

                if (result.AiAnalysis.HtmlExtraction != null)
                {
                    Console.WriteLine();
                    Console.WriteLine("HTML Extraction:");
                    if (result.AiAnalysis.HtmlExtraction.PriceSelectors.Count > 0)
                        Console.WriteLine($"  Price:    {string.Join(", ", result.AiAnalysis.HtmlExtraction.PriceSelectors.Take(2))}");
                    if (result.AiAnalysis.HtmlExtraction.StockSelectors.Count > 0)
                        Console.WriteLine($"  Stock:    {string.Join(", ", result.AiAnalysis.HtmlExtraction.StockSelectors.Take(2))}");
                    Console.WriteLine($"  Variants: {result.AiAnalysis.HtmlExtraction.VariantStructure}");
                }

                if (result.AiAnalysis.ProductStructure != null)
                {
                    Console.WriteLine();
                    Console.WriteLine("Product Structure:");
                    Console.WriteLine($"  Has Variants:    {result.AiAnalysis.ProductStructure.HasVariants}");
                    Console.WriteLine($"  Currency:        {result.AiAnalysis.ProductStructure.Currency}");
                    Console.WriteLine($"  Persian Digits:  {result.AiAnalysis.ProductStructure.UsesPersianDigits}");
                    if (result.AiAnalysis.ProductStructure.NeedsPriceDivision)
                        Console.WriteLine($"  Price Divisor:   {result.AiAnalysis.ProductStructure.PriceDivisor}");
                }
            }
            else
            {
                Console.WriteLine($"AI Analysis Error: {result.AiAnalysis.Error}");
            }
        }

        if (!result.Success)
        {
            Console.WriteLine($"Error:       {result.Error}");
            return 1;
        }

        // Generate code if we have successful analysis
        if (cli.GenerateCode)
        {
            Console.WriteLine();
            Console.WriteLine("=== Generating Crawler Code ===");

            var codeResult = await generator.GenerateCodeAsync(result, cli.OutputDir, cancellationToken: default);

            if (codeResult.Success)
            {
                var outputDir = cli.OutputDir
                    ?? Path.Combine("./hars", result.ShopName, "generated");

                Console.WriteLine($"Code generated successfully!");
                Console.WriteLine($"Parser:       {Path.Combine(outputDir, codeResult.ParserFileName)}");
                Console.WriteLine($"Tests:        {Path.Combine(outputDir, codeResult.TestFileName)}");
                Console.WriteLine($"Instructions: {Path.Combine(outputDir, "REGISTRATION.md")}");
                Console.WriteLine();
                Console.WriteLine("Next steps:");
                Console.WriteLine("  1. Review the generated parser code");
                Console.WriteLine("  2. Add the Shop enum value to Domains/Enums/Shop.cs");
                Console.WriteLine("  3. Register the parser in Program.cs");
                Console.WriteLine("  4. Run the tests to verify extraction");
            }
            else
            {
                Console.WriteLine($"Code generation failed: {codeResult.Error}");
            }
        }
        else
        {
            Console.WriteLine();
            Console.WriteLine("Analysis complete. To generate code, add --generate-code flag:");
            Console.WriteLine($"  dotnet run --generate-crawler --shop {result.ShopName} --record-url \"...\" --generate-code");
        }

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Crawler generator terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static string? ExtractDatabaseName(string? connectionString)
{
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        return null;
    }

    var segments = connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    foreach (var segment in segments)
    {
        var pair = segment.Split('=', 2, StringSplitOptions.TrimEntries);
        if (pair.Length != 2)
        {
            continue;
        }

        if (pair[0].Equals("Database", StringComparison.OrdinalIgnoreCase) ||
            pair[0].Equals("Initial Catalog", StringComparison.OrdinalIgnoreCase))
        {
            return pair[1];
        }
    }

    return null;
}

static async Task<int> RunLinkMatcherTrainingAsync(string[] args, CrawlCliOptions cli)
{
    // Validate required arguments
    if (string.IsNullOrWhiteSpace(cli.Shop))
    {
        Console.WriteLine("Error: --shop is required for link matcher training mode.");
        Console.WriteLine("Example: dotnet run --train-linkmatcher --shop Mobile140");
        return 1;
    }

    if (!Enum.TryParse(cli.Shop, true, out Shop targetShop))
    {
        Console.WriteLine($"Error: Unknown shop '{cli.Shop}'.");
        Console.WriteLine("Available shops: Mobile140, GooshiOnline, Farnaa, TechnoLife, Kalamik, Digikala");
        return 1;
    }

    var trainingDataPath = cli.TrainingDataPath
        ?? Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "Data", "V ware - Robot - Data Model.csv");

    if (!File.Exists(trainingDataPath))
    {
        // Try alternative path relative to working directory
        trainingDataPath = Path.Combine("Data", "V ware - Robot - Data Model.csv");
    }

    if (!File.Exists(trainingDataPath))
    {
        Console.WriteLine($"Error: Training data file not found: {trainingDataPath}");
        Console.WriteLine("Specify path with --training-data <path>");
        return 1;
    }

    var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
    var configuration = BuildConfiguration(environment, cli);

    Log.Logger = new LoggerConfiguration()
        .ReadFrom.Configuration(configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    Log.Information("Starting Link Matcher Training for {Shop}", targetShop);
    Log.Information("Training data: {Path}", trainingDataPath);

    try
    {
        var services = new ServiceCollection();

        // Register configuration
        services.AddSingleton<IConfiguration>(configuration);
        services.Configure<ClaudeOptions>(configuration.GetSection(ClaudeOptions.SectionName));

        // Register logging
        services.AddLogging(builder => builder.AddSerilog(dispose: true));

        // Register Claude AI services (for comparison)
        services.AddSingleton<IClaudeClient, ClaudeClient>();
        services.AddSingleton<ClaudeLinkMatcher>();

        // Register training services
        services.AddSingleton<TrainingDataLoader>();
        services.AddSingleton<LinkMatcherTrainer>();
        services.AddSingleton<ComplianceValidator>();
        services.AddSingleton<LinkMatcherTrainingRunner>();

        var serviceProvider = services.BuildServiceProvider();

        // Get the AI matcher for comparison (if requested)
        ILinkMatcher? aiMatcher = null;
        if (cli.CompareWithAi)
        {
            aiMatcher = serviceProvider.GetRequiredService<ClaudeLinkMatcher>();
        }

        // Run the training workflow
        var trainingRunner = new LinkMatcherTrainingRunner(
            serviceProvider.GetRequiredService<TrainingDataLoader>(),
            serviceProvider.GetRequiredService<LinkMatcherTrainer>(),
            serviceProvider.GetRequiredService<ComplianceValidator>(),
            aiMatcher,
            serviceProvider.GetRequiredService<ILogger<LinkMatcherTrainingRunner>>());

        // Parse explain level
        var explainLevel = cli.ExplainLevel.ToLowerInvariant() switch
        {
            "mismatch" => VWare.Crawler.Service.Core.AI.Training.Reports.ExplainLevel.Mismatch,
            "all" => VWare.Crawler.Service.Core.AI.Training.Reports.ExplainLevel.All,
            _ => VWare.Crawler.Service.Core.AI.Training.Reports.ExplainLevel.None
        };

        var result = await trainingRunner.RunTrainingWorkflowAsync(
            trainingDataPath,
            targetShop,
            cli.ValidationSamples,
            cli.CompareWithAi,
            explainLevel,
            cli.ReportDir,
            cli.RunId,
            cancellationToken: default);

        // Print detailed results
        Console.WriteLine();
        Console.WriteLine("=== Training Complete ===");
        Console.WriteLine($"Model Stats: {result.Model.GetStats()}");
        Console.WriteLine();
        Console.WriteLine($"Trained Matcher Accuracy: {result.TrainedMatcherReport.Accuracy:P1}");
        Console.WriteLine($"  Precision: {result.TrainedMatcherReport.Precision:P1}");
        Console.WriteLine($"  Recall: {result.TrainedMatcherReport.Recall:P1}");

        if (result.AiMatcherReport != null)
        {
            Console.WriteLine();
            Console.WriteLine($"AI Matcher Accuracy: {result.AiMatcherReport.Accuracy:P1}");
            Console.WriteLine($"  Precision: {result.AiMatcherReport.Precision:P1}");
            Console.WriteLine($"  Recall: {result.AiMatcherReport.Recall:P1}");
        }

        // Show report location
        if (explainLevel != VWare.Crawler.Service.Core.AI.Training.Reports.ExplainLevel.None && result.RunId != null)
        {
            var reportDir = cli.ReportDir ?? "./reports/linkmatcher";
            Console.WriteLine();
            Console.WriteLine($"Explanation reports written to: {Path.Combine(reportDir, targetShop.ToString(), result.RunId)}");
        }

        // Show sample errors
        trainingRunner.PrintIncorrectPredictions(result.TrainedMatcherReport, 5);
        trainingRunner.PrintNoMatchCases(result.TrainedMatcherReport, 5);

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Link matcher training terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}
