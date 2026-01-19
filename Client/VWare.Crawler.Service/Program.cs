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
    Console.WriteLine("EXAMPLES:");
    Console.WriteLine("  dotnet run --linkfiller --shop Mobile140");
    Console.WriteLine("  dotnet run --linkfiller --shop Farnaa --max 10 --minconfidence 8.0");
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
