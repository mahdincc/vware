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
using VWare.Crawler.Service.Core.AI.Indexing;
using VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

var cli = CrawlCliOptions.Parse(args);
// Validate Google credentials early to fail fast when missing/invalid
StartupValidations.ValidateGoogleCredentials();
if (cli.ShowHelp)
{
    PrintUsage();
    return 0;
}

// Startup-time validation: ensure Google Sheets credentials are present
// This runs when the program is loaded (Design-time / dev) and prevents
// surprising runtime SSL/credentials errors due to missing file.
// StartupValidations moved to separate file to avoid top-level ordering issues

// Handle health diagnostics mode
if (cli.Health)
{
    return await RunHealthDiagnosticsAsync();
}

// Handle chat API server mode
if (cli.ChatServer)
{
    return await RunChatServerAsync(cli);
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

// Handle CSV link filler mode
if (cli.FillLinks)
{
    return await RunCsvLinkFillerAsync(cli);
}

// Handle sitemap index building mode
if (cli.BuildIndex)
{
    return await RunBuildIndexAsync(cli);
}

// Handle index-based link filling mode
if (cli.UseIndex)
{
    return await RunIndexedLinkFillerAsync(cli);
}

// Handle Digikala reference index building mode
if (cli.BuildDigikalaReference)
{
    return await RunDigikalaReferenceIndexerAsync(cli);
}

// Handle SnappShop to Digikala matching test
if (cli.TestMatching)
{
    return await RunMatchingTestAsync(cli);
}

// Handle supplier index building
if (cli.BuildSupplierIndex)
{
    return await RunBuildSupplierIndexAsync(cli);
}

// Handle SnappShop to Supplier matching
if (cli.MatchSnappShopSupplier)
{
    return await RunMatchSnappShopToSupplierAsync(cli);
}

// Handle Digikala to Supplier matching
if (cli.MatchDigikalaSupplier)
{
    return await RunMatchDigikalaToSupplierAsync(cli);
}

// Handle fill Digikala links in CSV
if (cli.FillDigikalaLinks)
{
    return await RunFillDigikalaLinksAsync(cli);
}

// Handle build Mobile140 reference index
if (cli.BuildMobile140Reference)
{
    return await RunBuildMobile140ReferenceAsync(cli);
}

// Handle fill Mobile140 links in CSV
if (cli.FillMobile140Links)
{
    return await RunFillMobile140LinksAsync(cli);
}

// Handle live Mobile140 indexing from API
if (cli.IndexMobile140Live)
{
    return await RunIndexMobile140LiveAsync(cli);
}

// Handle build 19kala reference index from sitemap
if (cli.Build19KalaReference)
{
    return await RunBuild19KalaReferenceAsync(cli);
}

// Handle fill 19kala links in CSV
if (cli.Fill19KalaLinks)
{
    return await RunFill19KalaLinksAsync(cli);
}

// Handle build Zitro reference index from sitemap
if (cli.BuildZitroReference)
{
    return await RunBuildZitroReferenceAsync(cli);
}

// Handle fill Zitro links in CSV
if (cli.FillZitroLinks)
{
    return await RunFillZitroLinksAsync(cli);
}

// Handle build Mobile140 sitemap reference index
if (cli.BuildMobile140SitemapReference)
{
    return await RunBuildMobile140SitemapReferenceAsync(cli);
}

// Handle fill Mobile140 sitemap links in CSV
if (cli.FillMobile140SitemapLinks)
{
    return await RunFillMobile140SitemapLinksAsync(cli);
}

// Handle build Kalatik reference index
if (cli.BuildKalatikReference)
{
    return await RunBuildSupplierReferenceAsync(cli, Shop.Kalatik);
}

// Handle fill Kalatik links in CSV
if (cli.FillKalatikLinks)
{
    return await RunFillSupplierLinksAsync(cli, Shop.Kalatik);
}

// Handle build Kalamik reference index
if (cli.BuildKalamikReference)
{
    return await RunBuildSupplierReferenceAsync(cli, Shop.Kalamik);
}

// Handle fill Kalamik links in CSV
if (cli.FillKalamikLinks)
{
    return await RunFillSupplierLinksAsync(cli, Shop.Kalamik);
}

// Handle build Lipak reference index
if (cli.BuildLipakReference)
{
    return await RunBuildSupplierReferenceAsync(cli, Shop.Lipak);
}

// Handle fill Lipak links in CSV
if (cli.FillLipakLinks)
{
    return await RunFillSupplierLinksAsync(cli, Shop.Lipak);
}

// Handle build GooshiOnline reference index
if (cli.BuildGooshiOnlineReference)
{
    return await RunBuildSupplierReferenceAsync(cli, Shop.GooshiOnline);
}

// Handle fill GooshiOnline links in CSV
if (cli.FillGooshiOnlineLinks)
{
    return await RunFillSupplierLinksAsync(cli, Shop.GooshiOnline);
}

// Handle build Farnaa reference index
if (cli.BuildFarnaaReference)
{
    return await RunBuildSupplierReferenceAsync(cli, Shop.Farnaa);
}

// Handle fill Farnaa links in CSV
if (cli.FillFarnaaLinks)
{
    return await RunFillSupplierLinksAsync(cli, Shop.Farnaa);
}

// Handle build TapsiShop reference index
if (cli.BuildTapsiShopReference)
{
    return await RunBuildSupplierReferenceAsync(cli, Shop.TapsiShop);
}

// Handle fill TapsiShop links in CSV
if (cli.FillTapsiShopLinks)
{
    return await RunFillSupplierLinksAsync(cli, Shop.TapsiShop);
}

// Handle build Avaneed reference index
if (cli.BuildAvaneedReference)
{
    return await RunBuildSupplierReferenceAsync(cli, Shop.Avaneed);
}

// Handle fill Avaneed links in CSV
if (cli.FillAvaneedLinks)
{
    return await RunFillSupplierLinksAsync(cli, Shop.Avaneed);
}

// Handle build Barsam reference index
if (cli.BuildBarsamReference)
{
    return await RunBuildSupplierReferenceAsync(cli, Shop.Barsam);
}

// Handle fill Barsam links in CSV
if (cli.FillBarsamLinks)
{
    return await RunFillSupplierLinksAsync(cli, Shop.Barsam);
}

// Handle build GooshiPlaza reference index
if (cli.BuildGooshiPlazaReference)
{
    return await RunBuildSupplierReferenceAsync(cli, Shop.GooshiPlaza);
}

// Handle fill GooshiPlaza links in CSV
if (cli.FillGooshiPlazaLinks)
{
    return await RunFillSupplierLinksAsync(cli, Shop.GooshiPlaza);
}

// Handle build GooshiShop reference index
if (cli.BuildGooshiShopReference)
{
    return await RunBuildSupplierReferenceAsync(cli, Shop.GooshiShop);
}

// Handle fill GooshiShop links in CSV
if (cli.FillGooshiShopLinks)
{
    return await RunFillSupplierLinksAsync(cli, Shop.GooshiShop);
}

// Handle build HamrahSeeb reference index
if (cli.BuildHamrahSeebReference)
{
    return await RunBuildSupplierReferenceAsync(cli, Shop.HamrahSeeb);
}

// Handle fill HamrahSeeb links in CSV
if (cli.FillHamrahSeebLinks)
{
    return await RunFillSupplierLinksAsync(cli, Shop.HamrahSeeb);
}

// Handle build TechnoLife reference index
if (cli.BuildTechnoLifeReference)
{
    return await RunBuildSupplierReferenceAsync(cli, Shop.TechnoLife);
}

// Handle fill TechnoLife links in CSV
if (cli.FillTechnoLifeLinks)
{
    return await RunFillSupplierLinksAsync(cli, Shop.TechnoLife);
}

// Handle validate link matcher against manually filled CSV
if (cli.ValidateLinkMatcher)
{
    return await RunValidateLinkMatcherAsync(cli);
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

            // New canonical schema persisters (Phase 2)
            services.Configure<VWare.Crawler.Service.Configuration.FeatureFlags>(configuration.GetSection(VWare.Crawler.Service.Configuration.FeatureFlags.SectionName));
            services.AddScoped<VariantResolver>();
            services.AddScoped<SupplierOfferPersisterV2>();
            services.AddScoped<CrawlAttemptWriter>();
            services.AddScoped<NewSchemaPersister>();
            services.AddSingleton<FixtureCrawlProvider>();
            services.AddSingleton<ShopThrottle>(sp => new ShopThrottle(settings.Throttling));
            services.AddSingleton<ShopParserRegistry>();
            services.AddSingleton<INormalizer, DefaultNormalizer>();
            services.AddSingleton<KalamikProvider>();
            services.AddSingleton<IShopPageParser, KalamikFixtureParser>();
            services.AddSingleton<IShopPageParser, SnappShopFixtureParser>();
            services.AddSingleton<IShopPageParser, GooshiOnlineFixtureParser>();
            services.AddSingleton<IShopPageParser, Mobile140FixtureParser>();
            services.AddSingleton<IShopPageParser, MoboniazFixtureParser>();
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

            // GapGPT API integration (OpenAI-compatible proxy for Claude/GPT models)
            services.Configure<GapGptOptions>(configuration.GetSection(GapGptOptions.SectionName));
            services.AddHttpClient("GapGptClient", (sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<GapGptOptions>>().Value;
                client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
                client.DefaultRequestHeaders.Add("Accept", "application/json");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                MaxConnectionsPerServer = 10,
                EnableMultipleHttp2Connections = true
            });
            services.AddSingleton<IGapGptClient, GapGptClient>();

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
            services.Configure<VWare.Crawler.Service.Configuration.KpiThresholdOptions>(configuration.GetSection(VWare.Crawler.Service.Configuration.KpiThresholdOptions.SectionName));
            services.AddScoped<VWare.Crawler.Service.Diagnostics.KpiEvaluator>();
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
    Console.WriteLine();
    Console.WriteLine("SITEMAP INDEX MODE:");
    Console.WriteLine("  --build-index             Build supplier product index from sitemap or URL file.");
    Console.WriteLine("  --shop <name>             Target shop name (required).");
    Console.WriteLine("  --urls-file <path>        File with product URLs (one per line), alternative to sitemap.");
    Console.WriteLine("  --index-file <path>       Output path for index JSON file.");
    Console.WriteLine("  --max <N>                 Max products to index (default: all).");
    Console.WriteLine();
    Console.WriteLine("  # Build index from URL file");
    Console.WriteLine("  dotnet run --build-index --shop Farnaa --urls-file farnaa_urls.txt --index-file farnaa_index.json");
    Console.WriteLine("  dotnet run --build-index --shop Farnaa --urls-file farnaa_urls.txt --max 100");
    Console.WriteLine();
    Console.WriteLine("INDEXED LINK FILLER MODE:");
    Console.WriteLine("  --use-index               Fill links using pre-built index.");
    Console.WriteLine("  --index-file <path>       Path to index JSON file (required).");
    Console.WriteLine("  --result-csv <path>       Path to result CSV to fill links into (required).");
    Console.WriteLine("  --supplier-column <name>  Target supplier column name (e.g., Farnaa).");
    Console.WriteLine("  --minconfidence <score>   Minimum confidence score 0-10 (default: 7.0).");
    Console.WriteLine();
    Console.WriteLine("  # Fill links using index");
    Console.WriteLine("  dotnet run --use-index --index-file farnaa_index.json --result-csv \"result.csv\" --supplier-column Farnaa");
    Console.WriteLine();
    Console.WriteLine("DIGIKALA REFERENCE INDEX MODE:");
    Console.WriteLine("  --build-digikala-ref      Build Digikala reference index for product model matching.");
    Console.WriteLine("  --category <name>         Category to index (Mobile, Laptop, Smartwatch, etc.).");
    Console.WriteLine("  --all-categories          Build index for all supported categories.");
    Console.WriteLine("  --max-pages <N>           Max pages to crawl per category (default: all).");
    Console.WriteLine("  --output <path>           Output path for index JSON file.");
    Console.WriteLine("  --output-dir <path>       Output directory for all category indexes.");
    Console.WriteLine();
    Console.WriteLine("  # Build Mobile reference index");
    Console.WriteLine("  dotnet run --build-digikala-ref --category Mobile --output ./Data/digikala_mobile_reference.json");
    Console.WriteLine("  dotnet run --build-digikala-ref --category Mobile --max-pages 5  # Quick test");
    Console.WriteLine("  dotnet run --build-digikala-ref --all-categories --output-dir ./Data/");
    Console.WriteLine();
    Console.WriteLine("SUPPLIER INDEX MODE:");
    Console.WriteLine("  --build-supplier-index    Build supplier reference index.");
    Console.WriteLine("  --supplier <name>         Target supplier (Mobile140, Farnaa, GooshiOnline, all).");
    Console.WriteLine("  --urls-file <path>        File with product URLs (one per line).");
    Console.WriteLine("  --fixturesPath <path>     Path to fixture files directory.");
    Console.WriteLine("  --supplier-index <path>   Output directory for supplier indexes (default: ./indexes/suppliers).");
    Console.WriteLine("  --max <N>                 Max products to index per supplier.");
    Console.WriteLine();
    Console.WriteLine("  # Build supplier index from URL file");
    Console.WriteLine("  dotnet run --build-supplier-index --supplier Mobile140 --urls-file mobile140_urls.txt --supplier-index ./indexes/suppliers");
    Console.WriteLine();
    Console.WriteLine("  # Build supplier index from fixtures");
    Console.WriteLine("  dotnet run --build-supplier-index --supplier Mobile140 --fixturesPath ./Fixtures --max 500");
    Console.WriteLine();
    Console.WriteLine("  # Build all supplier indexes");
    Console.WriteLine("  dotnet run --build-supplier-index --supplier all --fixturesPath ./Fixtures");
    Console.WriteLine();
    Console.WriteLine("SUPPLIER MATCHING MODE:");
    Console.WriteLine("  --match-snappshop-supplier  Match SnappShop products against supplier indexes.");
    Console.WriteLine("  --match-digikala-supplier   Match Digikala products against supplier indexes.");
    Console.WriteLine("  --snappshop-index <path>    Path to SnappShop reference index directory.");
    Console.WriteLine("  --digikala-index <path>     Path to Digikala reference index directory.");
    Console.WriteLine("  --supplier-index <path>     Path to supplier index directory.");
    Console.WriteLine("  --supplier <name>           Target supplier to match against (or 'all').");
    Console.WriteLine("  --category <name>           Filter by category.");
    Console.WriteLine("  --max <N>                   Max products to match per category.");
    Console.WriteLine();
    Console.WriteLine("  # Match SnappShop products against Mobile140");
    Console.WriteLine("  dotnet run --match-snappshop-supplier --snappshop-index ./Data/snappshop --supplier-index ./indexes/suppliers --supplier Mobile140");
    Console.WriteLine();
    Console.WriteLine("  # Match Digikala products against all suppliers");
    Console.WriteLine("  dotnet run --match-digikala-supplier --digikala-index ./Data/digikala-references --supplier-index ./indexes/suppliers --max 100");
    Console.WriteLine();
    Console.WriteLine("DIAGNOSTICS:");
    Console.WriteLine("  --health                  Generate health diagnostics report for troubleshooting.");
    Console.WriteLine();
    Console.WriteLine("  # Generate diagnostics");
    Console.WriteLine("  dotnet run --health");
    Console.WriteLine();
    Console.WriteLine("CHAT SERVER:");
    Console.WriteLine("  --chat-server             Start the chat API server for the dashboard chatbot.");
    Console.WriteLine("  --chat-port <port>        Port for the chat server (default: 5177).");
    Console.WriteLine();
    Console.WriteLine("  # Start chat server on default port");
    Console.WriteLine("  dotnet run --chat-server");
    Console.WriteLine();
    Console.WriteLine("  # Start chat server on custom port");
    Console.WriteLine("  dotnet run --chat-server --chat-port 8080");
}

static async Task<int> RunHealthDiagnosticsAsync()
{
    Console.WriteLine("VWare Crawler - Generating Health Diagnostics...");
    Console.WriteLine();

    try
    {
        var baseDir = AppContext.BaseDirectory;
        var version = typeof(CrawlCliOptions).Assembly.GetName().Version?.ToString() ?? "0.0.0";

        var collector = new VWare.Diagnostics.Collectors.CrawlerHealthCollector(baseDir, "output", "logs");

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
        var jsonPath = Path.Combine(diagnosticsDir, "crawler-health.json");
        var txtPath = Path.Combine(diagnosticsDir, "crawler-health.txt");
        var logTailPath = Path.Combine(diagnosticsDir, "crawler-logs-tail.txt");
        var failuresPath = Path.Combine(diagnosticsDir, "crawler-sample-failures.jsonl");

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

        return 0;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Error generating health diagnostics: {ex.Message}");
        return 1;
    }
}

static async Task<int> RunChatServerAsync(CrawlCliOptions cli)
{
    var port = cli.ChatServerPort;
    Console.WriteLine($"VWare Chat API Server starting on port {port}...");
    Console.WriteLine();

    try
    {
        var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = environment
        });

        // Add configuration
        builder.Configuration
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
            .AddJsonFile($"appsettings.{environment}.json", optional: true, reloadOnChange: true)
            .AddEnvironmentVariables();

        // Configure Serilog
        Log.Logger = new LoggerConfiguration()
            .ReadFrom.Configuration(builder.Configuration)
            .Enrich.FromLogContext()
            .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();

        builder.Host.UseSerilog();

        // Register HttpClient factory (required by GapGptClient)
        builder.Services.AddHttpClient();

        // Register GapGPT client
        builder.Services.Configure<GapGptOptions>(builder.Configuration.GetSection(GapGptOptions.SectionName));
        builder.Services.AddSingleton<IGapGptClient, GapGptClient>();

        // Register Knowledge Base service
        builder.Services.AddSingleton<IKnowledgeBaseService, KnowledgeBaseService>();

        // Register Pipeline Monitor (AI-powered pipeline health analysis)
        builder.Services.AddPipelineMonitor(builder.Configuration);

        // Add controllers
        builder.Services.AddControllers();

        // Configure CORS for dashboard
        builder.Services.AddCors(options =>
        {
            options.AddPolicy("DashboardPolicy", policy =>
            {
                policy.AllowAnyOrigin()
                      .AllowAnyMethod()
                      .AllowAnyHeader();
            });
        });

        // Configure Kestrel
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.ListenAnyIP(port);
        });

        var app = builder.Build();

        // Enable CORS
        app.UseCors("DashboardPolicy");

        // Map controllers
        app.MapControllers();

        Console.WriteLine($"Chat API server is running at http://localhost:{port}");
        Console.WriteLine("Endpoints:");
        Console.WriteLine($"  POST http://localhost:{port}/api/chat/message - Send a message");
        Console.WriteLine($"  GET  http://localhost:{port}/api/chat/status  - Check status");
        Console.WriteLine($"  GET  http://localhost:{port}/api/pipelinemonitor/ready  - Pipeline Monitor readiness");
        Console.WriteLine($"  GET  http://localhost:{port}/api/pipelinemonitor/status - Pipeline status");
        Console.WriteLine($"  POST http://localhost:{port}/api/pipelinemonitor/analyze - Run AI analysis");
        Console.WriteLine();
        Console.WriteLine("Press Ctrl+C to stop the server.");
        Console.WriteLine();

        await app.RunAsync();
        return 0;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Error running chat server: {ex.Message}");
        Log.Error(ex, "Chat server failed");
        return 1;
    }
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
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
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

        // Register Ollama services (local LLM)
        services.Configure<OllamaOptions>(configuration.GetSection(OllamaOptions.SectionName));
        services.AddHttpClient("OllamaClient", (sp, client) =>
        {
            var ollamaOpts = sp.GetRequiredService<IOptions<OllamaOptions>>().Value;
            client.BaseAddress = new Uri(ollamaOpts.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(ollamaOpts.TimeoutSeconds);
        });
        services.AddSingleton<IOllamaClient, OllamaClient>();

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

        // Register GapGPT services for match validation
        services.Configure<GapGptOptions>(configuration.GetSection(GapGptOptions.SectionName));
        services.AddHttpClient("GapGptClient", (sp, client) =>
        {
            var gapGptOpts = sp.GetRequiredService<IOptions<GapGptOptions>>().Value;
            client.Timeout = TimeSpan.FromSeconds(gapGptOpts.TimeoutSeconds);
            client.DefaultRequestHeaders.Add("Accept", "application/json");
        });
        services.AddSingleton<IGapGptClient, GapGptClient>();

        // Register match validation layer
        services.Configure<MatchValidationOptions>(configuration.GetSection(MatchValidationOptions.SectionName));
        services.AddSingleton<IMatchValidator, GapGptMatchValidator>();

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
        Console.WriteLine($"Validation Rejections: {result.ValidationRejections}");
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
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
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
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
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

static async Task<int> RunBuildIndexAsync(CrawlCliOptions cli)
{
    // Validate required arguments
    if (string.IsNullOrWhiteSpace(cli.Shop))
    {
        Console.WriteLine("Error: --shop is required for index building.");
        Console.WriteLine("Example: dotnet run --build-index --shop Farnaa --urls-file urls.txt --index-file farnaa_index.json");
        return 1;
    }

    var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
    var configuration = BuildConfiguration(environment, cli);

    Log.Logger = new LoggerConfiguration()
        .ReadFrom.Configuration(configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    Log.Information("Building supplier product index for {Shop}", cli.Shop);

    try
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging(builder => builder.AddSerilog(dispose: true));

        // Register HttpClient factory
        services.AddHttpClient("IndexCrawler", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
            client.DefaultRequestHeaders.Add("Accept-Language", "fa-IR,fa;q=0.9,en-US;q=0.8,en;q=0.7");
            client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
        })
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            MaxConnectionsPerServer = 10
        });

        services.AddSingleton<SitemapCrawler>();
        services.AddSingleton<FeatureIndexBuilder>();

        var serviceProvider = services.BuildServiceProvider();

        var httpClientFactory = serviceProvider.GetRequiredService<IHttpClientFactory>();
        var httpClient = httpClientFactory.CreateClient("IndexCrawler");
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>();

        var sitemapCrawler = new SitemapCrawler(httpClient, logger.CreateLogger<SitemapCrawler>());
        var indexBuilder = new FeatureIndexBuilder(httpClient, logger.CreateLogger<FeatureIndexBuilder>());

        // Get product URLs
        SitemapResult sitemapResult;
        if (!string.IsNullOrWhiteSpace(cli.UrlsFile))
        {
            // Load from file
            sitemapResult = sitemapCrawler.LoadFromFile(cli.UrlsFile, cli.Shop);
        }
        else
        {
            // Crawl sitemap
            sitemapResult = await sitemapCrawler.CrawlSitemapAsync(cli.Shop);
        }

        if (!sitemapResult.Success)
        {
            Console.WriteLine($"Error: {sitemapResult.Error}");
            return 1;
        }

        Console.WriteLine($"Found {sitemapResult.ProductUrls.Count} product URLs");

        // Load Digikala reference indexes for enhanced feature extraction
        var dataDir = Path.GetDirectoryName(cli.IndexFile) ?? "./Data";
        if (!Directory.Exists(dataDir))
        {
            dataDir = "./Data";
        }
        CategoryFeatureExtractor.LoadAllReferences(dataDir);

        // Build index
        var indexPath = cli.IndexFile ?? $"./indexes/{cli.Shop}_index.json";
        var indexCollection = await indexBuilder.BuildIndexAsync(
            cli.Shop,
            sitemapResult.ProductUrls,
            indexPath,
            cli.Max,
            cancellationToken: default);

        Console.WriteLine();
        Console.WriteLine("=== Index Build Complete ===");
        Console.WriteLine($"Shop: {indexCollection.Shop}");
        Console.WriteLine($"Total URLs: {indexCollection.TotalUrls}");
        Console.WriteLine($"Indexed: {indexCollection.IndexedCount}");
        Console.WriteLine($"Failed: {indexCollection.FailedCount}");
        Console.WriteLine($"Index saved to: {indexPath}");

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Index building terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static async Task<int> RunIndexedLinkFillerAsync(CrawlCliOptions cli)
{
    // Validate required arguments
    if (string.IsNullOrWhiteSpace(cli.IndexFile))
    {
        Console.WriteLine("Error: --index-file is required for indexed link filling.");
        Console.WriteLine("Example: dotnet run --use-index --index-file farnaa_index.json --result-csv result.csv --supplier-column Farnaa");
        return 1;
    }

    if (string.IsNullOrWhiteSpace(cli.ResultCsvPath))
    {
        Console.WriteLine("Error: --result-csv is required for indexed link filling.");
        return 1;
    }

    if (string.IsNullOrWhiteSpace(cli.SupplierColumn))
    {
        Console.WriteLine("Error: --supplier-column is required for indexed link filling.");
        Console.WriteLine("Example: --supplier-column Farnaa");
        return 1;
    }

    if (!File.Exists(cli.IndexFile))
    {
        Console.WriteLine($"Error: Index file not found: {cli.IndexFile}");
        return 1;
    }

    if (!File.Exists(cli.ResultCsvPath))
    {
        Console.WriteLine($"Error: Result CSV file not found: {cli.ResultCsvPath}");
        return 1;
    }

    var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
    var configuration = BuildConfiguration(environment, cli);

    Log.Logger = new LoggerConfiguration()
        .ReadFrom.Configuration(configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    try
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging(builder => builder.AddSerilog(dispose: true));
        services.AddSingleton<FeatureIndexBuilder>();
        services.AddSingleton<IndexedLinkFiller>();

        // Register HttpClient factory (required by FeatureIndexBuilder)
        services.AddHttpClient("IndexCrawler");

        var serviceProvider = services.BuildServiceProvider();
        var logger = serviceProvider.GetRequiredService<ILoggerFactory>();

        var httpClientFactory = serviceProvider.GetRequiredService<IHttpClientFactory>();
        var indexBuilder = new FeatureIndexBuilder(
            httpClientFactory.CreateClient("IndexCrawler"),
            logger.CreateLogger<FeatureIndexBuilder>());

        // Load index
        var index = await indexBuilder.LoadIndexAsync(cli.IndexFile);
        if (index == null)
        {
            Console.WriteLine($"Error: Failed to load index from: {cli.IndexFile}");
            return 1;
        }

        Console.WriteLine($"Loaded index with {index.Products.Count} products");

        // Load Digikala reference indexes for enhanced feature extraction
        var dataDir = Path.Combine(AppContext.BaseDirectory, "Data");
        if (!Directory.Exists(dataDir))
        {
            dataDir = Path.GetDirectoryName(cli.IndexFile) ?? "./Data";
        }
        CategoryFeatureExtractor.LoadAllReferences(dataDir);

        // Fill links
        var filler = new IndexedLinkFiller(logger.CreateLogger<IndexedLinkFiller>());
        var result = await filler.FillLinksAsync(
            cli.ResultCsvPath,
            index,
            cli.SupplierColumn,
            cli.MinConfidence);

        if (!string.IsNullOrEmpty(result.Error))
        {
            Console.WriteLine($"Error: {result.Error}");
            return 1;
        }

        Console.WriteLine();
        Console.WriteLine("=== Indexed Link Filler Complete ===");
        Console.WriteLine($"Shop: {result.Shop}");
        Console.WriteLine($"Rows Processed: {result.RowsProcessed}");
        Console.WriteLine($"Links Filled: {result.LinksFilled}");
        Console.WriteLine($"Skipped (existing): {result.SkippedExisting}");
        Console.WriteLine($"No Match Found: {result.NoMatchFound}");
        Console.WriteLine($"Output: {result.OutputPath}");

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Indexed link filler terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static async Task<int> RunDigikalaReferenceIndexerAsync(CrawlCliOptions cli)
{
    // Validate required arguments
    if (!cli.AllCategories && string.IsNullOrWhiteSpace(cli.Category))
    {
        Console.WriteLine("Error: --category or --all-categories is required for Digikala reference indexing.");
        Console.WriteLine();
        Console.WriteLine("Supported categories: " + string.Join(", ", DigikalaReferenceIndexer.GetSupportedCategories()));
        Console.WriteLine();
        Console.WriteLine("Examples:");
        Console.WriteLine("  dotnet run --build-digikala-ref --category Mobile --output ./Data/digikala_mobile_reference.json");
        Console.WriteLine("  dotnet run --build-digikala-ref --all-categories --output-dir ./Data/");
        Console.WriteLine("  dotnet run --build-digikala-ref --category Mobile --max-pages 5  # For testing");
        return 1;
    }

    var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
    var configuration = BuildConfiguration(environment, cli);

    Log.Logger = new LoggerConfiguration()
        .ReadFrom.Configuration(configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    Log.Information("Building Digikala reference index");

    try
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging(builder => builder.AddSerilog(dispose: true));

        // Register HttpClient factory
        services.AddHttpClient("DigikalaReference", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.Add("Accept", "application/json");
            client.DefaultRequestHeaders.Add("Accept-Language", "fa-IR,fa;q=0.9,en-US;q=0.8,en;q=0.7");
            client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
            client.DefaultRequestHeaders.Add("X-Web-Client", "desktop");
            client.DefaultRequestHeaders.Add("X-Web-Client-Id", "web");
            client.DefaultRequestHeaders.Add("Referer", "https://www.digikala.com/");
        })
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            MaxConnectionsPerServer = 5
        });

        var serviceProvider = services.BuildServiceProvider();

        var httpClientFactory = serviceProvider.GetRequiredService<IHttpClientFactory>();
        var httpClient = httpClientFactory.CreateClient("DigikalaReference");
        var loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();

        var indexer = new DigikalaReferenceIndexer(httpClient, loggerFactory.CreateLogger<DigikalaReferenceIndexer>());

        if (cli.AllCategories)
        {
            // Build indexes for all categories
            var outputDir = cli.OutputDir ?? cli.Output ?? "./Data";
            Console.WriteLine($"Building reference indexes for all categories to: {outputDir}");
            Console.WriteLine();

            var indexes = await indexer.BuildAllCategoriesAsync(
                cli.MaxPages,
                outputDir,
                cancellationToken: default);

            Console.WriteLine();
            Console.WriteLine("=== Digikala Reference Index Build Complete ===");
            Console.WriteLine($"Categories indexed: {indexes.Count}");
            foreach (var kvp in indexes)
            {
                Console.WriteLine($"  {kvp.Key}: {kvp.Value.Products.Count} products");
            }
        }
        else
        {
            // Build index for single category
            var outputPath = cli.Output ?? cli.IndexFile ?? $"./Data/digikala_{cli.Category!.ToLowerInvariant()}_reference.json";

            var index = await indexer.BuildIndexAsync(
                cli.Category!,
                cli.MaxPages,
                outputPath,
                cancellationToken: default);

            Console.WriteLine();
            Console.WriteLine("=== Digikala Reference Index Build Complete ===");
            Console.WriteLine($"Category: {index.Category}");
            Console.WriteLine($"Total Products: {index.Products.Count}");
            Console.WriteLine($"Unique Brands: {index.GetBrandDictionary().Count}");
            Console.WriteLine($"Index saved to: {outputPath}");

            // Show sample products
            if (index.Products.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("Sample products:");
                foreach (var product in index.Products.Take(5))
                {
                    Console.WriteLine($"  [{product.BrandEn}] {product.Model} - {product.StorageGb}GB/{product.RamGb}GB RAM");
                }
            }
        }

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Digikala reference indexer terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static async Task<int> RunCsvLinkFillerAsync(CrawlCliOptions cli)
{
    // Validate required arguments
    if (string.IsNullOrWhiteSpace(cli.Shop))
    {
        Console.WriteLine("Error: --shop is required for link filler mode.");
        Console.WriteLine("Example: dotnet run --fill-links --shop Farnaa --training-data trainer.csv --result-csv result.csv");
        return 1;
    }

    if (!Enum.TryParse(cli.Shop, true, out Shop targetShop))
    {
        Console.WriteLine($"Error: Unknown shop '{cli.Shop}'.");
        Console.WriteLine("Available shops: Mobile140, GooshiOnline, Farnaa, TechnoLife, Kalamik, Digikala");
        return 1;
    }

    if (targetShop != Shop.Farnaa)
    {
        Console.WriteLine("Error: CSV link filler currently only supports Farnaa.");
        return 1;
    }

    var trainingDataPath = cli.TrainingDataPath;
    if (string.IsNullOrWhiteSpace(trainingDataPath))
    {
        Console.WriteLine("Error: --training-data is required for link filler mode.");
        return 1;
    }

    if (!File.Exists(trainingDataPath))
    {
        Console.WriteLine($"Error: Training data file not found: {trainingDataPath}");
        return 1;
    }

    var resultCsvPath = cli.ResultCsvPath;
    if (string.IsNullOrWhiteSpace(resultCsvPath))
    {
        Console.WriteLine("Error: --result-csv is required for link filler mode.");
        return 1;
    }

    if (!File.Exists(resultCsvPath))
    {
        Console.WriteLine($"Error: Result CSV file not found: {resultCsvPath}");
        return 1;
    }

    var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
    var configuration = BuildConfiguration(environment, cli);

    Log.Logger = new LoggerConfiguration()
        .ReadFrom.Configuration(configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    try
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging(builder => builder.AddSerilog(dispose: true));
        services.AddSingleton<TrainingDataLoader>();
        services.AddSingleton<CsvLinkFillerRunner>();

        var serviceProvider = services.BuildServiceProvider();
        var filler = serviceProvider.GetRequiredService<CsvLinkFillerRunner>();

        var result = await filler.FillFarnaaLinksAsync(
            trainingDataPath,
            resultCsvPath,
            cli.MinConfidence,
            cancellationToken: default);

        if (!string.IsNullOrEmpty(result.Error))
        {
            Console.WriteLine($"Error: {result.Error}");
            return 1;
        }

        Console.WriteLine();
        Console.WriteLine("=== Link Filler Complete ===");
        Console.WriteLine($"Rows Processed: {result.TotalRows}");
        Console.WriteLine($"Links Filled: {result.Filled}");
        Console.WriteLine($"Skipped (existing): {result.Skipped}");
        Console.WriteLine($"No Match Found: {result.NoMatch}");
        Console.WriteLine($"Low Confidence: {result.LowConfidence}");
        Console.WriteLine();
        Console.WriteLine($"Result saved to: {resultCsvPath}");

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "CSV link filler terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static async Task<int> RunMatchingTestAsync(CrawlCliOptions cli)
{
    var digikalaPath = cli.DigikalaIndexPath ?? "./Data/digikala-references";
    var snappShopPath = cli.SnappShopIndexPath;

    Console.WriteLine("=== SnappShop to Digikala Matching Test ===");
    Console.WriteLine();

    // Check if Digikala references exist
    if (!Directory.Exists(digikalaPath))
    {
        Console.WriteLine($"Error: Digikala reference directory not found: {digikalaPath}");
        Console.WriteLine();
        Console.WriteLine("Please run the Digikala reference indexer first:");
        Console.WriteLine("  dotnet run --build-digikala-ref --all-categories");
        return 1;
    }

    var digikalaFiles = Directory.GetFiles(digikalaPath, "digikala_*_reference.json");
    if (digikalaFiles.Length == 0)
    {
        Console.WriteLine($"Error: No Digikala reference files found in: {digikalaPath}");
        return 1;
    }

    Console.WriteLine($"Loading Digikala references from: {digikalaPath}");
    Console.WriteLine($"  Found {digikalaFiles.Length} category files");

    try
    {
        // Load Digikala indexes
        var digikalaIndexes = new List<DigikalaReferenceIndex>();
        foreach (var file in digikalaFiles)
        {
            var json = await File.ReadAllTextAsync(file);
            var index = System.Text.Json.JsonSerializer.Deserialize<DigikalaReferenceIndex>(json);
            if (index != null)
            {
                index.BuildIndexes();
                digikalaIndexes.Add(index);
                Console.WriteLine($"  Loaded {Path.GetFileName(file)}: {index.TotalProducts} products");
            }
        }

        var totalDigikalaProducts = digikalaIndexes.Sum(i => i.TotalProducts);
        Console.WriteLine($"  Total Digikala products: {totalDigikalaProducts}");
        Console.WriteLine();

        // If SnappShop index exists, load and match
        if (!string.IsNullOrEmpty(snappShopPath) && Directory.Exists(snappShopPath))
        {
            Console.WriteLine($"Loading SnappShop index from: {snappShopPath}");
            var snappShopIndexer = new SnappShopIndexer();
            var snappShopIndexes = await snappShopIndexer.LoadAllIndexesAsync(snappShopPath);

            if (snappShopIndexes.Count == 0)
            {
                Console.WriteLine("  No SnappShop index files found.");
            }
            else
            {
                var totalSnappShopProducts = snappShopIndexes.Sum(i => i.TotalProducts);
                Console.WriteLine($"  Total SnappShop products: {totalSnappShopProducts}");
                Console.WriteLine();

                // Run matching
                var matcher = FeaturePackMatcherBuilder.FromIndexes(digikalaIndexes);
                var results = matcher.MatchAllIndexes(snappShopIndexes, cli.Max);

                // Print results
                Console.WriteLine("=== Matching Results ===");
                foreach (var batch in results)
                {
                    Console.WriteLine();
                    Console.WriteLine($"Category: {batch.SnappShopCategory}");
                    Console.WriteLine($"  Total Products: {batch.TotalProducts}");
                    Console.WriteLine($"  Confident Matches: {batch.ConfidentMatches} ({batch.ConfidentMatchRate:F1}%)");
                    Console.WriteLine($"  Probable Matches: {batch.ProbableMatches} ({batch.ProbableMatchRate:F1}%)");
                    Console.WriteLine($"  No Match: {batch.NoMatches} ({batch.NoMatchRate:F1}%)");
                    Console.WriteLine($"  Errors: {batch.Errors}");

                    // Show sample matches
                    var sampleMatches = batch.Results
                        .Where(r => r.IsConfidentMatch)
                        .Take(3)
                        .ToList();

                    if (sampleMatches.Any())
                    {
                        Console.WriteLine();
                        Console.WriteLine("  Sample confident matches:");
                        foreach (var match in sampleMatches)
                        {
                            Console.WriteLine($"    SnappShop: {match.SnappShopProduct.TitleFa}");
                            Console.WriteLine($"    Digikala:  {match.DigikalaProduct?.TitleFa}");
                            Console.WriteLine($"    Score: {match.Score} ({match.Confidence})");
                            Console.WriteLine();
                        }
                    }
                }

                // Export results
                var outputPath = cli.OutputDir ?? cli.Output ?? "./Data/matching-results";
                Directory.CreateDirectory(outputPath);

                var service = new SnappShopDigikalaMatchingService(digikalaPath, snappShopPath);
                await service.ExportResultsAsync(results, outputPath);

                return 0;
            }
        }

        // Check for CSV file (Robot data)
        var csvPath = cli.TrainingDataPath ?? @"D:\Games\V Ware\codex\VWare\Data\V ware - Robot - Data Model.csv";
        if (File.Exists(csvPath))
        {
            Console.WriteLine($"Found Robot CSV file: {csvPath}");
            Console.WriteLine("Running matching test from CSV data...");
            Console.WriteLine();

            var outputDir = cli.OutputDir ?? cli.Output ?? "./Data/matching-results";
            return await MatchingTestRunner.RunFromCsvAsync(csvPath, digikalaPath, cli.Max ?? 100, outputDir, cli.Category);
        }

        // Demo mode: test with sample data
        Console.WriteLine("Running in DEMO mode (no SnappShop index or CSV provided)");
        Console.WriteLine("To run full matching, provide Robot CSV file.");
        Console.WriteLine();
        Console.WriteLine("Demo: Testing extraction and matching with sample products...");
        Console.WriteLine();

        var snappShopIndexerDemo = new SnappShopIndexer();
        var demoMatcher = FeaturePackMatcherBuilder.FromIndexes(digikalaIndexes);

        // Sample SnappShop products for testing
        var sampleProducts = new[]
        {
            ("گوشی موبایل سامسونگ Galaxy S24 Ultra 256GB مشکی", "Mobile"),
            ("گوشی موبایل اپل iPhone 15 Pro Max 256GB تیتانیوم طبیعی", "Mobile"),
            ("گوشی موبایل شیائومی Redmi Note 13 Pro 256GB آبی", "Mobile"),
            ("لپ تاپ ایسوس Vivobook 15 i5 8GB 512GB SSD", "Laptop"),
            ("ساعت هوشمند اپل Watch Series 9 45mm مشکی", "Smartwatch"),
            ("هدفون بی سیم اپل AirPods Pro 2", "Headphone"),
            ("پاوربانک انکر 10000mAh 22.5W مشکی", "PowerBank"),
            ("کنسول بازی سونی PlayStation 5 Slim دیجیتال اروپا", "Console"),
        };

        Console.WriteLine("Sample Product Matching Results:");
        Console.WriteLine(new string('-', 80));

        foreach (var (title, category) in sampleProducts)
        {
            // Create a mock product
            var mockProduct = new SnappShopReferenceProduct
            {
                ProductId = Guid.NewGuid().ToString("N")[..8],
                TitleFa = title,
                Url = $"https://snappshop.ir/product/{Guid.NewGuid():N}"
            };

            // Extract features
            var indexerType = typeof(SnappShopIndexer);
            var extractMethod = indexerType.GetMethod("ExtractFeatures", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            // Since ExtractFeatures is private, we'll manually trigger extraction
            // by accessing public method that internally calls it

            // Manually set category and extract brand
            mockProduct.CategoryCode = category;
            mockProduct.Brand = ExtractBrandFromTitle(title);
            mockProduct.BrandCode = mockProduct.Brand?.ToLowerInvariant().Replace(" ", "") ?? "";
            mockProduct.Model = ExtractModelFromTitle(title);
            mockProduct.Color = ExtractColorFromTitle(title);

            // Extract storage/RAM for mobile
            if (category == "Mobile")
            {
                var storageMatch = System.Text.RegularExpressions.Regex.Match(title, @"(\d+)\s*GB", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var storage))
                {
                    if (storage >= 64)
                        mockProduct.StorageGb = storage;
                }
            }

            // Convert to FeaturePack and match
            var featurePack = SnappShopFeaturePackConverter.ToFeaturePack(mockProduct);
            if (featurePack != null)
            {
                var matchResult = demoMatcher.Match(mockProduct);

                Console.WriteLine();
                Console.WriteLine($"SnappShop: {title}");
                Console.WriteLine($"  Extracted: Brand={mockProduct.BrandCode}, Model={mockProduct.Model}, Storage={mockProduct.StorageGb}GB, Color={mockProduct.Color}");

                if (matchResult.IsConfidentMatch)
                {
                    Console.WriteLine($"  CONFIDENT MATCH (Score: {matchResult.Score})");
                    Console.WriteLine($"  Digikala: {matchResult.DigikalaProduct?.TitleFa}");
                    Console.WriteLine($"  URL: {matchResult.DigikalaUrl}");
                }
                else if (matchResult.IsProbableMatch)
                {
                    Console.WriteLine($"  PROBABLE MATCH (Score: {matchResult.Score})");
                    Console.WriteLine($"  Digikala: {matchResult.DigikalaProduct?.TitleFa}");
                }
                else
                {
                    Console.WriteLine($"  NO MATCH - {matchResult.NoMatchReason}");
                    if (matchResult.TopMatches.Any())
                    {
                        Console.WriteLine($"  Closest: {matchResult.TopMatches.First().Product.TitleFa} (Score: {matchResult.TopMatches.First().Match.Score})");
                    }
                }
            }
            else
            {
                Console.WriteLine($"SnappShop: {title}");
                Console.WriteLine($"  Category not supported for matching");
            }
        }

        Console.WriteLine();
        Console.WriteLine(new string('-', 80));
        Console.WriteLine();
        Console.WriteLine("To run full matching with real SnappShop data:");
        Console.WriteLine("  1. Index SnappShop products from Robot sheet");
        Console.WriteLine("  2. Run: dotnet run --test-matching --snappshop-index ./Data/snappshop-references");

        return 0;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Error: {ex.Message}");
        Console.WriteLine(ex.StackTrace);
        return 1;
    }
}

static string? ExtractBrandFromTitle(string title)
{
    var brands = new[] { "samsung", "سامسونگ", "apple", "اپل", "xiaomi", "شیائومی", "huawei", "هواوی",
        "sony", "سونی", "asus", "ایسوس", "lenovo", "لنوو", "anker", "انکر", "jbl" };
    foreach (var brand in brands)
    {
        if (title.Contains(brand, StringComparison.OrdinalIgnoreCase))
        {
            return brand switch
            {
                "سامسونگ" => "Samsung",
                "اپل" => "Apple",
                "شیائومی" => "Xiaomi",
                "هواوی" => "Huawei",
                "سونی" => "Sony",
                "ایسوس" => "Asus",
                "لنوو" => "Lenovo",
                "انکر" => "Anker",
                _ => char.ToUpper(brand[0]) + brand[1..]
            };
        }
    }
    return null;
}

static string? ExtractModelFromTitle(string title)
{
    var patterns = new[]
    {
        // Samsung Galaxy phones
        @"(Galaxy\s*[A-Z]\d+(?:\s*(?:Ultra|Plus|\+|FE|5G))*)",

        // iPhone
        @"(iPhone\s*\d+(?:\s*(?:Pro\s*Max|Pro|Plus|mini))?)",

        // Apple AirPods - order matters: most specific first
        @"(AirPods\s*Pro\s*2(?:nd)?(?:\s*Gen(?:eration)?)?)",   // AirPods Pro 2
        @"(AirPods\s*Pro)",                                      // AirPods Pro (1st gen)
        @"(AirPods\s*Max)",                                      // AirPods Max
        @"(AirPods\s*3(?:rd)?(?:\s*Gen(?:eration)?)?)",          // AirPods 3
        @"(AirPods\s*2(?:nd)?(?:\s*Gen(?:eration)?)?)",          // AirPods 2
        @"(AirPods)",                                             // AirPods (original)
        @"(ایرپاد\s*پرو\s*[۲2])",                                 // Persian: AirPods Pro 2
        @"(ایرپاد\s*پرو)",                                        // Persian: AirPods Pro
        @"(ایرپاد\s*[۳3])",                                       // Persian: AirPods 3
        @"(ایرپاد\s*[۲2])",                                       // Persian: AirPods 2
        @"(ایرپاد)",                                              // Persian: AirPods

        // Samsung Galaxy Buds
        @"(Galaxy\s*Buds\s*3\s*Pro)",
        @"(Galaxy\s*Buds\s*3)",
        @"(Galaxy\s*Buds\s*2\s*Pro)",
        @"(Galaxy\s*Buds\s*2)",
        @"(Galaxy\s*Buds\s*Pro)",
        @"(Galaxy\s*Buds\s*FE)",
        @"(Galaxy\s*Buds\s*Live)",
        @"(Galaxy\s*Buds\s*(?:Plus|\+))",
        @"(Galaxy\s*Buds)",

        // JBL headphones
        @"(JBL\s*Tune\s*\d+\s*(?:BT|TWS|NC)?)",
        @"(JBL\s*Wave\s*\d+\s*(?:TWS|Flex)?)",
        @"(JBL\s*Live\s*\d+\s*(?:NC|TWS)?)",

        // Sony headphones
        @"(WF-\d+\w*)",
        @"(WH-\d+\w*)",

        // Anker Soundcore
        @"(Soundcore\s*Liberty\s*\d*\s*(?:Pro|Air)?)",
        @"(Soundcore\s*P\d+\w*)",

        // Other devices
        @"(Redmi\s*Note?\s*\d+(?:\s*(?:Pro|5G))?)",
        @"(Watch\s*(?:Series\s*\d+|Ultra|SE))",
        @"(PlayStation\s*\d+(?:\s*(?:Slim|Pro))?)",
        @"(Vivobook\s*\d+)"
    };
    foreach (var pattern in patterns)
    {
        var match = System.Text.RegularExpressions.Regex.Match(title, pattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (match.Success)
            return match.Value.Trim();
    }
    return null;
}

static string? ExtractColorFromTitle(string title)
{
    var colors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["مشکی"] = "Black", ["سیاه"] = "Black", ["سفید"] = "White", ["آبی"] = "Blue",
        ["تیتانیوم"] = "Titanium", ["طلایی"] = "Gold", ["نقره‌ای"] = "Silver",
        ["black"] = "Black", ["white"] = "White", ["blue"] = "Blue"
    };
    foreach (var (pattern, color) in colors)
    {
        if (title.Contains(pattern, StringComparison.OrdinalIgnoreCase))
            return color;
    }
    return null;
}

/// <summary>
/// Title-based fallback matching for headphones when feature pack matching fails.
/// Uses keyword patterns to find matching products in the Mobile140 index.
/// </summary>
static string? FindHeadphoneByTitleMatch(string sourceTitle, string? brand, IEnumerable<Mobile140ReferenceProduct> products)
{
    var sourceLower = sourceTitle.ToLowerInvariant();
    var sourceNormalized = NormalizeHeadphoneTitle(sourceTitle);

    // Extract key identifiers from source title
    var sourceModel = ExtractHeadphoneModelKey(sourceTitle);
    if (string.IsNullOrEmpty(sourceModel))
        return null;

    // Find best match by title similarity
    Mobile140ReferenceProduct? bestMatch = null;
    int bestScore = 0;

    foreach (var product in products) // Match regardless of stock status for link discovery
    {
        // Must match brand
        if (!string.IsNullOrEmpty(brand) && !string.IsNullOrEmpty(product.BrandCode))
        {
            if (!brand.Equals(product.BrandCode, StringComparison.OrdinalIgnoreCase) &&
                !product.TitleFa.Contains(brand, StringComparison.OrdinalIgnoreCase))
                continue;
        }

        var targetModel = ExtractHeadphoneModelKey(product.TitleFa);
        if (string.IsNullOrEmpty(targetModel))
            continue;

        // Models must match exactly (case insensitive)
        if (!sourceModel.Equals(targetModel, StringComparison.OrdinalIgnoreCase))
            continue;

        // Calculate similarity score based on additional keywords
        int score = 100; // Base score for model match

        // Bonus for matching title keywords
        var targetLower = product.TitleFa.ToLowerInvariant();
        if (sourceLower.Contains("type-c") && targetLower.Contains("type-c")) score += 10;
        if (sourceLower.Contains("lightning") && targetLower.Contains("lightning")) score += 10;
        if (sourceLower.Contains("magsafe") && targetLower.Contains("magsafe")) score += 10;
        if (sourceLower.Contains("wireless") && targetLower.Contains("wireless")) score += 5;
        if (sourceLower.Contains("anc") && targetLower.Contains("anc")) score += 10;

        // Penalty for high copy if source doesn't mention it
        if (!sourceLower.Contains("کپی") && !sourceLower.Contains("copy") &&
            (targetLower.Contains("کپی") || targetLower.Contains("copy")))
            score -= 20;

        if (score > bestScore)
        {
            bestScore = score;
            bestMatch = product;
        }
    }

    return bestMatch?.Url;
}

/// <summary>
/// Extract the key model identifier from a headphone title.
/// Returns normalized model like "AirPods Pro 2", "Galaxy Buds 3 Pro", "JBL Tune 520", etc.
/// </summary>
static string? ExtractHeadphoneModelKey(string title)
{
    var patterns = new[]
    {
        // Apple AirPods - order matters
        @"(AirPods\s*Pro\s*2)",
        @"(AirPods\s*Pro\s*3)",
        @"(AirPods\s*Pro)",
        @"(AirPods\s*Max)",
        @"(AirPods\s*3)",
        @"(AirPods\s*2)",
        @"(AirPods)",
        @"(ایرپاد\s*پرو\s*[۲2])",
        @"(ایرپاد\s*پرو)",
        @"(ایرپاد\s*[۳3])",
        @"(ایرپاد\s*[۲2])",
        @"(ایرپاد)",

        // Samsung Galaxy Buds
        @"(Galaxy\s*Buds\s*3\s*Pro)",
        @"(Galaxy\s*Buds\s*3)",
        @"(Galaxy\s*Buds\s*2\s*Pro)",
        @"(Galaxy\s*Buds\s*2)",
        @"(Galaxy\s*Buds\s*Pro)",
        @"(Galaxy\s*Buds\s*FE)",
        @"(Galaxy\s*Buds\s*Live)",
        @"(Galaxy\s*Buds)",

        // JBL
        @"(Tune\s*\d+)",
        @"(Wave\s*\d+)",
        @"(Live\s*\d+)",

        // Anker/Soundcore
        @"(Soundcore\s*P\d+\w*)",
        @"(Liberty\s*\d*\s*(?:Pro|Air)?)",

        // Sony
        @"(WF-\d+\w*)",
        @"(WH-\d+\w*)",

        // QCY
        @"(T\d+\w*)",

        // Generic model number
        @"مدل\s+([A-Za-z0-9\-]+)",
    };

    foreach (var pattern in patterns)
    {
        var match = System.Text.RegularExpressions.Regex.Match(title, pattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (match.Success)
        {
            // Normalize the result
            var model = match.Groups[1].Value.Trim();
            // Normalize Persian digits
            model = model.Replace('۲', '2').Replace('۳', '3');
            // Normalize Persian keywords
            model = model.Replace("ایرپاد", "AirPods").Replace("پرو", "Pro");
            return System.Text.RegularExpressions.Regex.Replace(model, @"\s+", " ").Trim();
        }
    }
    return null;
}

static string NormalizeHeadphoneTitle(string title)
{
    // Normalize Persian/English and common variations
    return title
        .Replace("ایرپاد", "AirPods")
        .Replace("پرو", "Pro")
        .Replace("مکس", "Max")
        .Replace('۲', '2')
        .Replace('۳', '3')
        .ToLowerInvariant();
}

static async Task<int> RunBuildSupplierIndexAsync(CrawlCliOptions cli)
{
    // Validate required arguments
    if (string.IsNullOrWhiteSpace(cli.Supplier))
    {
        Console.WriteLine("Error: --supplier is required for building supplier index.");
        Console.WriteLine("Example: dotnet run --build-supplier-index --supplier Mobile140 --output-dir ./indexes/suppliers");
        return 1;
    }

    var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
    var configuration = BuildConfiguration(environment, cli);

    Log.Logger = new LoggerConfiguration()
        .ReadFrom.Configuration(configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    Log.Information("Building supplier product index for {Supplier}", cli.Supplier);

    try
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging(builder => builder.AddSerilog(dispose: true));

        // Register parsers (only those needed for supplier indexing)
        services.AddSingleton<ShopParserRegistry>();
        services.AddSingleton<INormalizer, DefaultNormalizer>();
        services.AddSingleton<IShopPageParser, Mobile140FixtureParser>();
        services.AddSingleton<IShopPageParser, GooshiOnlineFixtureParser>();
        services.AddSingleton<IShopPageParser, SnappShopFixtureParser>();
        services.AddSingleton<IShopPageParser, MoboniazFixtureParser>();
        // Note: KalamikFixtureParser requires KalamikProvider - skip for now

        // Register HttpClient factory
        services.AddHttpClient("SupplierCrawler", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");
            client.DefaultRequestHeaders.Add("Accept-Language", "fa-IR,fa;q=0.9,en-US;q=0.8,en;q=0.7");
            client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
        })
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            MaxConnectionsPerServer = 10
        });

        var serviceProvider = services.BuildServiceProvider();

        var httpClientFactory = serviceProvider.GetRequiredService<IHttpClientFactory>();
        var loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();
        var parserRegistry = serviceProvider.GetRequiredService<ShopParserRegistry>();

        var indexBuilder = new SupplierIndexBuilder(
            httpClientFactory,
            loggerFactory.CreateLogger<SupplierIndexBuilder>(),
            parserRegistry);

        // Determine suppliers to build
        var suppliersToProcess = new List<Shop>();
        if (cli.Supplier.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            suppliersToProcess.AddRange(new[] { Shop.Mobile140, Shop.Farnaa, Shop.GooshiOnline, Shop.TechnoLife, Shop.Lipak });
        }
        else if (Enum.TryParse<Shop>(cli.Supplier, true, out var shop))
        {
            suppliersToProcess.Add(shop);
        }
        else
        {
            Console.WriteLine($"Error: Unknown supplier '{cli.Supplier}'.");
            Console.WriteLine("Available suppliers: Mobile140, Farnaa, GooshiOnline, TechnoLife, Lipak, or 'all'");
            return 1;
        }

        var outputDir = cli.SupplierIndexPath ?? cli.OutputDir ?? "./indexes/suppliers";
        Directory.CreateDirectory(outputDir);

        foreach (var supplier in suppliersToProcess)
        {
            Console.WriteLine();
            Console.WriteLine($"=== Building index for {supplier} ===");

            SupplierIndexCollection collection;

            if (!string.IsNullOrWhiteSpace(cli.UrlsFile))
            {
                // Build from URL file
                collection = await indexBuilder.BuildFromUrlFileAsync(
                    supplier,
                    cli.UrlsFile,
                    cli.Max,
                    cancellationToken: default);
            }
            else if (!string.IsNullOrWhiteSpace(cli.FixturesPath))
            {
                // Build from fixtures
                collection = await indexBuilder.BuildFromFixturesAsync(
                    supplier,
                    cli.FixturesPath,
                    cli.Max,
                    cancellationToken: default);
            }
            else
            {
                Console.WriteLine($"  Warning: No --urls-file or --fixturesPath provided for {supplier}.");
                Console.WriteLine($"  Skipping {supplier}.");
                continue;
            }

            // Save the collection
            await indexBuilder.SaveCollectionAsync(collection, outputDir);

            Console.WriteLine($"  Indexed {collection.TotalProducts} products in {collection.Indexes.Count} categories");
        }

        Console.WriteLine();
        Console.WriteLine("=== Supplier Index Build Complete ===");
        Console.WriteLine($"Output directory: {outputDir}");

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Supplier index building terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static async Task<int> RunMatchSnappShopToSupplierAsync(CrawlCliOptions cli)
{
    // Validate required arguments
    var snappShopPath = cli.SnappShopIndexPath ?? "./Data/snappshop-references";
    var supplierPath = cli.SupplierIndexPath ?? "./indexes/suppliers";

    if (!Directory.Exists(snappShopPath))
    {
        Console.WriteLine($"Error: SnappShop index directory not found: {snappShopPath}");
        Console.WriteLine("Use --snappshop-index to specify the path.");
        return 1;
    }

    if (!Directory.Exists(supplierPath))
    {
        Console.WriteLine($"Error: Supplier index directory not found: {supplierPath}");
        Console.WriteLine("Use --supplier-index to specify the path, or run --build-supplier-index first.");
        return 1;
    }

    var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
    var configuration = BuildConfiguration(environment, cli);

    Log.Logger = new LoggerConfiguration()
        .ReadFrom.Configuration(configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    try
    {
        Console.WriteLine("=== SnappShop to Supplier Matching ===");
        Console.WriteLine();
        Console.WriteLine($"SnappShop index: {snappShopPath}");
        Console.WriteLine($"Supplier index: {supplierPath}");

        // Load SnappShop indexes
        var snappShopIndexer = new SnappShopIndexer();
        var snappShopIndexes = await snappShopIndexer.LoadAllIndexesAsync(snappShopPath);

        if (snappShopIndexes.Count == 0)
        {
            Console.WriteLine("Error: No SnappShop index files found.");
            return 1;
        }

        var totalSnappShopProducts = snappShopIndexes.Sum(i => i.TotalProducts);
        Console.WriteLine($"Loaded {snappShopIndexes.Count} SnappShop indexes ({totalSnappShopProducts} products)");

        // Determine suppliers to match against
        var suppliersToMatch = new List<string>();
        if (!string.IsNullOrWhiteSpace(cli.Supplier) && !cli.Supplier.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            suppliersToMatch.Add(cli.Supplier);
        }
        else
        {
            // Find all available suppliers in the directory
            var manifests = Directory.GetFiles(supplierPath, "*_manifest.json");
            foreach (var manifest in manifests)
            {
                var supplierName = Path.GetFileNameWithoutExtension(manifest).Replace("_manifest", "");
                suppliersToMatch.Add(supplierName);
            }
        }

        if (suppliersToMatch.Count == 0)
        {
            Console.WriteLine("Error: No supplier indexes found.");
            return 1;
        }

        Console.WriteLine($"Matching against suppliers: {string.Join(", ", suppliersToMatch)}");
        Console.WriteLine();

        // Match against each supplier
        foreach (var supplierName in suppliersToMatch)
        {
            Console.WriteLine($"=== Matching against {supplierName} ===");

            var matcher = await UnifiedSupplierMatcherBuilder.FromDirectoryAsync(supplierPath, supplierName);

            if (matcher.AvailableCategories.Count == 0)
            {
                Console.WriteLine($"  No matching categories for {supplierName}");
                continue;
            }

            Console.WriteLine($"  Categories: {string.Join(", ", matcher.AvailableCategories)}");

            var results = matcher.MatchSnappShopIndexesToSupplier(snappShopIndexes, cli.Max);

            // Print results
            foreach (var batch in results)
            {
                Console.WriteLine();
                Console.WriteLine($"  Category: {batch.CategoryCode}");
                Console.WriteLine($"    Total: {batch.TotalProducts}");
                Console.WriteLine($"    Confident: {batch.ConfidentMatches} ({batch.ConfidentMatchRate:F1}%)");
                Console.WriteLine($"    Probable: {batch.ProbableMatches} ({batch.ProbableMatchRate:F1}%)");
                Console.WriteLine($"    No Match: {batch.NoMatches} ({batch.NoMatchRate:F1}%)");

                // Show sample matches
                var sampleMatches = batch.Results.Where(r => r.IsConfidentMatch).Take(2);
                foreach (var match in sampleMatches)
                {
                    Console.WriteLine();
                    Console.WriteLine($"      SnappShop: {match.SourceTitle}");
                    Console.WriteLine($"      Supplier:  {match.MatchedSupplier?.TitleFa}");
                    Console.WriteLine($"      Score: {match.Score}");
                }
            }
        }

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "SnappShop to Supplier matching terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static async Task<int> RunMatchDigikalaToSupplierAsync(CrawlCliOptions cli)
{
    // Validate required arguments
    var digikalaPath = cli.DigikalaIndexPath ?? "./Data/digikala-references";
    var supplierPath = cli.SupplierIndexPath ?? "./indexes/suppliers";

    if (!Directory.Exists(digikalaPath))
    {
        Console.WriteLine($"Error: Digikala index directory not found: {digikalaPath}");
        Console.WriteLine("Use --digikala-index to specify the path, or run --build-digikala-ref first.");
        return 1;
    }

    if (!Directory.Exists(supplierPath))
    {
        Console.WriteLine($"Error: Supplier index directory not found: {supplierPath}");
        Console.WriteLine("Use --supplier-index to specify the path, or run --build-supplier-index first.");
        return 1;
    }

    var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
    var configuration = BuildConfiguration(environment, cli);

    Log.Logger = new LoggerConfiguration()
        .ReadFrom.Configuration(configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    try
    {
        Console.WriteLine("=== Digikala to Supplier Matching ===");
        Console.WriteLine();
        Console.WriteLine($"Digikala index: {digikalaPath}");
        Console.WriteLine($"Supplier index: {supplierPath}");

        // Load Digikala indexes
        var digikalaFiles = Directory.GetFiles(digikalaPath, "digikala_*_reference.json");
        if (digikalaFiles.Length == 0)
        {
            Console.WriteLine("Error: No Digikala reference files found.");
            return 1;
        }

        var digikalaIndexes = new List<DigikalaReferenceIndex>();
        foreach (var file in digikalaFiles)
        {
            var json = await File.ReadAllTextAsync(file);
            var index = System.Text.Json.JsonSerializer.Deserialize<DigikalaReferenceIndex>(json);
            if (index != null)
            {
                index.BuildIndexes();
                digikalaIndexes.Add(index);
            }
        }

        var totalDigikalaProducts = digikalaIndexes.Sum(i => i.TotalProducts);
        Console.WriteLine($"Loaded {digikalaIndexes.Count} Digikala indexes ({totalDigikalaProducts} products)");

        // Filter by category if specified
        if (!string.IsNullOrWhiteSpace(cli.Category))
        {
            digikalaIndexes = digikalaIndexes
                .Where(i => i.Category.Equals(cli.Category, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (digikalaIndexes.Count == 0)
            {
                Console.WriteLine($"Error: No Digikala index found for category: {cli.Category}");
                return 1;
            }
        }

        // Determine suppliers to match against
        var suppliersToMatch = new List<string>();
        if (!string.IsNullOrWhiteSpace(cli.Supplier) && !cli.Supplier.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            suppliersToMatch.Add(cli.Supplier);
        }
        else
        {
            var manifests = Directory.GetFiles(supplierPath, "*_manifest.json");
            foreach (var manifest in manifests)
            {
                var supplierName = Path.GetFileNameWithoutExtension(manifest).Replace("_manifest", "");
                suppliersToMatch.Add(supplierName);
            }
        }

        if (suppliersToMatch.Count == 0)
        {
            Console.WriteLine("Error: No supplier indexes found.");
            return 1;
        }

        Console.WriteLine($"Matching against suppliers: {string.Join(", ", suppliersToMatch)}");
        Console.WriteLine();

        // Match against each supplier
        foreach (var supplierName in suppliersToMatch)
        {
            Console.WriteLine($"=== Matching against {supplierName} ===");

            var matcher = await UnifiedSupplierMatcherBuilder.FromDirectoryAsync(supplierPath, supplierName);

            if (matcher.AvailableCategories.Count == 0)
            {
                Console.WriteLine($"  No matching categories for {supplierName}");
                continue;
            }

            Console.WriteLine($"  Categories: {string.Join(", ", matcher.AvailableCategories)}");

            var results = matcher.MatchDigikalaIndexesToSupplier(digikalaIndexes, cli.Max);

            // Print results
            foreach (var batch in results)
            {
                Console.WriteLine();
                Console.WriteLine($"  Category: {batch.CategoryCode}");
                Console.WriteLine($"    Total: {batch.TotalProducts}");
                Console.WriteLine($"    Confident: {batch.ConfidentMatches} ({batch.ConfidentMatchRate:F1}%)");
                Console.WriteLine($"    Probable: {batch.ProbableMatches} ({batch.ProbableMatchRate:F1}%)");
                Console.WriteLine($"    No Match: {batch.NoMatches} ({batch.NoMatchRate:F1}%)");

                // Show sample matches
                var sampleMatches = batch.Results.Where(r => r.IsConfidentMatch).Take(2);
                foreach (var match in sampleMatches)
                {
                    Console.WriteLine();
                    Console.WriteLine($"      Digikala: {match.SourceTitle}");
                    Console.WriteLine($"      Supplier: {match.MatchedSupplier?.TitleFa}");
                    Console.WriteLine($"      Score: {match.Score}");
                }
            }
        }

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Digikala to Supplier matching terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static async Task<int> RunFillDigikalaLinksAsync(CrawlCliOptions cli)
{
    var inputCsvPath = cli.InputCsvPath ?? cli.ResultCsvPath;
    if (string.IsNullOrWhiteSpace(inputCsvPath))
    {
        Console.WriteLine("Error: --input-csv is required for filling Digikala links.");
        Console.WriteLine("Example: dotnet run --fill-digikala-links --input-csv \"D:\\Data\\link_matcher_input.csv\"");
        return 1;
    }

    if (!File.Exists(inputCsvPath))
    {
        Console.WriteLine($"Error: Input CSV file not found: {inputCsvPath}");
        return 1;
    }

    var digikalaPath = cli.DigikalaIndexPath ?? "./Data/digikala-references";
    if (!Directory.Exists(digikalaPath))
    {
        // Try bin directory
        var binPath = Path.Combine(AppContext.BaseDirectory, "Data", "digikala-references");
        if (Directory.Exists(binPath))
        {
            digikalaPath = binPath;
        }
        else
        {
            Console.WriteLine($"Error: Digikala index directory not found: {digikalaPath}");
            Console.WriteLine("Use --digikala-index to specify the path, or run --build-digikala-ref first.");
            return 1;
        }
    }

    var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
    var configuration = BuildConfiguration(environment, cli);

    Log.Logger = new LoggerConfiguration()
        .ReadFrom.Configuration(configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    Log.Information("Filling Digikala links from CSV: {Path}", inputCsvPath);

    try
    {
        // Load Digikala reference indexes
        var digikalaFiles = Directory.GetFiles(digikalaPath, "digikala_*_reference.json");
        if (digikalaFiles.Length == 0)
        {
            Console.WriteLine("Error: No Digikala reference files found.");
            return 1;
        }

        var digikalaIndexes = new List<DigikalaReferenceIndex>();
        foreach (var file in digikalaFiles)
        {
            var json = await File.ReadAllTextAsync(file);
            var index = System.Text.Json.JsonSerializer.Deserialize<DigikalaReferenceIndex>(json);
            if (index != null)
            {
                index.BuildIndexes();
                digikalaIndexes.Add(index);
                Log.Information("Loaded {Category}: {Count} products", index.Category, index.TotalProducts);
            }
        }

        // Build a product matcher from Digikala indexes
        var matcher = FeaturePackMatcherBuilder.FromIndexes(digikalaIndexes);

        // Read and process CSV
        var lines = await File.ReadAllLinesAsync(inputCsvPath);
        if (lines.Length < 2)
        {
            Console.WriteLine("Error: CSV file is empty or has no data rows.");
            return 1;
        }

        var header = lines[0];
        var columns = header.Split(',');

        // Find column indices
        var digikalaLinksColIndex = -1;
        var digikalaColorColIndex = -1;
        var snappShopNameColIndex = -1;
        var categoryColIndex = -1;
        var brandColIndex = -1;
        var snappShopColorColIndex = -1;

        for (var i = 0; i < columns.Length; i++)
        {
            var col = columns[i].Trim();
            if (col.Contains("77-Digikala Links", StringComparison.OrdinalIgnoreCase) ||
                col.Equals("Digikala Links", StringComparison.OrdinalIgnoreCase))
            {
                digikalaLinksColIndex = i;
            }
            else if (col.Contains("78-Digikala Color", StringComparison.OrdinalIgnoreCase) ||
                     col.Equals("Digikala Color", StringComparison.OrdinalIgnoreCase))
            {
                digikalaColorColIndex = i;
            }
            else if (col.Contains("8-Snappshop Name", StringComparison.OrdinalIgnoreCase) ||
                     col.Equals("Snappshop Name", StringComparison.OrdinalIgnoreCase))
            {
                snappShopNameColIndex = i;
            }
            else if (col.Contains("3-Category", StringComparison.OrdinalIgnoreCase) ||
                     col.Equals("Category", StringComparison.OrdinalIgnoreCase))
            {
                categoryColIndex = i;
            }
            else if (col.Contains("4-Brand", StringComparison.OrdinalIgnoreCase) ||
                     col.Equals("Brand", StringComparison.OrdinalIgnoreCase))
            {
                brandColIndex = i;
            }
            else if (col.Contains("11-SnappShop Color", StringComparison.OrdinalIgnoreCase) ||
                     col.Equals("SnappShop Color", StringComparison.OrdinalIgnoreCase))
            {
                snappShopColorColIndex = i;
            }
        }

        if (digikalaLinksColIndex == -1 || digikalaColorColIndex == -1)
        {
            Console.WriteLine("Error: Could not find Digikala Links or Color columns in CSV.");
            Console.WriteLine($"Found columns: {string.Join(", ", columns.Take(50))}...");
            return 1;
        }

        if (snappShopNameColIndex == -1)
        {
            Console.WriteLine("Error: Could not find SnappShop Name column in CSV.");
            return 1;
        }

        Log.Information("Column indices - SnappShop Name: {Name}, Category: {Cat}, Brand: {Brand}, Digikala Links: {Links}, Digikala Color: {Color}",
            snappShopNameColIndex, categoryColIndex, brandColIndex, digikalaLinksColIndex, digikalaColorColIndex);

        // Process each row
        var processed = 0;
        var filled = 0;
        var skipped = 0;
        var noMatch = 0;
        var outputLines = new List<string> { header };

        for (var rowIndex = 1; rowIndex < lines.Length; rowIndex++)
        {
            var line = lines[rowIndex];
            if (string.IsNullOrWhiteSpace(line))
            {
                outputLines.Add(line);
                continue;
            }

            // Parse CSV line (handle quoted fields)
            var fields = ParseCsvLine(line);

            // Ensure we have enough columns
            while (fields.Count <= Math.Max(digikalaLinksColIndex, digikalaColorColIndex))
            {
                fields.Add(string.Empty);
            }

            processed++;

            // Check if Digikala link is already filled
            if (!string.IsNullOrWhiteSpace(fields[digikalaLinksColIndex]))
            {
                skipped++;
                outputLines.Add(line);
                continue;
            }

            // Get product info
            var snappShopName = snappShopNameColIndex < fields.Count ? fields[snappShopNameColIndex] : string.Empty;
            var category = categoryColIndex >= 0 && categoryColIndex < fields.Count ? fields[categoryColIndex] : string.Empty;
            var brand = brandColIndex >= 0 && brandColIndex < fields.Count ? fields[brandColIndex] : string.Empty;
            var color = snappShopColorColIndex >= 0 && snappShopColorColIndex < fields.Count ? fields[snappShopColorColIndex] : string.Empty;

            if (string.IsNullOrWhiteSpace(snappShopName))
            {
                outputLines.Add(line);
                continue;
            }

            // Create a mock SnappShop product for matching
            var mockProduct = new SnappShopReferenceProduct
            {
                ProductId = rowIndex.ToString(),
                TitleFa = snappShopName,
                Url = $"row-{rowIndex}",
                Brand = brand,
                Color = color
            };

            // Determine category code
            mockProduct.CategoryCode = MapCategoryToCategoryCode(category);
            if (string.IsNullOrEmpty(mockProduct.CategoryCode))
            {
                mockProduct.CategoryCode = DetectCategoryFromTitle(snappShopName);
            }

            // Extract brand code
            mockProduct.BrandCode = brand?.ToLowerInvariant().Replace(" ", "") ?? ExtractBrandFromTitle(snappShopName)?.ToLowerInvariant().Replace(" ", "") ?? string.Empty;
            mockProduct.Model = ExtractModelFromTitle(snappShopName);

            // Try to extract storage/RAM for mobile products
            if (mockProduct.CategoryCode == "Mobile" || mockProduct.CategoryCode == "Tablet")
            {
                var storageMatch = System.Text.RegularExpressions.Regex.Match(snappShopName, @"(\d+)\s*(?:GB|گیگ)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var storage))
                {
                    if (storage >= 32)
                        mockProduct.StorageGb = storage;
                }
            }

            // Match against Digikala
            var matchResult = matcher.Match(mockProduct);

            if (matchResult.IsConfidentMatch || matchResult.IsProbableMatch)
            {
                // Found a match - fill in the link
                fields[digikalaLinksColIndex] = matchResult.DigikalaUrl ?? string.Empty;
                fields[digikalaColorColIndex] = "byBot";
                filled++;

                Log.Debug("Matched row {Row}: {Name} -> {Url} (Score: {Score})",
                    rowIndex, snappShopName, matchResult.DigikalaUrl, matchResult.Score);
            }
            else
            {
                noMatch++;
                if (processed <= 50 || noMatch % 100 == 0)
                {
                    Log.Debug("No match for row {Row}: {Name} ({Category}/{Brand}) - Reason: {Reason}",
                        rowIndex, snappShopName, category, brand, matchResult.NoMatchReason);
                }
            }

            // Rebuild the line
            outputLines.Add(BuildCsvLine(fields));

            if (processed % 500 == 0)
            {
                Log.Information("Progress: {Processed} rows, {Filled} filled, {NoMatch} no match, {Skipped} skipped",
                    processed, filled, noMatch, skipped);
            }
        }

        // Write output
        var outputPath = Path.Combine(
            Path.GetDirectoryName(inputCsvPath) ?? ".",
            Path.GetFileNameWithoutExtension(inputCsvPath) + "_digikala_filled.csv");

        await File.WriteAllLinesAsync(outputPath, outputLines);

        Console.WriteLine();
        Console.WriteLine("=== Digikala Link Filling Complete ===");
        Console.WriteLine($"Total rows processed: {processed}");
        Console.WriteLine($"Links filled: {filled}");
        Console.WriteLine($"No match found: {noMatch}");
        Console.WriteLine($"Skipped (already filled): {skipped}");
        Console.WriteLine($"Output file: {outputPath}");

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Digikala link filling terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static string MapCategoryToCategoryCode(string category)
{
    if (string.IsNullOrWhiteSpace(category)) return string.Empty;

    return category.ToLowerInvariant() switch
    {
        "mobile" or "موبایل" or "گوشی" => "Mobile",
        "laptop" or "لپ تاپ" or "لپتاپ" => "Laptop",
        "tablet" or "تبلت" => "Tablet",
        "smartwatch" or "ساعت هوشمند" or "ساعت" => "Smartwatch",
        "headphone" or "handsfree" or "هدفون" or "هندزفری" or "ایرپاد" => "Headphone",
        "powerbank" or "پاوربانک" or "شارژر همراه" => "PowerBank",
        "console" or "کنسول" or "پلی استیشن" => "Console",
        "speaker" or "اسپیکر" => "Speaker",
        "camera" or "دوربین" => "Camera",
        "charger" or "شارژر" => "Charger",
        "cable" or "کابل" => "Cable",
        "keyboard" or "کیبورد" => "Keyboard",
        "mouse" or "ماوس" => "Mouse",
        "goldcoin" or "سکه" or "طلا" => "GoldCoin",
        "externalhdd" or "هارد" => "ExternalHDD",
        _ => string.Empty
    };
}

static string DetectCategoryFromTitle(string title)
{
    if (string.IsNullOrWhiteSpace(title)) return "Unknown";

    var titleLower = title.ToLowerInvariant();

    if (titleLower.Contains("گوشی") || titleLower.Contains("موبایل") || titleLower.Contains("mobile") || titleLower.Contains("phone"))
        return "Mobile";
    if (titleLower.Contains("لپ تاپ") || titleLower.Contains("لپتاپ") || titleLower.Contains("laptop") || titleLower.Contains("notebook"))
        return "Laptop";
    if (titleLower.Contains("تبلت") || titleLower.Contains("tablet") || titleLower.Contains("ipad"))
        return "Tablet";
    if (titleLower.Contains("ساعت هوشمند") || titleLower.Contains("smartwatch") || titleLower.Contains("watch"))
        return "Smartwatch";
    if (titleLower.Contains("هدفون") || titleLower.Contains("هندزفری") || titleLower.Contains("ایرپاد") || titleLower.Contains("airpod") ||
        titleLower.Contains("headphone") || titleLower.Contains("earphone") || titleLower.Contains("buds") || titleLower.Contains("handsfree"))
        return "Headphone";
    if (titleLower.Contains("پاوربانک") || titleLower.Contains("powerbank") || titleLower.Contains("شارژر همراه"))
        return "PowerBank";
    if (titleLower.Contains("کنسول") || titleLower.Contains("playstation") || titleLower.Contains("xbox") || titleLower.Contains("ps5") || titleLower.Contains("ps4"))
        return "Console";
    if (titleLower.Contains("اسپیکر") || titleLower.Contains("speaker") || titleLower.Contains("بلندگو"))
        return "Speaker";

    return "Unknown";
}

static List<string> ParseCsvLine(string line)
{
    var fields = new List<string>();
    var inQuotes = false;
    var currentField = new System.Text.StringBuilder();

    for (var i = 0; i < line.Length; i++)
    {
        var c = line[i];

        if (c == '"')
        {
            if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
            {
                currentField.Append('"');
                i++;
            }
            else
            {
                inQuotes = !inQuotes;
            }
        }
        else if (c == ',' && !inQuotes)
        {
            fields.Add(currentField.ToString());
            currentField.Clear();
        }
        else
        {
            currentField.Append(c);
        }
    }

    fields.Add(currentField.ToString());
    return fields;
}

static string BuildCsvLine(List<string> fields)
{
    var parts = new List<string>();
    foreach (var field in fields)
    {
        if (field.Contains(',') || field.Contains('"') || field.Contains('\n'))
        {
            parts.Add($"\"{field.Replace("\"", "\"\"")}\"");
        }
        else
        {
            parts.Add(field);
        }
    }
    return string.Join(",", parts);
}

static async Task<int> RunBuildMobile140ReferenceAsync(CrawlCliOptions cli)
{
    Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Information()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    Log.Information("Building Mobile140 reference index");

    try
    {
        var indexer = new Mobile140ReferenceIndexer();

        // Default fixtures path
        var fixturesPath = cli.FixturesPath ?? "../../Test/VWare.Crawler.Lab/Fixtures/mobile140/sitemap and indexing";
        var outputDir = cli.OutputDir ?? "./Data/mobile140-references";

        if (!Directory.Exists(fixturesPath))
        {
            Console.WriteLine($"Error: Fixtures directory not found: {fixturesPath}");
            Console.WriteLine("Use --fixturesPath to specify the Mobile140 API fixtures directory.");
            return 1;
        }

        Console.WriteLine($"Loading fixtures from: {fixturesPath}");

        var indexes = indexer.IndexFromDirectory(fixturesPath);

        if (indexes.Count == 0)
        {
            Console.WriteLine("Warning: No products indexed. Check fixture files contain valid Mobile140 API responses.");
            return 1;
        }

        // Save indexes
        await indexer.SaveIndexesAsync(indexes, outputDir);

        Console.WriteLine();
        Console.WriteLine("=== Mobile140 Reference Index Build Complete ===");
        Console.WriteLine($"Output directory: {outputDir}");

        var totalProducts = 0;
        foreach (var (category, index) in indexes.OrderByDescending(x => x.Value.TotalProducts))
        {
            Console.WriteLine($"  {category}: {index.TotalProducts} products");
            totalProducts += index.TotalProducts;
        }
        Console.WriteLine($"  Total: {totalProducts} products");

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Mobile140 reference index building terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static async Task<int> RunFillMobile140LinksAsync(CrawlCliOptions cli)
{
    var inputCsvPath = cli.InputCsvPath ?? cli.ResultCsvPath;
    if (string.IsNullOrWhiteSpace(inputCsvPath))
    {
        Console.WriteLine("Error: --input-csv is required for filling Mobile140 links.");
        Console.WriteLine("Example: dotnet run -- --fill-mobile140-links --input-csv ./Data/link_matcher_input.csv");
        return 1;
    }

    Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Information()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    Log.Information("Filling Mobile140 links from CSV: {Path}", inputCsvPath);

    try
    {
        // Load Mobile140 reference indexes
        var mobile140IndexPath = cli.SupplierIndexPath ?? "./Data/mobile140-references";
        var mobile140Indexer = new Mobile140ReferenceIndexer();
        var mobile140Indexes = await mobile140Indexer.LoadIndexesAsync(mobile140IndexPath);

        if (mobile140Indexes.Count == 0)
        {
            Console.WriteLine($"Error: No Mobile140 indexes found in {mobile140IndexPath}");
            Console.WriteLine("Run --build-mobile140-ref first to build the index.");
            return 1;
        }

        foreach (var (category, index) in mobile140Indexes)
        {
            Log.Information("Loaded {Category}: {Count} products", category, index.TotalProducts);
        }

        // Build ProductMatcher for each category
        var matchersByCategory = new Dictionary<string, ProductMatcher>(StringComparer.OrdinalIgnoreCase);
        foreach (var (category, index) in mobile140Indexes)
        {
            if (!FeaturePackFactory.IsSupported(category))
                continue;

            var featurePacks = index.Products
                .Where(p => p.CategoryConfidence <= CategoryConfidence.Low) // Include all confidence levels
                .Select(p =>
                {
                    try
                    {
                        return FeaturePackFactory.FromMobile140Product(p);
                    }
                    catch
                    {
                        return null;
                    }
                })
                .Where(fp => fp != null)
                .Cast<BaseFeaturePack>()
                .ToList();

            if (featurePacks.Count > 0)
            {
                matchersByCategory[category] = new ProductMatcher(featurePacks);
                Log.Information("Built matcher for {Category}: {Count} products", category, featurePacks.Count);
            }
        }

        // Read and process CSV
        var lines = await File.ReadAllLinesAsync(inputCsvPath);
        if (lines.Length == 0)
        {
            Console.WriteLine("Error: CSV file is empty.");
            return 1;
        }

        var header = lines[0];
        var headerFields = ParseCsvLine(header);

        // Find column indices - Mobile140 links column
        var snappShopNameIndex = headerFields.FindIndex(h => h.Contains("SnappShop Name", StringComparison.OrdinalIgnoreCase) || h.Contains("8-SnappShop Name", StringComparison.OrdinalIgnoreCase));
        var categoryIndex = headerFields.FindIndex(h => h.Contains("Category", StringComparison.OrdinalIgnoreCase) && !h.Contains("sub", StringComparison.OrdinalIgnoreCase));
        var brandIndex = headerFields.FindIndex(h => h.Contains("Brand", StringComparison.OrdinalIgnoreCase) || h.Contains("4-", StringComparison.OrdinalIgnoreCase));

        // Mobile140 links - column 9 (0-based index 8) and color column 10 (0-based index 9)
        var mobile140LinksIndex = headerFields.FindIndex(h =>
            h.Contains("Mobile140", StringComparison.OrdinalIgnoreCase) &&
            (h.Contains("Link", StringComparison.OrdinalIgnoreCase) || h.Contains("9-", StringComparison.OrdinalIgnoreCase)));
        var mobile140ColorIndex = headerFields.FindIndex(h =>
            h.Contains("Mobile140", StringComparison.OrdinalIgnoreCase) &&
            h.Contains("Color", StringComparison.OrdinalIgnoreCase));

        // If not found by name, try by position (9-Mobile140 Links = index 8, 10-Mobile140 Color = index 9)
        if (mobile140LinksIndex < 0)
        {
            for (int i = 0; i < headerFields.Count; i++)
            {
                if (headerFields[i].StartsWith("9-", StringComparison.OrdinalIgnoreCase) ||
                    headerFields[i].Contains("9-Mobile140", StringComparison.OrdinalIgnoreCase))
                {
                    mobile140LinksIndex = i;
                    break;
                }
            }
        }
        if (mobile140ColorIndex < 0 && mobile140LinksIndex >= 0)
        {
            mobile140ColorIndex = mobile140LinksIndex + 1;
        }

        if (snappShopNameIndex < 0)
        {
            Console.WriteLine("Error: Could not find SnappShop Name column in CSV.");
            return 1;
        }

        if (mobile140LinksIndex < 0)
        {
            Console.WriteLine("Error: Could not find Mobile140 Links column in CSV.");
            Console.WriteLine("Expected column header containing 'Mobile140' and 'Link' or starting with '9-'.");
            return 1;
        }

        Log.Information("Column indices - SnappShop Name: {Name}, Category: {Cat}, Mobile140 Links: {Links}, Mobile140 Color: {Color}",
            snappShopNameIndex, categoryIndex, mobile140LinksIndex, mobile140ColorIndex);

        var outputLines = new List<string> { header };
        var totalRows = 0;
        var filledCount = 0;
        var noMatchCount = 0;
        var skippedCount = 0;

        for (int lineNum = 1; lineNum < lines.Length; lineNum++)
        {
            var line = lines[lineNum];
            if (string.IsNullOrWhiteSpace(line))
            {
                outputLines.Add(line);
                continue;
            }

            var fields = ParseCsvLine(line);
            totalRows++;

            // Ensure we have enough fields
            while (fields.Count <= Math.Max(mobile140LinksIndex, mobile140ColorIndex))
            {
                fields.Add(string.Empty);
            }

            // Skip if already has Mobile140 link
            if (!string.IsNullOrWhiteSpace(fields[mobile140LinksIndex]) &&
                !fields[mobile140LinksIndex].Equals("N/A", StringComparison.OrdinalIgnoreCase))
            {
                skippedCount++;
                outputLines.Add(BuildCsvLine(fields));
                continue;
            }

            // Get product info
            var productName = snappShopNameIndex < fields.Count ? fields[snappShopNameIndex] : "";
            var category = categoryIndex >= 0 && categoryIndex < fields.Count ? fields[categoryIndex] : "";
            var brand = brandIndex >= 0 && brandIndex < fields.Count ? fields[brandIndex] : "";

            if (string.IsNullOrWhiteSpace(productName))
            {
                outputLines.Add(BuildCsvLine(fields));
                continue;
            }

            // Detect category from product name if not specified
            var categoryCode = !string.IsNullOrEmpty(category)
                ? MapCategoryToCategoryCode(category)
                : DetectCategoryFromTitle(productName);

            if (string.IsNullOrEmpty(categoryCode) || !matchersByCategory.TryGetValue(categoryCode, out var matcher))
            {
                noMatchCount++;
                outputLines.Add(BuildCsvLine(fields));
                continue;
            }

            // Try to match - create a SnappShop product from CSV row
            try
            {
                var mockProduct = new SnappShopReferenceProduct
                {
                    ProductId = lineNum.ToString(),
                    TitleFa = productName,
                    Url = $"row-{lineNum}",
                    Brand = brand,
                    CategoryCode = categoryCode,
                    BrandCode = brand?.ToLowerInvariant().Replace(" ", "") ?? ExtractBrandFromTitle(productName)?.ToLowerInvariant().Replace(" ", "") ?? string.Empty,
                    Model = ExtractModelFromTitle(productName)
                };

                // Try to extract storage/RAM for mobile products
                if (categoryCode == "Mobile" || categoryCode == "Tablet")
                {
                    var storageMatch = System.Text.RegularExpressions.Regex.Match(productName, @"(\d+)\s*(?:GB|گیگ)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var storage))
                    {
                        if (storage >= 32)
                            mockProduct.StorageGb = storage;
                    }
                }

                var sourceFeaturePack = FeaturePackFactory.FromSnappShopProduct(mockProduct);
                string? matchedUrl = null;

                // For headphones, use title-based matching (more accurate for model variants)
                if (categoryCode == "Headphone" && mobile140Indexes.TryGetValue("Headphone", out var headphoneIndex))
                {
                    matchedUrl = FindHeadphoneByTitleMatch(productName, brand, headphoneIndex.Products);
                }

                // For other categories, use FeaturePack matching
                if (matchedUrl == null)
                {
                    var matches = matcher.FindAllMatches(sourceFeaturePack, 3);
                    if (matches.Count > 0 && matches[0].Score >= 80)
                    {
                        matchedUrl = matches[0].MatchedProduct?.Url;
                    }
                }

                if (!string.IsNullOrEmpty(matchedUrl))
                {
                    fields[mobile140LinksIndex] = matchedUrl;
                    if (mobile140ColorIndex >= 0 && mobile140ColorIndex < fields.Count)
                    {
                        fields[mobile140ColorIndex] = "byBot";
                    }
                    filledCount++;
                }
                else
                {
                    noMatchCount++;
                }
            }
            catch
            {
                noMatchCount++;
            }

            outputLines.Add(BuildCsvLine(fields));

            if (totalRows % 500 == 0)
            {
                Log.Information("Progress: {Total} rows, {Filled} filled, {NoMatch} no match, {Skipped} skipped",
                    totalRows, filledCount, noMatchCount, skippedCount);
            }
        }

        // Write output
        var outputPath = Path.Combine(
            Path.GetDirectoryName(inputCsvPath) ?? ".",
            Path.GetFileNameWithoutExtension(inputCsvPath) + "_mobile140_filled.csv");

        await File.WriteAllLinesAsync(outputPath, outputLines);

        Console.WriteLine();
        Console.WriteLine("=== Mobile140 Link Filling Complete ===");
        Console.WriteLine($"Total rows processed: {totalRows}");
        Console.WriteLine($"Links filled: {filledCount}");
        Console.WriteLine($"No match found: {noMatchCount}");
        Console.WriteLine($"Skipped (already filled): {skippedCount}");
        Console.WriteLine($"Output file: {outputPath}");

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Mobile140 link filling terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static async Task<int> RunIndexMobile140LiveAsync(CrawlCliOptions cli)
{
    Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Information()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    var category = cli.Mobile140Category;
    var maxPages = cli.MaxPages;
    var outputDir = cli.OutputDir ?? "./Data/mobile140-references";

    if (string.IsNullOrEmpty(category))
    {
        Console.WriteLine("Error: --mobile140-category is required.");
        Console.WriteLine("Example: --index-mobile140-live --mobile140-category mobile --max-pages 10");
        Console.WriteLine();
        Console.WriteLine("Available categories:");
        Console.WriteLine("  mobile              - All mobile phones");
        Console.WriteLine("  headphone-handsfree - Headphones and handsfree");
        Console.WriteLine("  laptop-tablet       - Laptops and tablets");
        Console.WriteLine("  smart-watch         - Smartwatches");
        Console.WriteLine("  power-bank          - Power banks");
        Console.WriteLine("  speaker             - Speakers");
        Console.WriteLine("  game-console        - Gaming consoles");
        Console.WriteLine("  all                 - All categories (slow)");
        return 1;
    }

    Log.Information("Indexing Mobile140 products from live API");
    Log.Information("Category: {Category}, Max pages: {MaxPages}", category, maxPages);

    try
    {
        var indexer = new Mobile140ReferenceIndexer();
        var httpClient = new HttpClient();
        httpClient.DefaultRequestHeaders.Add("Accept", "application/json");
        httpClient.DefaultRequestHeaders.Add("Domain", "mobile140.com");
        httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");

        // Define category mappings
        var categoryMappings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["mobile"] = "mobile",
            ["headphone-handsfree"] = "headphone-handsfree",
            ["handsfree"] = "handsfree",
            ["laptop-tablet"] = "laptop-tablet",
            ["lap-top"] = "lap-top",
            ["tablet"] = "tablet",
            ["smart-watch"] = "smart-watch",
            ["smart-watch-smart-band"] = "smart-watch-smart-band",
            ["power-bank"] = "power-bank",
            ["speaker"] = "speaker",
            ["bluetooth-speaker"] = "bluetooth-speaker",
            ["game-console"] = "game-console",
            ["playstation"] = "playstation",
            ["xbox"] = "xbox",
            ["mobile-charger"] = "mobile-charger",
            ["cable-convertor"] = "cable-convertor",
        };

        var categoriesToIndex = new List<string>();

        if (category.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            // Index main categories
            categoriesToIndex.AddRange(new[] { "mobile", "headphone-handsfree", "laptop-tablet", "smart-watch-smart-band", "power-bank", "speaker", "game-console" });
        }
        else if (categoryMappings.TryGetValue(category, out var mappedCategory))
        {
            categoriesToIndex.Add(mappedCategory);
        }
        else
        {
            // Use as-is (user knows the exact category slug)
            categoriesToIndex.Add(category);
        }

        var allIndexes = new Dictionary<string, Mobile140ReferenceIndex>(StringComparer.OrdinalIgnoreCase);

        foreach (var categorySlug in categoriesToIndex)
        {
            Log.Information("Fetching category: {Category}", categorySlug);

            var allProducts = new List<Mobile140ReferenceProduct>();

            for (var page = 1; page <= maxPages; page++)
            {
                var requestBody = new
                {
                    category = categorySlug,
                    title = (string?)null,
                    brands = (string[]?)null,
                    propertyOptionIds = (int[]?)null,
                    minAmount = (long?)null,
                    maxAmount = (long?)null,
                    inStock = false,
                    order = 3,
                    page = page,
                    pageSize = 24
                };

                var json = System.Text.Json.JsonSerializer.Serialize(requestBody);
                var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

                try
                {
                    var response = await httpClient.PostAsync("https://services.mobile140.com/client/ProductSearch/Category", content);

                    if (!response.IsSuccessStatusCode)
                    {
                        Log.Warning("API request failed for {Category} page {Page}: {Status}", categorySlug, page, response.StatusCode);
                        break;
                    }

                    var responseJson = await response.Content.ReadAsStringAsync();
                    var apiResponse = System.Text.Json.JsonSerializer.Deserialize<Mobile140ApiResponse>(responseJson, new System.Text.Json.JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });

                    if (apiResponse?.Data?.Products?.Items == null || apiResponse.Data.Products.Items.Count == 0)
                    {
                        Log.Information("No more products for {Category} at page {Page}", categorySlug, page);
                        break;
                    }

                    var products = indexer.IndexApiResponse(apiResponse, categorySlug);
                    allProducts.AddRange(products);

                    Log.Information("  Page {Page}: {Count} products (total: {Total})", page, products.Count, allProducts.Count);

                    // Small delay to avoid rate limiting
                    await Task.Delay(500);
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Error fetching {Category} page {Page}", categorySlug, page);
                    break;
                }
            }

            // Group products by category code and add to indexes
            foreach (var product in allProducts)
            {
                if (!allIndexes.TryGetValue(product.CategoryCode, out var index))
                {
                    index = new Mobile140ReferenceIndex { Category = product.CategoryCode };
                    allIndexes[product.CategoryCode] = index;
                }
                index.Products.Add(product);
            }

            Log.Information("Completed {Category}: {Count} products", categorySlug, allProducts.Count);
        }

        if (allIndexes.Count == 0)
        {
            Console.WriteLine("Warning: No products indexed.");
            return 1;
        }

        // Build lookup indexes and save
        foreach (var index in allIndexes.Values)
        {
            index.BuildIndexes();
        }

        await indexer.SaveIndexesAsync(allIndexes, outputDir);

        Console.WriteLine();
        Console.WriteLine("=== Mobile140 Live Index Complete ===");
        Console.WriteLine($"Output directory: {outputDir}");

        var totalProducts = 0;
        foreach (var (cat, index) in allIndexes.OrderByDescending(x => x.Value.TotalProducts))
        {
            Console.WriteLine($"  {cat}: {index.TotalProducts} products");
            totalProducts += index.TotalProducts;
        }
        Console.WriteLine($"  Total: {totalProducts} products");

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Mobile140 live indexing terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static async Task<int> RunBuild19KalaReferenceAsync(CrawlCliOptions cli)
{
    Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Information()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    var sitemapFile = cli.SitemapFile;
    var outputFile = cli.IndexFile ?? "./Data/19kala_reference.json";

    if (string.IsNullOrEmpty(sitemapFile))
    {
        // Default to fixtures path
        sitemapFile = @"D:\Games\V Ware\codex\VWare\Test\VWare.Crawler.Lab\Fixtures\19kala\Sitemap\19kala.com-sitemaps-fa.sitemap.products.xml.txt";
    }

    if (!File.Exists(sitemapFile))
    {
        Console.WriteLine($"Error: Sitemap file not found: {sitemapFile}");
        Console.WriteLine("Use --sitemap-file to specify the path to the 19kala products sitemap file.");
        return 1;
    }

    Log.Information("Building 19kala reference index from sitemap");
    Log.Information("Sitemap file: {SitemapFile}", sitemapFile);
    Log.Information("Output file: {OutputFile}", outputFile);

    try
    {
        var indexer = new NineteenKalaReferenceIndexer();
        var index = indexer.IndexFromSitemapFile(sitemapFile);

        // Ensure output directory exists
        var outputDir = Path.GetDirectoryName(outputFile);
        if (!string.IsNullOrEmpty(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }

        await indexer.SaveIndexAsync(index, outputFile);

        Console.WriteLine();
        Console.WriteLine("=== 19kala Reference Index Complete ===");
        Console.WriteLine($"Total products: {index.TotalProducts}");
        Console.WriteLine($"Brands found: {index.ByBrand.Count}");
        Console.WriteLine($"Models found: {index.ByModel.Count}");
        Console.WriteLine($"Output file: {outputFile}");

        // Show brand breakdown
        Console.WriteLine();
        Console.WriteLine("Top brands:");
        foreach (var (brand, products) in index.ByBrand.OrderByDescending(x => x.Value.Count).Take(10))
        {
            Console.WriteLine($"  {brand}: {products.Count} products");
        }

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "19kala reference building terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static async Task<int> RunFill19KalaLinksAsync(CrawlCliOptions cli)
{
    Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Information()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    var inputCsvPath = cli.InputCsvPath ?? cli.ResultCsvPath;
    var indexFile = cli.IndexFile ?? "./Data/19kala_reference.json";
    var minConfidence = cli.MinConfidence;

    if (string.IsNullOrWhiteSpace(inputCsvPath))
    {
        Console.WriteLine("Error: --input-csv is required for filling 19kala links.");
        Console.WriteLine("Example: dotnet run -- --fill-19kala-links --input-csv \"D:\\Data\\link_matcher_input_temp.csv\"");
        return 1;
    }

    if (!File.Exists(inputCsvPath))
    {
        Console.WriteLine($"Error: Input CSV file not found: {inputCsvPath}");
        return 1;
    }

    if (!File.Exists(indexFile))
    {
        Console.WriteLine($"Error: 19kala reference index not found: {indexFile}");
        Console.WriteLine("Run --build-19kala-ref first to build the reference index.");
        return 1;
    }

    Log.Information("Filling 19kala links in CSV");
    Log.Information("Input CSV: {InputCsv}", inputCsvPath);
    Log.Information("Reference index: {IndexFile}", indexFile);
    Log.Information("Min confidence: {MinConfidence}", minConfidence);

    try
    {
        // Load index
        var indexer = new NineteenKalaReferenceIndexer();
        var index = await indexer.LoadIndexAsync(indexFile);

        if (index == null || index.TotalProducts == 0)
        {
            Console.WriteLine("Error: Failed to load 19kala reference index or index is empty.");
            return 1;
        }

        Log.Information("Loaded {Count} products from reference index", index.TotalProducts);

        // Read CSV
        var lines = await File.ReadAllLinesAsync(inputCsvPath, System.Text.Encoding.UTF8);
        if (lines.Length == 0)
        {
            Console.WriteLine("Error: Input CSV is empty.");
            return 1;
        }

        var header = lines[0];
        var columns = ParseCsvLine(header);

        // Find column indices - 19kala.com Link should be at index 65, color at 66
        var snappShopNameIndex = FindColumnIndex(columns, "Snappshop Name", "SnappShop Name", "8-Snappshop Name");
        var nineteenKalaLinkIndex = FindColumnIndex(columns, "19kala.com Link", "19kala Link", "NineteenKala Link");
        var nineteenKalaColorIndex = FindColumnIndex(columns, "19kala.com color", "19kala Color", "NineteenKala Color");

        if (snappShopNameIndex < 0)
        {
            Console.WriteLine("Error: Could not find SnappShop Name column in CSV.");
            return 1;
        }

        if (nineteenKalaLinkIndex < 0)
        {
            // Try to use index 65 as fallback
            nineteenKalaLinkIndex = 65;
            Log.Warning("Could not find 19kala Link column header, using index {Index}", nineteenKalaLinkIndex);
        }

        if (nineteenKalaColorIndex < 0)
        {
            // Try to use index 66 as fallback
            nineteenKalaColorIndex = 66;
            Log.Warning("Could not find 19kala Color column header, using index {Index}", nineteenKalaColorIndex);
        }

        Log.Information("Column indices - SnappShopName: {NameIdx}, 19kalaLink: {LinkIdx}, 19kalaColor: {ColorIdx}",
            snappShopNameIndex, nineteenKalaLinkIndex, nineteenKalaColorIndex);

        // Process rows
        var outputLines = new List<string> { header };
        var totalRows = 0;
        var filledCount = 0;
        var noMatchCount = 0;
        var skippedCount = 0;

        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line))
            {
                outputLines.Add(line);
                continue;
            }

            var fields = ParseCsvLine(line);

            // Get SnappShop name
            var snappShopName = fields.Count > snappShopNameIndex ? fields[snappShopNameIndex]?.Trim() : null;

            if (string.IsNullOrWhiteSpace(snappShopName))
            {
                outputLines.Add(line);
                continue;
            }

            totalRows++;

            // Check if 19kala link is already filled
            var existingLink = fields.Count > nineteenKalaLinkIndex ? fields[nineteenKalaLinkIndex]?.Trim() : null;
            if (!string.IsNullOrWhiteSpace(existingLink) &&
                (existingLink.StartsWith("http://") || existingLink.StartsWith("https://")))
            {
                skippedCount++;
                outputLines.Add(line);
                continue;
            }

            // Try to match
            var matchResult = MatchProduct(snappShopName, index, minConfidence);

            // Ensure fields list is long enough
            while (fields.Count <= Math.Max(nineteenKalaLinkIndex, nineteenKalaColorIndex))
            {
                fields.Add("");
            }

            if (matchResult != null)
            {
                // Fill the link and mark with byBot
                fields[nineteenKalaLinkIndex] = matchResult.Url;
                fields[nineteenKalaColorIndex] = "byBot";
                filledCount++;

                Log.Debug("Matched row {Row}: {Name} -> {Url} (Score: {Score})",
                    i, snappShopName, matchResult.Url, matchResult.Score);
            }
            else
            {
                noMatchCount++;
            }

            outputLines.Add(ToCsvLine(fields));

            if (totalRows % 500 == 0)
            {
                Log.Information("Progress: {Total} rows, {Filled} filled, {NoMatch} no match, {Skipped} skipped",
                    totalRows, filledCount, noMatchCount, skippedCount);
            }
        }

        // Write output
        var outputPath = Path.Combine(
            Path.GetDirectoryName(inputCsvPath) ?? ".",
            Path.GetFileNameWithoutExtension(inputCsvPath) + "_19kala_filled.csv");

        await File.WriteAllLinesAsync(outputPath, outputLines, System.Text.Encoding.UTF8);

        Console.WriteLine();
        Console.WriteLine("=== 19kala Link Filling Complete ===");
        Console.WriteLine($"Total rows processed: {totalRows}");
        Console.WriteLine($"Links filled: {filledCount}");
        Console.WriteLine($"No match found: {noMatchCount}");
        Console.WriteLine($"Skipped (already filled): {skippedCount}");
        Console.WriteLine($"Output file: {outputPath}");

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "19kala link filling terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static (string? Brand, string? Category, string? Model, string? ModelNormalized, int? StorageGb, int? RamGb, List<string> Tokens) ExtractSourceProductInfo(string snappShopName)
{
    var lowerName = snappShopName.ToLowerInvariant();
    string? brand = null;
    string? category = null;
    string? model = null;
    string? modelNormalized = null;
    int? storageGb = null;
    int? ramGb = null;
    var tokens = new List<string>();

    // Brand patterns (inline)
    var brandPatterns = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["Samsung"] = new[] { "سامسونگ", "samsung", "گلکسی", "galaxy" },
        ["Apple"] = new[] { "اپل", "apple", "آیفون", "iphone", "ایرپاد", "airpod", "اپل واچ", "apple watch" },
        ["Xiaomi"] = new[] { "شیائومی", "xiaomi", "ردمی", "redmi", "پوکو", "poco" },
        ["Huawei"] = new[] { "هوآوی", "هواوی", "huawei" },
        ["Honor"] = new[] { "آنر", "honor" },
        ["Nokia"] = new[] { "نوکیا", "nokia" },
        ["OnePlus"] = new[] { "وان پلاس", "oneplus", "one plus" },
        ["Sony"] = new[] { "سونی", "sony", "اکسپریا", "xperia" },
        ["LG"] = new[] { "ال جی", "lg" },
        ["HTC"] = new[] { "اچ تی سی", "htc" },
        ["Motorola"] = new[] { "موتورولا", "motorola", "moto" },
        ["Realme"] = new[] { "ریلمی", "realme" },
        ["Oppo"] = new[] { "اوپو", "oppo" },
        ["Vivo"] = new[] { "ویوو", "vivo" },
        ["Nothing"] = new[] { "ناتینگ", "nothing" },
        ["Google"] = new[] { "گوگل", "google", "پیکسل", "pixel" },
        ["Asus"] = new[] { "ایسوس", "asus", "زنفون", "zenfone" },
        ["Lenovo"] = new[] { "لنوو", "lenovo" },
        ["Amazfit"] = new[] { "امیزفیت", "amazfit" },
        ["Mibro"] = new[] { "میبرو", "mibro" },
        ["GreenLion"] = new[] { "گرین لاین", "green lion", "greenlion" },
        ["Kieslect"] = new[] { "کیسلکت", "kieslect" },
        ["Anker"] = new[] { "انکر", "anker", "soundcore" },
        ["JBL"] = new[] { "جی بی ال", "jbl" },
        ["QCY"] = new[] { "کیو سی وای", "qcy" },
        ["Baseus"] = new[] { "باسئوس", "baseus" },
        ["Glorimi"] = new[] { "گلوریمی", "glorimi" },
        ["iMiki"] = new[] { "آی میکی", "ایمیکی", "imiki", "i miki" },
        ["Promate"] = new[] { "پرومیت", "promate" },
        ["Skmei"] = new[] { "اسکمی", "skmei" },
        ["Joyroom"] = new[] { "جوی روم", "joyroom" },
        ["Sventi"] = new[] { "سوِنتی می", "سونتی می", "sventi", "seventy" },
        ["Borofone"] = new[] { "بروفون", "borofone" },
        ["Haynoteco"] = new[] { "هاینوتکو", "haynoteco", "hynoteco" },
    };

    // Extract brand
    foreach (var (brandName, patterns) in brandPatterns)
    {
        foreach (var pattern in patterns)
        {
            if (lowerName.Contains(pattern.ToLowerInvariant()))
            {
                brand = brandName;
                break;
            }
        }
        if (brand != null) break;
    }

    // Category patterns (inline)
    var categoryPatterns = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["Handsfree"] = new[] { "هندزفری", "handsfree", "هدفون", "headphone", "ایرپاد", "airpod", "buds", "بادز", "earphone", "هدست", "headset", "ایرفون" },
        ["Smartwatch"] = new[] { "ساعت هوشمند", "ساعت", "watch", "واچ", "smart watch", "smartwatch", "اسمارت واچ", "مچ بند", "mi band" },
        ["Tablet"] = new[] { "تبلت", "tablet", "تب", "tab", "آیپد", "ipad" },
        ["PowerBank"] = new[] { "پاوربانک", "powerbank", "power bank", "شارژر همراه" },
        ["Speaker"] = new[] { "اسپیکر", "speaker", "بلندگو", "بلوتوثی" },
        ["Charger"] = new[] { "شارژر", "charger", "آداپتور", "adapter", "شارژر موبایل", "شارژر تبلت" },
        ["Cable"] = new[] { "کابل", "cable", "تبدیل", "مبدل", "converter" },
        ["Case"] = new[] { "قاب", "کاور", "case", "cover", "محافظ", "گلس", "glass" },
        ["Laptop"] = new[] { "لپ تاپ", "لپتاپ", "laptop", "notebook", "مک بوک", "macbook" },
        ["Gaming"] = new[] { "پلی استیشن", "playstation", "ps5", "ps4", "کنسول", "console", "xbox" },
    };

    // Extract category (order matters - check specific categories first)
    var categoryOrder = new[] { "Smartwatch", "Handsfree", "Tablet", "PowerBank", "Speaker", "Charger", "Cable", "Case", "Laptop", "Gaming" };
    foreach (var cat in categoryOrder)
    {
        if (categoryPatterns.TryGetValue(cat, out var patterns))
        {
            foreach (var pattern in patterns)
            {
                if (lowerName.Contains(pattern.ToLowerInvariant()))
                {
                    category = cat;
                    break;
                }
            }
        }
        if (category != null) break;
    }

    // Default to Mobile for phone brands
    if (category == null && brand != null)
    {
        var phoneBrands = new[] { "Samsung", "Apple", "Xiaomi", "Huawei", "Honor", "Nokia", "OnePlus",
                                   "Sony", "LG", "HTC", "Motorola", "Realme", "Oppo", "Vivo", "Nothing", "Google" };
        if (phoneBrands.Contains(brand, StringComparer.OrdinalIgnoreCase))
        {
            if (!lowerName.Contains("buds") && !lowerName.Contains("بادز") &&
                !lowerName.Contains("watch") && !lowerName.Contains("واچ") && !lowerName.Contains("ساعت") &&
                !lowerName.Contains("airpod") && !lowerName.Contains("ایرپاد") &&
                !lowerName.Contains("هندزفری") && !lowerName.Contains("هدفون") &&
                !lowerName.Contains("tab") && !lowerName.Contains("تبلت") &&
                !lowerName.Contains("ipad") && !lowerName.Contains("آیپد"))
            {
                category = "Mobile";
            }
        }
    }

    // Model patterns by brand (inline)
    var modelPatterns = new Dictionary<string, (string Pattern, string Prefix)[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["Samsung"] = new[]
        {
            (@"galaxy\s*(s\d{1,2}\s*(?:ultra|plus|\+|fe)?)", "Galaxy "),
            (@"galaxy\s*(a\d{1,2}\s*s?)", "Galaxy "),
            (@"galaxy\s*(z\s*(?:fold|flip)\s*\d+)", "Galaxy "),
            (@"galaxy\s*(m\d{1,2})", "Galaxy "),
            (@"galaxy\s*(note\s*\d+)", "Galaxy "),
            (@"galaxy\s*(buds\s*\d*\s*(?:pro|plus|fe|live)?)", "Galaxy "),
            (@"گلکسی\s*(اس\s*\d+|a\d+|s\d+)", "Galaxy "),
        },
        ["Apple"] = new[]
        {
            (@"iphone\s*(\d{1,2}\s*(?:pro\s*max|pro|plus|mini)?)", "iPhone "),
            (@"آیفون\s*(\d{1,2}\s*(?:پرو\s*مکس|پرو|پلاس|مینی)?)", "iPhone "),
            (@"airpods?\s*pro\s*(\d+)(?:st|nd|rd|th)?\s*(?:gen|generation)?", "AirPods Pro "),
            (@"airpods?\s*(pro\s*(?:max)?)", "AirPods "),
            (@"airpods?\s*max", "AirPods Max"),
            (@"airpods?\s*(\d+)", "AirPods "),
            (@"ایرپاد\s*(پرو\s*\d*|مکس|\d+)?", "AirPods "),
            (@"ایرفون.*اپل.*airpods?\s*pro\s*(\d+)", "AirPods Pro "),
            (@"ایرفون.*اپل.*airpods?\s*(\d+)", "AirPods "),
            (@"هدفون.*اپل.*airpods?\s*(\d+)", "AirPods "),
            (@"apple\s*watch\s*(ultra\s*\d*|se\s*\d*|series\s*\d+|\d+)?", "Apple Watch "),
        },
        ["Xiaomi"] = new[]
        {
            (@"redmi\s*(note\s*\d{1,2}\s*(?:pro\s*(?:plus|\+)?|pro|s|t)?)", "Redmi "),
            (@"redmi\s*(\d{1,2}\s*(?:pro|a|c|t)?)", "Redmi "),
            (@"poco\s*([xmfc]\d{1,2}\s*(?:pro|gt|neo)?)", "POCO "),
            (@"mi\s*(\d{1,2}\s*(?:t\s*pro|t|ultra|pro|lite)?)", "Mi "),
            (@"ردمی\s*(نوت\s*\d+|\d+)", "Redmi "),
        },
        ["Nokia"] = new[] { (@"nokia\s*(\d{1,4}(?:\.\d)?)", "Nokia "), (@"نوکیا\s*(\d+)", "Nokia ") },
        ["Huawei"] = new[] { (@"huawei\s*(p\d{1,2}\s*(?:pro|lite)?)", "Huawei "), (@"huawei\s*(mate\s*\d{1,2}\s*(?:pro)?)", "Huawei "), (@"huawei\s*(nova\s*\d*)", "Huawei ") },
        ["Honor"] = new[] { (@"honor\s*(\d{1,2}\s*(?:x|pro|lite)?)", "Honor ") },
        ["OnePlus"] = new[] { (@"oneplus\s*(\d{1,2}\s*(?:t|pro|r)?)", "OnePlus ") },
        ["Motorola"] = new[] { (@"moto\s*([gxez]\s*\d*\s*(?:plus|play|power)?)", "Moto ") },
        ["Realme"] = new[] { (@"realme\s*(\d{1,2}\s*(?:pro|i)?)", "Realme "), (@"realme\s*(gt\s*\d*\s*(?:neo)?)", "Realme "), (@"realme\s*(c\d{1,2})", "Realme ") },
        ["Amazfit"] = new[] { (@"amazfit\s*(gts\s*\d*\s*(?:mini|pro|se)?)", "Amazfit "), (@"amazfit\s*(gtr\s*\d*\s*(?:mini|pro|se)?)", "Amazfit "), (@"amazfit\s*(bip\s*\d*\s*(?:u|s|lite|pro)?)", "Amazfit "), (@"amazfit\s*(t-rex\s*\d*\s*(?:ultra|pro)?)", "Amazfit "), (@"amazfit\s*(balance|cheetah|falcon|active)", "Amazfit ") },
        ["Mibro"] = new[] { (@"mibro\s*(lite\s*\d*)", "Mibro "), (@"mibro\s*(air|watch|color)", "Mibro ") },
        ["Kieslect"] = new[] { (@"kieslect\s*(kr\s*\d+)", "Kieslect "), (@"kieslect\s*(ks\s*\d+)", "Kieslect "), (@"kieslect\s*(calling\s*\d*)", "Kieslect ") },
        ["GreenLion"] = new[] { (@"green\s*lion\s*(smart\s*watch\s*\d*)", "GreenLion ") },
    };

    // Extract model
    if (!string.IsNullOrEmpty(brand) && modelPatterns.TryGetValue(brand, out var brandModelPatterns))
    {
        foreach (var (pattern, prefix) in brandModelPatterns)
        {
            var match = System.Text.RegularExpressions.Regex.Match(lowerName, pattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (match.Success && match.Groups.Count > 1)
            {
                var modelPart = match.Groups[1].Value.Trim();
                model = prefix + modelPart;
                modelNormalized = System.Text.RegularExpressions.Regex.Replace(model.ToLowerInvariant(), @"[^a-z0-9]", "");
                break;
            }
        }
    }

    // Extract storage
    var storageMatch = System.Text.RegularExpressions.Regex.Match(lowerName, @"(\d{2,4})\s*(?:gb|گیگ)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var storage))
    {
        if (storage >= 16 && storage <= 2048)
            storageGb = storage;
    }

    // Extract RAM
    var ramMatch = System.Text.RegularExpressions.Regex.Match(lowerName, @"(\d{1,2})\s*(?:gb|گیگ)\s*(?:ram|رم)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    if (ramMatch.Success && int.TryParse(ramMatch.Groups[1].Value, out var ram))
    {
        if (ram >= 1 && ram <= 24)
            ramGb = ram;
    }

    // Build tokens
    var parts = System.Text.RegularExpressions.Regex.Split(lowerName, @"[\s\-_,()]+");
    foreach (var part in parts)
    {
        if (part.Length >= 2)
        {
            tokens.Add(System.Text.RegularExpressions.Regex.Replace(part, @"[^a-z0-9\u0600-\u06FF]", ""));
        }
    }

    return (brand, category, model, modelNormalized, storageGb, ramGb, tokens);
}

static NineteenKalaMatchResult? MatchProduct(string snappShopName, NineteenKalaReferenceIndex index, double minConfidence)
{
    // Extract source product info
    var (brand, category, model, modelNormalized, storageGb, ramGb, tokens) = ExtractSourceProductInfo(snappShopName);

    // ============================================
    // HARD REJECT RULE 1: Brand must be known
    // ============================================
    if (string.IsNullOrEmpty(brand))
        return null;

    // ============================================
    // HARD REJECT RULE 2: Category must be known
    // ============================================
    if (string.IsNullOrEmpty(category))
        return null;

    // ============================================
    // Get candidates by Brand + Category
    // ============================================
    var key = $"{brand}|{category}";
    List<NineteenKalaReferenceProduct>? candidates = null;

    if (!index.ByBrandAndCategory.TryGetValue(key, out candidates) || candidates.Count == 0)
    {
        if (!index.ByBrand.TryGetValue(brand, out candidates) || candidates.Count == 0)
            return null;

        candidates = candidates.Where(p =>
            string.Equals(p.Category, category, StringComparison.OrdinalIgnoreCase)).ToList();

        if (candidates.Count == 0)
            return null;
    }

    // ============================================
    // HARD REJECT RULE 3: Model must be extractable and match
    // ============================================
    if (string.IsNullOrEmpty(modelNormalized))
        return null;

    // Score candidates
    NineteenKalaReferenceProduct? bestMatch = null;
    double bestScore = 0;

    foreach (var candidate in candidates)
    {
        if (string.IsNullOrEmpty(candidate.ModelNormalized))
            continue;

        if (!IsModelMatch(modelNormalized, candidate.ModelNormalized))
            continue;

        var score = CalculateMatchScore(storageGb, ramGb, tokens, candidate);

        if (score > bestScore && score >= minConfidence)
        {
            bestScore = score;
            bestMatch = candidate;
        }
    }

    if (bestMatch != null)
    {
        return new NineteenKalaMatchResult
        {
            Url = bestMatch.Url,
            Score = bestScore,
            ProductSlug = bestMatch.Slug
        };
    }

    return null;
}

static bool IsModelMatch(string sourceModel, string candidateModel)
{
    // Exact match
    if (string.Equals(sourceModel, candidateModel, StringComparison.OrdinalIgnoreCase))
        return true;

    // Extract the model line prefix (e.g., "iphone", "galaxy", "redmi", "poco", "xiaomi")
    // These prefixes are NOT interchangeable even within the same brand
    var modelLinePrefixes = new[] {
        "iphone", "ipad", "airpods", "applewatch", "macbook",
        "galaxy", "galaxybuds", "galaxywatch", "galaxytab",
        "redmi", "redminote", "poco", "mi", "xiaomi", "miband",
        "pixel", "nothing", "moto", "realme", "honor", "nokia",
        "xperia", "zenfone", "oneplus", "huawei", "mate", "nova"
    };

    var sourcePrefix = modelLinePrefixes.FirstOrDefault(p => sourceModel.StartsWith(p, StringComparison.OrdinalIgnoreCase));
    var candidatePrefix = modelLinePrefixes.FirstOrDefault(p => candidateModel.StartsWith(p, StringComparison.OrdinalIgnoreCase));

    // If both have recognized prefixes, they must match (redmi != xiaomi, poco != redmi, etc.)
    if (sourcePrefix != null && candidatePrefix != null)
    {
        if (!string.Equals(sourcePrefix, candidatePrefix, StringComparison.OrdinalIgnoreCase))
            return false;
    }

    // Extract numbers from both models - these are critical for matching
    var sourceNumbers = System.Text.RegularExpressions.Regex.Matches(sourceModel, @"\d+")
        .Cast<System.Text.RegularExpressions.Match>()
        .Select(m => m.Value)
        .ToList();
    var candidateNumbers = System.Text.RegularExpressions.Regex.Matches(candidateModel, @"\d+")
        .Cast<System.Text.RegularExpressions.Match>()
        .Select(m => m.Value)
        .ToList();

    // If either has numbers, the primary number must match
    if (sourceNumbers.Count > 0 && candidateNumbers.Count > 0)
    {
        // Primary model number (first number) must match exactly
        if (sourceNumbers[0] != candidateNumbers[0])
            return false;
    }
    else if (sourceNumbers.Count != candidateNumbers.Count)
    {
        // One has numbers, other doesn't - no match
        return false;
    }

    // Extract base model (letters only, no numbers)
    var sourceBase = System.Text.RegularExpressions.Regex.Replace(sourceModel, @"\d+", "").ToLowerInvariant();
    var candidateBase = System.Text.RegularExpressions.Regex.Replace(candidateModel, @"\d+", "").ToLowerInvariant();

    // Base models should be exactly equal
    if (sourceBase == candidateBase)
        return true;

    // Define variant suffixes (order matters - check compound suffixes first to avoid double-counting)
    var variantSuffixes = new[] {
        "promax", "ultra", "plus", "lite", "mini", "pro", "max", "fe", "se",
        "anc", "active", "classic", "standard", "gen2", "gen3", "gen4"
    };

    // Extract which variant suffixes are present in each base
    var sourceSuffixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var candidateSuffixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var sourceCore = sourceBase;
    var candidateCore = candidateBase;

    foreach (var suffix in variantSuffixes)
    {
        if (sourceCore.Contains(suffix))
        {
            sourceSuffixes.Add(suffix);
            sourceCore = sourceCore.Replace(suffix, "");
        }
        if (candidateCore.Contains(suffix))
        {
            candidateSuffixes.Add(suffix);
            candidateCore = candidateCore.Replace(suffix, "");
        }
    }

    // Variant suffixes MUST match exactly (Pro must match Pro, Max must match Max, etc.)
    if (!sourceSuffixes.SetEquals(candidateSuffixes))
        return false;

    // After removing suffixes, the core models must match
    if (sourceCore == candidateCore)
        return true;

    // Allow if cores are very similar (one contains the other)
    if (!string.IsNullOrEmpty(sourceCore) && !string.IsNullOrEmpty(candidateCore) &&
        (sourceCore.Contains(candidateCore) || candidateCore.Contains(sourceCore)))
        return true;

    return false;
}

static double CalculateMatchScore(int? storageGb, int? ramGb, List<string> tokens, NineteenKalaReferenceProduct candidate)
{
    var score = 7.0; // Base score (brand + category + model matched)

    if (storageGb.HasValue && candidate.StorageGb.HasValue && storageGb == candidate.StorageGb)
        score += 1.5;

    if (ramGb.HasValue && candidate.RamGb.HasValue && ramGb == candidate.RamGb)
        score += 1.0;

    if (tokens.Count > 0 && candidate.SearchTokens.Count > 0)
    {
        var sourceTokensNorm = tokens
            .Select(t => System.Text.RegularExpressions.Regex.Replace(t.ToLowerInvariant(), @"[^a-z0-9]", ""))
            .Where(t => t.Length >= 2)
            .ToHashSet();

        var candidateTokensNorm = candidate.SearchTokens
            .Select(t => System.Text.RegularExpressions.Regex.Replace(t.ToLowerInvariant(), @"[^a-z0-9]", ""))
            .Where(t => t.Length >= 2)
            .ToHashSet();

        var overlap = sourceTokensNorm.Intersect(candidateTokensNorm).Count();
        var total = Math.Max(sourceTokensNorm.Count, candidateTokensNorm.Count);

        if (total > 0)
            score += (overlap / (double)total) * 0.5;
    }

    return Math.Min(score, 10.0);
}

static int FindColumnIndex(List<string> columns, params string[] possibleNames)
{
    for (var i = 0; i < columns.Count; i++)
    {
        var col = columns[i]?.Trim() ?? "";
        foreach (var name in possibleNames)
        {
            if (col.Contains(name, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }
    }
    return -1;
}

static string ToCsvLine(List<string> fields)
{
    var sb = new System.Text.StringBuilder();
    for (var i = 0; i < fields.Count; i++)
    {
        if (i > 0) sb.Append(',');

        var value = fields[i] ?? "";
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
        {
            sb.Append('"');
            sb.Append(value.Replace("\"", "\"\""));
            sb.Append('"');
        }
        else
        {
            sb.Append(value);
        }
    }
    return sb.ToString();
}

static async Task<int> RunBuildZitroReferenceAsync(CrawlCliOptions cli)
{
    Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Information()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    var sitemapFile = cli.SitemapFile;
    var outputFile = cli.IndexFile ?? "./Data/zitro_reference.json";

    if (string.IsNullOrEmpty(sitemapFile))
    {
        // Default to fixtures path
        sitemapFile = @"D:\Games\V Ware\codex\VWare\Test\VWare.Crawler.Lab\Fixtures\Zitro\sitemap\zitro.ir-product-sitemap.xml.txt";
    }

    if (!File.Exists(sitemapFile))
    {
        Console.WriteLine($"Error: Sitemap file not found: {sitemapFile}");
        Console.WriteLine("Use --sitemap-file to specify the path to the Zitro products sitemap file.");
        return 1;
    }

    Log.Information("Building Zitro reference index from sitemap");
    Log.Information("Sitemap file: {SitemapFile}", sitemapFile);
    Log.Information("Output file: {OutputFile}", outputFile);

    try
    {
        var indexer = new ZitroReferenceIndexer();
        var index = indexer.IndexFromSitemapFile(sitemapFile);

        // Ensure output directory exists
        var outputDir = Path.GetDirectoryName(outputFile);
        if (!string.IsNullOrEmpty(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }

        await indexer.SaveIndexAsync(index, outputFile);

        Console.WriteLine();
        Console.WriteLine("=== Zitro Reference Index Complete ===");
        Console.WriteLine($"Total products: {index.TotalProducts}");
        Console.WriteLine($"Brands found: {index.ByBrand.Count}");
        Console.WriteLine($"Categories found: {index.ByCategory.Count}");
        Console.WriteLine($"Models found: {index.ByModel.Count}");
        Console.WriteLine($"Output file: {outputFile}");

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Zitro reference building terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static async Task<int> RunFillZitroLinksAsync(CrawlCliOptions cli)
{
    Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Information()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    var inputCsvPath = cli.InputCsvPath ?? cli.ResultCsvPath;
    var indexFile = cli.IndexFile ?? "./Data/zitro_reference.json";
    var minConfidence = cli.MinConfidence;

    if (string.IsNullOrWhiteSpace(inputCsvPath))
    {
        Console.WriteLine("Error: --input-csv is required for filling Zitro links.");
        Console.WriteLine("Example: dotnet run -- --fill-zitro-links --input-csv \"D:\\Data\\link_matcher_input_temp.csv\"");
        return 1;
    }

    if (!File.Exists(inputCsvPath))
    {
        Console.WriteLine($"Error: Input CSV file not found: {inputCsvPath}");
        return 1;
    }

    if (!File.Exists(indexFile))
    {
        Console.WriteLine($"Error: Zitro reference index not found: {indexFile}");
        Console.WriteLine("Run --build-zitro-ref first to build the reference index.");
        return 1;
    }

    Log.Information("Filling Zitro links in CSV");
    Log.Information("Input CSV: {InputCsv}", inputCsvPath);
    Log.Information("Reference index: {IndexFile}", indexFile);
    Log.Information("Min confidence: {MinConfidence}", minConfidence);

    try
    {
        // Load index
        var indexer = new ZitroReferenceIndexer();
        var index = await indexer.LoadIndexAsync(indexFile);

        if (index == null || index.TotalProducts == 0)
        {
            Console.WriteLine("Error: Failed to load Zitro reference index or index is empty.");
            return 1;
        }

        Log.Information("Loaded {Count} products from reference index", index.TotalProducts);

        // Read CSV
        var lines = await File.ReadAllLinesAsync(inputCsvPath, System.Text.Encoding.UTF8);
        if (lines.Length == 0)
        {
            Console.WriteLine("Error: Input CSV is empty.");
            return 1;
        }

        var header = lines[0];
        var columns = ParseCsvLine(header);

        // Find column indices - Zitro Links should be at index 87, color at 88
        var snappShopNameIndex = FindColumnIndex(columns, "Snappshop Name", "SnappShop Name", "8-Snappshop Name");
        var zitroLinkIndex = FindColumnIndex(columns, "Zitro Link", "Zitro Links", "zitro.ir Link");
        var zitroColorIndex = FindColumnIndex(columns, "Zitro Color", "zitro.ir Color");

        if (snappShopNameIndex < 0)
        {
            Console.WriteLine("Error: Could not find SnappShop Name column in CSV.");
            return 1;
        }

        if (zitroLinkIndex < 0)
        {
            // Try to use index 87 as fallback
            zitroLinkIndex = 87;
            Log.Warning("Could not find Zitro Link column header, using index {Index}", zitroLinkIndex);
        }

        if (zitroColorIndex < 0)
        {
            // Try to use index 88 as fallback
            zitroColorIndex = 88;
            Log.Warning("Could not find Zitro Color column header, using index {Index}", zitroColorIndex);
        }

        Log.Information("Column indices - SnappShopName: {NameIdx}, ZitroLink: {LinkIdx}, ZitroColor: {ColorIdx}",
            snappShopNameIndex, zitroLinkIndex, zitroColorIndex);

        // Process rows
        var outputLines = new List<string> { header };
        var totalRows = 0;
        var filledCount = 0;
        var noMatchCount = 0;
        var skippedCount = 0;

        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line))
            {
                outputLines.Add(line);
                continue;
            }

            var fields = ParseCsvLine(line);

            // Get SnappShop name
            var snappShopName = fields.Count > snappShopNameIndex ? fields[snappShopNameIndex]?.Trim() : null;

            if (string.IsNullOrWhiteSpace(snappShopName))
            {
                outputLines.Add(line);
                continue;
            }

            totalRows++;

            // Check if Zitro link is already filled
            var existingLink = fields.Count > zitroLinkIndex ? fields[zitroLinkIndex]?.Trim() : null;
            if (!string.IsNullOrWhiteSpace(existingLink) &&
                (existingLink.StartsWith("http://") || existingLink.StartsWith("https://")))
            {
                skippedCount++;
                outputLines.Add(line);
                continue;
            }

            // Try to match
            var matchResult = MatchProductZitro(snappShopName, index, minConfidence);

            // Ensure fields list is long enough
            while (fields.Count <= Math.Max(zitroLinkIndex, zitroColorIndex))
            {
                fields.Add("");
            }

            if (matchResult != null)
            {
                // Fill the link and mark with byBot
                fields[zitroLinkIndex] = matchResult.Url;
                fields[zitroColorIndex] = "byBot";
                filledCount++;

                Log.Debug("Matched row {Row}: {Name} -> {Url} (Score: {Score})",
                    i, snappShopName, matchResult.Url, matchResult.Score);
            }
            else
            {
                noMatchCount++;
            }

            outputLines.Add(ToCsvLine(fields));

            if (totalRows % 500 == 0)
            {
                Log.Information("Progress: {Total} rows, {Filled} filled, {NoMatch} no match, {Skipped} skipped",
                    totalRows, filledCount, noMatchCount, skippedCount);
            }
        }

        // Write output
        var outputPath = Path.Combine(
            Path.GetDirectoryName(inputCsvPath) ?? ".",
            Path.GetFileNameWithoutExtension(inputCsvPath) + "_zitro_filled.csv");

        await File.WriteAllLinesAsync(outputPath, outputLines, System.Text.Encoding.UTF8);

        Console.WriteLine();
        Console.WriteLine("=== Zitro Link Filling Complete ===");
        Console.WriteLine($"Total rows processed: {totalRows}");
        Console.WriteLine($"Links filled: {filledCount}");
        Console.WriteLine($"No match found: {noMatchCount}");
        Console.WriteLine($"Skipped (already filled): {skippedCount}");
        Console.WriteLine($"Output file: {outputPath}");

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Zitro link filling terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static ZitroMatchResult? MatchProductZitro(string snappShopName, ZitroReferenceIndex index, double minConfidence)
{
    // Extract source product info (reuse the same extraction logic)
    var (brand, category, model, modelNormalized, storageGb, ramGb, tokens) = ExtractSourceProductInfo(snappShopName);

    // ============================================
    // HARD REJECT RULE 1: Brand must be known
    // ============================================
    if (string.IsNullOrEmpty(brand))
        return null;

    // ============================================
    // HARD REJECT RULE 2: Category must be known
    // ============================================
    if (string.IsNullOrEmpty(category))
        return null;

    // ============================================
    // Get candidates by Brand + Category
    // ============================================
    var key = $"{brand}|{category}";
    List<ZitroReferenceProduct>? candidates = null;

    if (!index.ByBrandAndCategory.TryGetValue(key, out candidates) || candidates.Count == 0)
    {
        if (!index.ByBrand.TryGetValue(brand, out candidates) || candidates.Count == 0)
            return null;

        candidates = candidates.Where(p =>
            string.Equals(p.Category, category, StringComparison.OrdinalIgnoreCase)).ToList();

        if (candidates.Count == 0)
            return null;
    }

    // ============================================
    // HARD REJECT RULE 3: Model must be extractable and match
    // ============================================
    if (string.IsNullOrEmpty(modelNormalized))
        return null;

    // Score candidates
    ZitroReferenceProduct? bestMatch = null;
    double bestScore = 0;

    foreach (var candidate in candidates)
    {
        if (string.IsNullOrEmpty(candidate.ModelNormalized))
            continue;

        if (!IsModelMatch(modelNormalized, candidate.ModelNormalized))
            continue;

        var score = CalculateMatchScoreZitro(storageGb, ramGb, tokens, candidate);

        if (score > bestScore && score >= minConfidence)
        {
            bestScore = score;
            bestMatch = candidate;
        }
    }

    if (bestMatch != null)
    {
        return new ZitroMatchResult
        {
            Url = bestMatch.Url,
            Score = bestScore,
            ProductId = bestMatch.ProductId,
            ProductSlug = bestMatch.Slug
        };
    }

    return null;
}

static double CalculateMatchScoreZitro(int? storageGb, int? ramGb, List<string> tokens, ZitroReferenceProduct candidate)
{
    var score = 7.0; // Base score (brand + category + model matched)

    if (storageGb.HasValue && candidate.StorageGb.HasValue && storageGb == candidate.StorageGb)
        score += 1.5;

    if (ramGb.HasValue && candidate.RamGb.HasValue && ramGb == candidate.RamGb)
        score += 1.0;

    if (tokens.Count > 0 && candidate.SearchTokens.Count > 0)
    {
        var sourceTokensNorm = tokens
            .Select(t => System.Text.RegularExpressions.Regex.Replace(t.ToLowerInvariant(), @"[^a-z0-9]", ""))
            .Where(t => t.Length >= 2)
            .ToHashSet();

        var candidateTokensNorm = candidate.SearchTokens
            .Select(t => System.Text.RegularExpressions.Regex.Replace(t.ToLowerInvariant(), @"[^a-z0-9]", ""))
            .Where(t => t.Length >= 2)
            .ToHashSet();

        var overlap = sourceTokensNorm.Intersect(candidateTokensNorm).Count();
        var total = Math.Max(sourceTokensNorm.Count, candidateTokensNorm.Count);

        if (total > 0)
            score += (overlap / (double)total) * 0.5;
    }

    return Math.Min(score, 10.0);
}

static async Task<int> RunBuildMobile140SitemapReferenceAsync(CrawlCliOptions cli)
{
    Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Information()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    var sitemapFile = cli.SitemapFile;
    var outputFile = cli.IndexFile ?? "./Data/mobile140_sitemap_reference.json";

    if (string.IsNullOrEmpty(sitemapFile))
    {
        // Default to fixtures path
        sitemapFile = @"D:\Games\V Ware\codex\VWare\Test\VWare.Crawler.Lab\Fixtures\mobile140\sitemap and indexing\all_product_single.txt";
    }

    if (!File.Exists(sitemapFile))
    {
        Console.WriteLine($"Error: Sitemap file not found: {sitemapFile}");
        Console.WriteLine("Use --sitemap-file to specify the path to the Mobile140 products sitemap file.");
        return 1;
    }

    Log.Information("Building Mobile140 sitemap reference index");
    Log.Information("Sitemap file: {SitemapFile}", sitemapFile);
    Log.Information("Output file: {OutputFile}", outputFile);

    try
    {
        var indexer = new Mobile140SitemapReferenceIndexer();
        var index = indexer.IndexFromSitemapFile(sitemapFile);

        // Ensure output directory exists
        var outputDir = Path.GetDirectoryName(outputFile);
        if (!string.IsNullOrEmpty(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }

        await indexer.SaveIndexAsync(index, outputFile);

        Console.WriteLine();
        Console.WriteLine("=== Mobile140 Sitemap Reference Index Complete ===");
        Console.WriteLine($"Total products: {index.TotalProducts}");
        Console.WriteLine($"Brands found: {index.ByBrand.Count}");
        Console.WriteLine($"Categories found: {index.ByCategory.Count}");
        Console.WriteLine($"Models found: {index.ByModel.Count}");
        Console.WriteLine($"Output file: {outputFile}");

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Mobile140 sitemap reference building terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static async Task<int> RunFillMobile140SitemapLinksAsync(CrawlCliOptions cli)
{
    Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Information()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    var inputCsvPath = cli.InputCsvPath ?? cli.ResultCsvPath;
    var indexFile = cli.IndexFile ?? "./Data/mobile140_sitemap_reference.json";
    var minConfidence = cli.MinConfidence;

    if (string.IsNullOrWhiteSpace(inputCsvPath))
    {
        Console.WriteLine("Error: --input-csv is required for filling Mobile140 sitemap links.");
        Console.WriteLine("Example: dotnet run -- --fill-mobile140-sitemap-links --input-csv \"D:\\Data\\link_matcher_input_temp.csv\"");
        return 1;
    }

    if (!File.Exists(inputCsvPath))
    {
        Console.WriteLine($"Error: Input CSV file not found: {inputCsvPath}");
        return 1;
    }

    if (!File.Exists(indexFile))
    {
        Console.WriteLine($"Error: Mobile140 sitemap reference index not found: {indexFile}");
        Console.WriteLine("Run --build-mobile140-sitemap-ref first to build the reference index.");
        return 1;
    }

    Log.Information("Filling Mobile140 sitemap links in CSV");
    Log.Information("Input CSV: {InputCsv}", inputCsvPath);
    Log.Information("Reference index: {IndexFile}", indexFile);
    Log.Information("Min confidence: {MinConfidence}", minConfidence);

    try
    {
        // Load index
        var indexer = new Mobile140SitemapReferenceIndexer();
        var index = await indexer.LoadIndexAsync(indexFile);

        if (index == null || index.TotalProducts == 0)
        {
            Console.WriteLine("Error: Failed to load Mobile140 sitemap reference index or index is empty.");
            return 1;
        }

        Log.Information("Loaded {Count} products from reference index", index.TotalProducts);

        // Read CSV
        var lines = await File.ReadAllLinesAsync(inputCsvPath, System.Text.Encoding.UTF8);
        if (lines.Length == 0)
        {
            Console.WriteLine("Error: Input CSV is empty.");
            return 1;
        }

        var header = lines[0];
        var columns = ParseCsvLine(header);

        // Find column indices - Mobile140 Links column
        var snappShopNameIndex = FindColumnIndex(columns, "Snappshop Name", "SnappShop Name", "8-Snappshop Name");
        var mobile140LinkIndex = FindColumnIndex(columns, "Mobile140 Link", "Mobile140 Links", "mobile140.com Link");
        var mobile140ColorIndex = FindColumnIndex(columns, "Mobile140 Color", "mobile140.com Color");

        if (snappShopNameIndex < 0)
        {
            Console.WriteLine("Error: Could not find SnappShop Name column in CSV.");
            return 1;
        }

        if (mobile140LinkIndex < 0)
        {
            // Try to use index 16 as fallback (typical position)
            mobile140LinkIndex = 16;
            Log.Warning("Could not find Mobile140 Link column header, using index {Index}", mobile140LinkIndex);
        }

        if (mobile140ColorIndex < 0)
        {
            // Try to use index 17 as fallback
            mobile140ColorIndex = 17;
            Log.Warning("Could not find Mobile140 Color column header, using index {Index}", mobile140ColorIndex);
        }

        Log.Information("Column indices - SnappShopName: {NameIdx}, Mobile140Link: {LinkIdx}, Mobile140Color: {ColorIdx}",
            snappShopNameIndex, mobile140LinkIndex, mobile140ColorIndex);

        // Process rows
        var outputLines = new List<string> { header };
        var totalRows = 0;
        var filledCount = 0;
        var noMatchCount = 0;
        var skippedCount = 0;

        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line))
            {
                outputLines.Add(line);
                continue;
            }

            var fields = ParseCsvLine(line);

            // Get SnappShop name
            var snappShopName = fields.Count > snappShopNameIndex ? fields[snappShopNameIndex]?.Trim() : null;

            if (string.IsNullOrWhiteSpace(snappShopName))
            {
                outputLines.Add(line);
                continue;
            }

            totalRows++;

            // Check if Mobile140 link is already filled
            var existingLink = fields.Count > mobile140LinkIndex ? fields[mobile140LinkIndex]?.Trim() : null;
            if (!string.IsNullOrWhiteSpace(existingLink) &&
                (existingLink.StartsWith("http://") || existingLink.StartsWith("https://")))
            {
                skippedCount++;
                outputLines.Add(line);
                continue;
            }

            // Try to match
            var matchResult = MatchProductMobile140Sitemap(snappShopName, index, minConfidence);

            // Ensure fields list is long enough
            while (fields.Count <= Math.Max(mobile140LinkIndex, mobile140ColorIndex))
            {
                fields.Add("");
            }

            if (matchResult != null)
            {
                // Fill the link and mark with byBot
                fields[mobile140LinkIndex] = matchResult.Url;
                fields[mobile140ColorIndex] = "byBot";
                filledCount++;

                Log.Debug("Matched row {Row}: {Name} -> {Url} (Score: {Score})",
                    i, snappShopName, matchResult.Url, matchResult.Score);
            }
            else
            {
                noMatchCount++;
            }

            outputLines.Add(ToCsvLine(fields));

            if (totalRows % 500 == 0)
            {
                Log.Information("Progress: {Total} rows, {Filled} filled, {NoMatch} no match, {Skipped} skipped",
                    totalRows, filledCount, noMatchCount, skippedCount);
            }
        }

        // Write output
        var outputPath = Path.Combine(
            Path.GetDirectoryName(inputCsvPath) ?? ".",
            Path.GetFileNameWithoutExtension(inputCsvPath) + "_mobile140_sitemap_filled.csv");

        await File.WriteAllLinesAsync(outputPath, outputLines, System.Text.Encoding.UTF8);

        Console.WriteLine();
        Console.WriteLine("=== Mobile140 Sitemap Link Filling Complete ===");
        Console.WriteLine($"Total rows processed: {totalRows}");
        Console.WriteLine($"Links filled: {filledCount}");
        Console.WriteLine($"No match found: {noMatchCount}");
        Console.WriteLine($"Skipped (already filled): {skippedCount}");
        Console.WriteLine($"Output file: {outputPath}");

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Mobile140 sitemap link filling terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static Mobile140SitemapMatchResult? MatchProductMobile140Sitemap(string snappShopName, Mobile140SitemapReferenceIndex index, double minConfidence)
{
    // Extract source product info (reuse the same extraction logic)
    var (brand, category, model, modelNormalized, storageGb, ramGb, tokens) = ExtractSourceProductInfo(snappShopName);

    // ============================================
    // HARD REJECT RULE 1: Brand must be known
    // ============================================
    if (string.IsNullOrEmpty(brand))
        return null;

    // ============================================
    // HARD REJECT RULE 2: Category must be known
    // ============================================
    if (string.IsNullOrEmpty(category))
        return null;

    // ============================================
    // Get candidates by Brand + Category
    // ============================================
    var key = $"{brand}|{category}";
    List<Mobile140SitemapReferenceProduct>? candidates = null;

    if (!index.ByBrandAndCategory.TryGetValue(key, out candidates) || candidates.Count == 0)
    {
        if (!index.ByBrand.TryGetValue(brand, out candidates) || candidates.Count == 0)
            return null;

        candidates = candidates.Where(p =>
            string.Equals(p.Category, category, StringComparison.OrdinalIgnoreCase)).ToList();

        if (candidates.Count == 0)
            return null;
    }

    // ============================================
    // HARD REJECT RULE 3: Model must be extractable and match
    // ============================================
    if (string.IsNullOrEmpty(modelNormalized))
        return null;

    // Score candidates
    Mobile140SitemapReferenceProduct? bestMatch = null;
    double bestScore = 0;

    foreach (var candidate in candidates)
    {
        if (string.IsNullOrEmpty(candidate.ModelNormalized))
            continue;

        if (!IsModelMatch(modelNormalized, candidate.ModelNormalized))
            continue;

        var score = CalculateMatchScoreMobile140Sitemap(storageGb, ramGb, tokens, candidate);

        if (score > bestScore && score >= minConfidence)
        {
            bestScore = score;
            bestMatch = candidate;
        }
    }

    if (bestMatch != null)
    {
        return new Mobile140SitemapMatchResult
        {
            Url = bestMatch.Url,
            Score = bestScore,
            ProductSlug = bestMatch.Slug
        };
    }

    return null;
}

static double CalculateMatchScoreMobile140Sitemap(int? storageGb, int? ramGb, List<string> tokens, Mobile140SitemapReferenceProduct candidate)
{
    var score = 7.0; // Base score (brand + category + model matched)

    if (storageGb.HasValue && candidate.StorageGb.HasValue && storageGb == candidate.StorageGb)
        score += 1.5;

    if (ramGb.HasValue && candidate.RamGb.HasValue && ramGb == candidate.RamGb)
        score += 1.0;

    if (tokens.Count > 0 && candidate.SearchTokens.Count > 0)
    {
        var sourceTokensNorm = tokens
            .Select(t => System.Text.RegularExpressions.Regex.Replace(t.ToLowerInvariant(), @"[^a-z0-9]", ""))
            .Where(t => t.Length >= 2)
            .ToHashSet();

        var candidateTokensNorm = candidate.SearchTokens
            .Select(t => System.Text.RegularExpressions.Regex.Replace(t.ToLowerInvariant(), @"[^a-z0-9]", ""))
            .Where(t => t.Length >= 2)
            .ToHashSet();

        var overlap = sourceTokensNorm.Intersect(candidateTokensNorm).Count();
        var total = Math.Max(sourceTokensNorm.Count, candidateTokensNorm.Count);

        if (total > 0 && overlap > 2)
        {
            score += Math.Min((double)overlap / total * 1.5, 1.5);
        }
    }

    return Math.Min(score, 10.0);
}

static async Task<int> RunBuildSupplierReferenceAsync(CrawlCliOptions cli, Shop shop)
{
    Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Information()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    var sitemapFile = cli.SitemapFile;
    var sitemapFiles = cli.SitemapFiles;
    var outputFile = cli.IndexFile ?? $"./Data/{shop.ToString().ToLowerInvariant()}_reference.json";

    // Validate: at least one source required
    if (string.IsNullOrWhiteSpace(sitemapFile) && string.IsNullOrWhiteSpace(sitemapFiles))
    {
        Console.WriteLine($"Error: --sitemap-file or --sitemap-files is required for building {shop} reference.");
        Console.WriteLine($"Example: dotnet run -- --build-{shop.ToString().ToLowerInvariant()}-ref --sitemap-file \"path/to/sitemap.txt\"");
        Console.WriteLine($"Or: dotnet run -- --build-{shop.ToString().ToLowerInvariant()}-ref --sitemap-files \"file1.txt,file2.txt\"");
        return 1;
    }

    Log.Information("Building {Shop} reference index from sitemap", shop);
    Log.Information("Output file: {OutputFile}", outputFile);

    try
    {
        var indexer = new VWare.Crawler.Service.Core.AI.Indexing.MultiSupplierReferenceIndexer();
        VWare.Crawler.Service.Core.AI.Indexing.MultiSupplierIndex index;

        if (!string.IsNullOrWhiteSpace(sitemapFiles))
        {
            // Multiple files mode
            var files = sitemapFiles.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(f => f.Trim())
                .Where(f => !string.IsNullOrEmpty(f))
                .ToList();

            var missingFiles = files.Where(f => !File.Exists(f)).ToList();
            if (missingFiles.Any())
            {
                Console.WriteLine($"Error: Missing sitemap files:");
                foreach (var missing in missingFiles)
                    Console.WriteLine($"  - {missing}");
                return 1;
            }

            Log.Information("Using {Count} sitemap files:", files.Count);
            foreach (var file in files)
                Log.Information("  - {File}", file);

            index = indexer.IndexFromSitemapFiles(files, shop);
        }
        else
        {
            // Single file mode (existing behavior)
            if (!File.Exists(sitemapFile))
            {
                Console.WriteLine($"Error: Sitemap file not found: {sitemapFile}");
                return 1;
            }

            Log.Information("Sitemap file: {SitemapFile}", sitemapFile);
            index = indexer.IndexFromSitemapFile(sitemapFile, shop);
        }

        // Ensure output directory exists
        var outputDir = Path.GetDirectoryName(outputFile);
        if (!string.IsNullOrEmpty(outputDir) && !Directory.Exists(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }

        await indexer.SaveIndexAsync(index, outputFile);

        Console.WriteLine();
        Console.WriteLine($"=== {shop} Reference Index Complete ===");
        Console.WriteLine($"Total products: {index.TotalProducts}");
        Console.WriteLine($"Brands found: {index.ByBrand.Count}");
        Console.WriteLine($"Categories found: {index.ByCategory.Count}");
        Console.WriteLine($"Models found: {index.ByModel.Count}");
        Console.WriteLine($"Output file: {outputFile}");

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "{Shop} reference building terminated unexpectedly.", shop);
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static async Task<int> RunFillSupplierLinksAsync(CrawlCliOptions cli, Shop shop)
{
    Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Information()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    var inputCsvPath = cli.InputCsvPath ?? cli.ResultCsvPath;
    var indexFile = cli.IndexFile ?? $"./Data/{shop.ToString().ToLowerInvariant()}_reference.json";
    var minConfidence = cli.MinConfidence;

    if (string.IsNullOrWhiteSpace(inputCsvPath))
    {
        Console.WriteLine($"Error: --input-csv is required for filling {shop} links.");
        Console.WriteLine($"Example: dotnet run -- --fill-{shop.ToString().ToLowerInvariant()}-links --input-csv \"path/to/data.csv\"");
        return 1;
    }

    if (!File.Exists(inputCsvPath))
    {
        Console.WriteLine($"Error: Input CSV file not found: {inputCsvPath}");
        return 1;
    }

    if (!File.Exists(indexFile))
    {
        Console.WriteLine($"Error: {shop} reference index not found: {indexFile}");
        Console.WriteLine($"Run --build-{shop.ToString().ToLowerInvariant()}-ref first to build the reference index.");
        return 1;
    }

    Log.Information("Filling {Shop} links in CSV", shop);
    Log.Information("Input CSV: {InputCsv}", inputCsvPath);
    Log.Information("Reference index: {IndexFile}", indexFile);
    Log.Information("Min confidence: {MinConfidence}", minConfidence);

    try
    {
        // Load index
        var indexer = new VWare.Crawler.Service.Core.AI.Indexing.MultiSupplierReferenceIndexer();
        var index = await indexer.LoadIndexAsync(indexFile);

        if (index == null || index.TotalProducts == 0)
        {
            Console.WriteLine($"Error: Failed to load {shop} reference index or index is empty.");
            return 1;
        }

        Log.Information("Loaded {Count} products from reference index", index.TotalProducts);

        // Read CSV
        var lines = await File.ReadAllLinesAsync(inputCsvPath, System.Text.Encoding.UTF8);
        if (lines.Length == 0)
        {
            Console.WriteLine("Error: Input CSV is empty.");
            return 1;
        }

        var header = lines[0];
        var columns = ParseCsvLine(header);

        // Find column indices
        var snappShopNameIndex = FindColumnIndex(columns, "Snappshop Name", "SnappShop Name", "8-Snappshop Name");
        var categoryIndex = FindColumnIndex(columns, "Category", "3-Category", "category");
        var (linkIndex, colorIndex) = GetSupplierColumnIndices(shop, columns);

        if (snappShopNameIndex < 0)
        {
            Console.WriteLine("Error: Could not find SnappShop Name column in CSV.");
            return 1;
        }

        if (linkIndex < 0)
        {
            Console.WriteLine($"Error: Could not find {shop} Link column in CSV.");
            return 1;
        }

        Log.Information("Column indices - SnappShopName: {NameIdx}, Category: {CatIdx}, {Shop}Link: {LinkIdx}, {Shop}Color: {ColorIdx}",
            snappShopNameIndex, categoryIndex, shop, linkIndex, shop, colorIndex);

        // Process rows
        var outputLines = new List<string> { header };
        var totalRows = 0;
        var filledCount = 0;
        var noMatchCount = 0;
        var skippedCount = 0;

        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line))
            {
                outputLines.Add(line);
                continue;
            }

            var fields = ParseCsvLine(line);

            var snappShopName = fields.Count > snappShopNameIndex ? fields[snappShopNameIndex]?.Trim() : null;
            var csvCategory = categoryIndex >= 0 && fields.Count > categoryIndex ? fields[categoryIndex]?.Trim() : null;

            if (string.IsNullOrWhiteSpace(snappShopName))
            {
                outputLines.Add(line);
                continue;
            }

            totalRows++;

            // Check if link is already filled
            var existingLink = fields.Count > linkIndex ? fields[linkIndex]?.Trim() : null;
            if (!string.IsNullOrWhiteSpace(existingLink) &&
                (existingLink.StartsWith("http://") || existingLink.StartsWith("https://")))
            {
                skippedCount++;
                outputLines.Add(line);
                continue;
            }

            // Try to match (pass CSV category if available)
            var matchResult = MatchProductSupplier(snappShopName, index, minConfidence, csvCategory);

            // Ensure fields list is long enough
            while (fields.Count <= Math.Max(linkIndex, colorIndex >= 0 ? colorIndex : 0))
            {
                fields.Add("");
            }

            if (matchResult != null)
            {
                fields[linkIndex] = matchResult.Url;
                if (colorIndex >= 0)
                {
                    fields[colorIndex] = "byBot";
                }
                filledCount++;

                Log.Debug("Matched row {Row}: {Name} -> {Url} (Score: {Score})",
                    i, snappShopName, matchResult.Url, matchResult.Score);
            }
            else
            {
                noMatchCount++;
            }

            outputLines.Add(ToCsvLine(fields));

            if (totalRows % 500 == 0)
            {
                Log.Information("Progress: {Total} rows, {Filled} filled, {NoMatch} no match, {Skipped} skipped",
                    totalRows, filledCount, noMatchCount, skippedCount);
            }
        }

        // Write output
        var outputPath = Path.Combine(
            Path.GetDirectoryName(inputCsvPath) ?? ".",
            Path.GetFileNameWithoutExtension(inputCsvPath) + $"_{shop.ToString().ToLowerInvariant()}_filled.csv");

        await File.WriteAllLinesAsync(outputPath, outputLines, System.Text.Encoding.UTF8);

        Console.WriteLine();
        Console.WriteLine($"=== {shop} Link Filling Complete ===");
        Console.WriteLine($"Total rows processed: {totalRows}");
        Console.WriteLine($"Links filled: {filledCount}");
        Console.WriteLine($"No match found: {noMatchCount}");
        Console.WriteLine($"Skipped (already filled): {skippedCount}");
        Console.WriteLine($"Output file: {outputPath}");

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "{Shop} link filling terminated unexpectedly.", shop);
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static (int linkIndex, int colorIndex) GetSupplierColumnIndices(Shop shop, List<string> columns)
{
    return shop switch
    {
        Shop.Kalatik => (
            FindColumnIndex(columns, "kalatik link", "kalatik links", "Kalatik Link"),
            FindColumnIndex(columns, "kalatik color", "Kalatik Color")
        ),
        Shop.Kalamik => (
            FindColumnIndex(columns, "Kalamik Links", "Kalamik Link", "74-Kalamik Links"),
            FindColumnIndex(columns, "Kalamik Color", "75-Kalamik Color")
        ),
        Shop.Lipak => (
            FindColumnIndex(columns, "Lipak Link", "30-Lipak Link"),
            FindColumnIndex(columns, "Lipak Color", "31-Lipak Color")
        ),
        Shop.GooshiOnline => (
            FindColumnIndex(columns, "Gooshi Online Links", "54-Gooshi Online Links"),
            FindColumnIndex(columns, "Gooshi Online Color", "55-Gooshi Online Color")
        ),
        Shop.Farnaa => (
            FindColumnIndex(columns, "Farnaa Link", "34-Farnaa Link", "Farnaa Links"),
            FindColumnIndex(columns, "Farnaa Color", "35-Farnaa Color")
        ),
        Shop.TapsiShop => (
            FindColumnIndex(columns, "TapsiShop Link", "Tapsi Shop Link", "TapsiShop Links"),
            FindColumnIndex(columns, "TapsiShop Color", "Tapsi Shop Color")
        ),
        Shop.Avaneed => (
            FindColumnIndex(columns, "Avaneed Link", "Avaneed Links"),
            FindColumnIndex(columns, "Avaneed Color")
        ),
        Shop.Barsam => (
            FindColumnIndex(columns, "Barsam Link", "Barsam Links", "BarsamGd Link"),
            FindColumnIndex(columns, "Barsam Color", "BarsamGd Color")
        ),
        Shop.GooshiPlaza => (
            FindColumnIndex(columns, "GooshiPlaza Link", "Gooshi Plaza Link", "GooshiPlaza Links"),
            FindColumnIndex(columns, "GooshiPlaza Color", "Gooshi Plaza Color")
        ),
        Shop.GooshiShop => (
            FindColumnIndex(columns, "GooshiShop Link", "Gooshi Shop Link", "GooshiShop Links"),
            FindColumnIndex(columns, "GooshiShop Color", "Gooshi Shop Color")
        ),
        Shop.HamrahSeeb => (
            FindColumnIndex(columns, "HamrahSeeb Link", "Hamrah Seeb Link", "HamrahSeeb Links"),
            FindColumnIndex(columns, "HamrahSeeb Color", "Hamrah Seeb Color")
        ),
        Shop.TechnoLife => (
            FindColumnIndex(columns, "TechnoLife Link", "TechnoLife Links"),
            FindColumnIndex(columns, "TechnoLife Color")
        ),
        _ => (-1, -1)
    };
}

static string? MapPersianCategoryToEnglish(string? persianCategory)
{
    if (string.IsNullOrEmpty(persianCategory))
        return null;

    // Map Persian category names from CSV to English categories
    var categoryMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        // Persian names from CSV
        ["هدفون، هدست و هندزفری"] = "Handsfree",
        ["شارژر موبایل و تبلت"] = "Charger",
        ["پاوربانک (شارژر همراه)"] = "PowerBank",
        ["کابل و تبدیل"] = "Cable",
        ["اسپیکر (بلندگو)"] = "Speaker",
        ["ساعت هوشمند"] = "Smartwatch",
        ["تبلت"] = "Tablet",
        ["موبایل"] = "Mobile",
        ["لپ تاپ"] = "Laptop",
        ["پلی استیشن"] = "Gaming",

        // English names (already in English, pass through)
        ["SmartWatch"] = "Smartwatch",
        ["Mobile"] = "Mobile",
        ["Handsfree"] = "Handsfree",
        ["Tablet"] = "Tablet",
        ["PowerBank"] = "PowerBank",
        ["Speaker"] = "Speaker",
        ["Charger"] = "Charger",
        ["Cable"] = "Cable",
        ["Case"] = "Case",
        ["Laptop"] = "Laptop",
        ["Gaming"] = "Gaming",

        // Other variations
        ["Accessory"] = "Case",
        ["USB هاب"] = "Cable",
        ["لوازم جانبی گجت های پوشیدنی"] = "Case",
        ["پایه، استند و گیمبال"] = "Case",
        ["مبدل"] = "Cable",
        ["کابل صوتی و تصویری"] = "Cable",
        ["سایر لوازم جانبی موبایل و تبلت"] = "Case",
        ["میکروفون"] = "Case",
    };

    if (categoryMap.TryGetValue(persianCategory, out var englishCategory))
        return englishCategory;

    // If not found in map, return original (might already be English)
    return persianCategory;
}

static double GetMinConfidenceForCategory(string? category)
{
    if (string.IsNullOrEmpty(category))
        return 7.0; // Default for unknown categories

    // Lower threshold for accessories - these have less specificity and higher variety
    var accessoryCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Handsfree", "PowerBank", "Speaker", "Charger", "Cable", "Case"
    };

    return accessoryCategories.Contains(category) ? 5.0 : 7.0;
}

static VWare.Crawler.Service.Core.AI.Indexing.MultiSupplierMatchResult? MatchProductSupplier(
    string snappShopName,
    VWare.Crawler.Service.Core.AI.Indexing.MultiSupplierIndex index,
    double minConfidence,
    string? csvCategory = null)
{
    var (brand, extractedCategory, model, modelNormalized, storageGb, ramGb, tokens) = ExtractSourceProductInfo(snappShopName);

    // Use CSV category if provided, otherwise use extracted category
    string? category = null;
    if (!string.IsNullOrEmpty(csvCategory))
    {
        // Map Persian category to English
        category = MapPersianCategoryToEnglish(csvCategory);
    }

    // Fall back to extracted category if CSV category not available or mapped
    if (string.IsNullOrEmpty(category))
    {
        category = extractedCategory;
    }

    // Use category-aware confidence threshold
    // For accessories, use lower threshold (5.0); for others, use CLI-provided threshold
    var effectiveMinConfidence = GetMinConfidenceForCategory(category);
    if (effectiveMinConfidence == 7.0)
    {
        // Not an accessory category, use CLI-provided threshold
        effectiveMinConfidence = minConfidence;
    }

    // Hard reject: Brand must be known
    if (string.IsNullOrEmpty(brand))
        return null;

    // Hard reject: Category must be known
    if (string.IsNullOrEmpty(category))
        return null;

    // Get candidates by Brand + Category
    var key = $"{brand}|{category}";
    List<VWare.Crawler.Service.Core.AI.Indexing.MultiSupplierProduct>? candidates = null;

    if (!index.ByBrandAndCategory.TryGetValue(key, out candidates) || candidates.Count == 0)
    {
        if (!index.ByBrand.TryGetValue(brand, out candidates) || candidates.Count == 0)
            return null;

        candidates = candidates.Where(p =>
            string.Equals(p.Category, category, StringComparison.OrdinalIgnoreCase)).ToList();

        if (candidates.Count == 0)
            return null;
    }

    // Hard reject: Model must be extractable
    if (string.IsNullOrEmpty(modelNormalized))
        return null;

    // Score candidates
    VWare.Crawler.Service.Core.AI.Indexing.MultiSupplierProduct? bestMatch = null;
    double bestScore = 0;

    foreach (var candidate in candidates)
    {
        if (string.IsNullOrEmpty(candidate.ModelNormalized))
            continue;

        // Skip third-party brand products when source is a main brand
        // (e.g., "Zilot AirPods" should not match "Apple AirPods")
        if (candidate.IsThirdPartyBrand)
            continue;

        if (!IsModelMatch(modelNormalized, candidate.ModelNormalized))
            continue;

        var score = CalculateSupplierMatchScore(storageGb, ramGb, tokens, candidate);

        if (score > bestScore && score >= effectiveMinConfidence)
        {
            bestScore = score;
            bestMatch = candidate;
        }
    }

    if (bestMatch != null)
    {
        return new VWare.Crawler.Service.Core.AI.Indexing.MultiSupplierMatchResult
        {
            Url = bestMatch.Url,
            Score = bestScore,
            ProductId = bestMatch.ProductId,
            ProductSlug = bestMatch.Slug
        };
    }

    return null;
}

static double CalculateSupplierMatchScore(
    int? storageGb,
    int? ramGb,
    List<string> tokens,
    VWare.Crawler.Service.Core.AI.Indexing.MultiSupplierProduct candidate)
{
    var score = 7.0; // Base score (brand + category + model matched)

    if (storageGb.HasValue && candidate.StorageGb.HasValue)
    {
        if (storageGb == candidate.StorageGb)
            score += 1.5;
        else
            score -= 2.0; // Storage mismatch penalty
    }

    if (ramGb.HasValue && candidate.RamGb.HasValue)
    {
        if (ramGb == candidate.RamGb)
            score += 1.0;
        else
            score -= 1.5; // RAM mismatch penalty
    }

    if (tokens.Count > 0 && candidate.SearchTokens.Count > 0)
    {
        var sourceTokensNorm = tokens
            .Select(t => System.Text.RegularExpressions.Regex.Replace(t.ToLowerInvariant(), @"[^a-z0-9]", ""))
            .Where(t => t.Length >= 2)
            .ToHashSet();

        var candidateTokensNorm = candidate.SearchTokens
            .Select(t => System.Text.RegularExpressions.Regex.Replace(t.ToLowerInvariant(), @"[^a-z0-9]", ""))
            .Where(t => t.Length >= 2)
            .ToHashSet();

        var overlap = sourceTokensNorm.Intersect(candidateTokensNorm).Count();
        var total = Math.Max(sourceTokensNorm.Count, candidateTokensNorm.Count);

        if (total > 0 && overlap > 2)
        {
            score += Math.Min((double)overlap / total * 1.5, 1.5);
        }
    }

    return Math.Min(score, 10.0);
}

static async Task<int> RunValidateLinkMatcherAsync(CrawlCliOptions cli)
{
    Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Information()
        .WriteTo.Console(restrictedToMinimumLevel: Serilog.Events.LogEventLevel.Warning, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
        .CreateLogger();

    var inputCsvPath = cli.InputCsvPath ?? cli.ResultCsvPath;
    var validateSupplier = cli.ValidateSupplier?.ToLowerInvariant() ?? "all";
    var minConfidence = cli.MinConfidence;

    if (string.IsNullOrWhiteSpace(inputCsvPath))
    {
        Console.WriteLine("Error: --input-csv is required for validating link matcher.");
        Console.WriteLine("Example: dotnet run -- --validate-linkmatcher --input-csv \"path/to/data.csv\" --validate-supplier all");
        return 1;
    }

    if (!File.Exists(inputCsvPath))
    {
        Console.WriteLine($"Error: Input CSV file not found: {inputCsvPath}");
        return 1;
    }

    Log.Information("Validating link matcher against manually filled CSV");
    Log.Information("Input CSV: {InputCsv}", inputCsvPath);
    Log.Information("Validate supplier: {Supplier}", validateSupplier);
    Log.Information("Min confidence: {MinConfidence}", minConfidence);

    try
    {
        // Determine which suppliers to validate
        var suppliersToValidate = new List<(Shop shop, string indexPath)>();

        if (validateSupplier == "all" || validateSupplier == "kalatik")
        {
            var indexFile = cli.IndexFile ?? "./Data/kalatik_reference.json";
            if (File.Exists(indexFile))
                suppliersToValidate.Add((Shop.Kalatik, indexFile));
            else
                Log.Warning("Kalatik index not found at {Path}, skipping", indexFile);
        }

        if (validateSupplier == "all" || validateSupplier == "kalamik")
        {
            var indexFile = "./Data/kalamik_reference.json";
            if (File.Exists(indexFile))
                suppliersToValidate.Add((Shop.Kalamik, indexFile));
            else
                Log.Warning("Kalamik index not found at {Path}, skipping", indexFile);
        }

        if (validateSupplier == "all" || validateSupplier == "lipak")
        {
            var indexFile = "./Data/lipak_reference.json";
            if (File.Exists(indexFile))
                suppliersToValidate.Add((Shop.Lipak, indexFile));
            else
                Log.Warning("Lipak index not found at {Path}, skipping", indexFile);
        }

        if (validateSupplier == "all" || validateSupplier == "gooshionline")
        {
            var indexFile = "./Data/gooshionline_reference.json";
            if (File.Exists(indexFile))
                suppliersToValidate.Add((Shop.GooshiOnline, indexFile));
            else
                Log.Warning("GooshiOnline index not found at {Path}, skipping", indexFile);
        }

        if (suppliersToValidate.Count == 0)
        {
            Console.WriteLine("Error: No supplier indexes found. Build reference indexes first.");
            return 1;
        }

        // Read CSV
        var lines = await File.ReadAllLinesAsync(inputCsvPath, System.Text.Encoding.UTF8);
        if (lines.Length == 0)
        {
            Console.WriteLine("Error: Input CSV is empty.");
            return 1;
        }

        var header = lines[0];
        var columns = ParseCsvLine(header);

        var snappShopNameIndex = FindColumnIndex(columns, "Snappshop Name", "SnappShop Name", "8-Snappshop Name");
        var categoryIndex = FindColumnIndex(columns, "Category", "3-Category", "category");

        if (snappShopNameIndex < 0)
        {
            Console.WriteLine("Error: Could not find SnappShop Name column in CSV.");
            return 1;
        }

        // Overall results
        var overallResults = new Dictionary<Shop, ValidationResult>();

        foreach (var (shop, indexPath) in suppliersToValidate)
        {
            Log.Information("Validating {Shop}...", shop);

            var indexer = new VWare.Crawler.Service.Core.AI.Indexing.MultiSupplierReferenceIndexer();
            var index = await indexer.LoadIndexAsync(indexPath);

            if (index == null || index.TotalProducts == 0)
            {
                Log.Warning("Failed to load {Shop} index or index is empty", shop);
                continue;
            }

            Log.Information("Loaded {Count} products from {Shop} reference index", index.TotalProducts, shop);

            var (linkIndex, colorIndex) = GetSupplierColumnIndices(shop, columns);
            if (linkIndex < 0)
            {
                Log.Warning("Could not find {Shop} link column in CSV", shop);
                continue;
            }

            var result = new ValidationResult { Shop = shop };
            var mismatches = new List<(int row, string snappName, string manualUrl, string? matcherUrl, double score)>();

            for (var i = 1; i < lines.Length; i++)
            {
                var line = lines[i];
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var fields = ParseCsvLine(line);
                var snappShopName = fields.Count > snappShopNameIndex ? fields[snappShopNameIndex]?.Trim() : null;
                var csvCategory = categoryIndex >= 0 && fields.Count > categoryIndex ? fields[categoryIndex]?.Trim() : null;

                if (string.IsNullOrWhiteSpace(snappShopName))
                    continue;

                var manualLink = fields.Count > linkIndex ? fields[linkIndex]?.Trim() : null;

                // Skip rows without manual links
                if (string.IsNullOrWhiteSpace(manualLink) ||
                    (!manualLink.StartsWith("http://") && !manualLink.StartsWith("https://")))
                    continue;

                result.TotalWithManualLinks++;

                // Run matcher (pass CSV category if available)
                var matchResult = MatchProductSupplier(snappShopName, index, minConfidence, csvCategory);

                if (matchResult == null)
                {
                    result.MatcherNoMatch++;
                    mismatches.Add((i + 1, snappShopName, manualLink, null, 0));
                    continue;
                }

                // Compare URLs (normalize for comparison)
                var normalizedManual = NormalizeUrlForComparison(manualLink);
                var normalizedMatcher = NormalizeUrlForComparison(matchResult.Url);

                if (string.Equals(normalizedManual, normalizedMatcher, StringComparison.OrdinalIgnoreCase))
                {
                    result.ExactMatches++;
                }
                else
                {
                    // Check if they point to the same product (different URL variations)
                    var manualProductId = ExtractProductIdFromUrl(manualLink, shop);
                    var matcherProductId = ExtractProductIdFromUrl(matchResult.Url, shop);

                    if (!string.IsNullOrEmpty(manualProductId) && !string.IsNullOrEmpty(matcherProductId) &&
                        string.Equals(manualProductId, matcherProductId, StringComparison.OrdinalIgnoreCase))
                    {
                        result.SameProductDifferentUrl++;
                    }
                    else
                    {
                        result.Mismatches++;
                        mismatches.Add((i + 1, snappShopName, manualLink, matchResult.Url, matchResult.Score));
                    }
                }
            }

            overallResults[shop] = result;

            // Print mismatches for this supplier (first 10)
            if (mismatches.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine($"=== {shop} Mismatches (showing first 10 of {mismatches.Count}) ===");
                foreach (var mismatch in mismatches.Take(10))
                {
                    Console.WriteLine($"Row {mismatch.row}: {mismatch.snappName}");
                    Console.WriteLine($"  Manual: {mismatch.manualUrl}");
                    Console.WriteLine($"  Matcher: {mismatch.matcherUrl ?? "(no match)"} (Score: {mismatch.score:F1})");
                }
            }
        }

        // Print summary
        Console.WriteLine();
        Console.WriteLine("========================================");
        Console.WriteLine("       LINK MATCHER VALIDATION SUMMARY");
        Console.WriteLine("========================================");

        foreach (var (shop, result) in overallResults)
        {
            var accuracy = result.TotalWithManualLinks > 0
                ? (double)(result.ExactMatches + result.SameProductDifferentUrl) / result.TotalWithManualLinks * 100
                : 0;

            Console.WriteLine();
            Console.WriteLine($"--- {shop} ---");
            Console.WriteLine($"Total rows with manual links: {result.TotalWithManualLinks}");
            Console.WriteLine($"Exact matches:               {result.ExactMatches}");
            Console.WriteLine($"Same product (URL variant):  {result.SameProductDifferentUrl}");
            Console.WriteLine($"Mismatches:                  {result.Mismatches}");
            Console.WriteLine($"Matcher no match:            {result.MatcherNoMatch}");
            Console.WriteLine($"Accuracy:                    {accuracy:F1}%");
        }

        Console.WriteLine();
        Console.WriteLine("========================================");

        return 0;
    }
    catch (Exception ex)
    {
        Log.Fatal(ex, "Link matcher validation terminated unexpectedly.");
        return 1;
    }
    finally
    {
        Log.CloseAndFlush();
    }
}

static string NormalizeUrlForComparison(string url)
{
    if (string.IsNullOrEmpty(url))
        return "";

    // Remove trailing slashes
    url = url.TrimEnd('/');

    // Remove protocol
    url = System.Text.RegularExpressions.Regex.Replace(url, @"^https?://", "");

    // Remove www.
    url = System.Text.RegularExpressions.Regex.Replace(url, @"^www\.", "");

    // URL decode
    try
    {
        url = Uri.UnescapeDataString(url);
    }
    catch { }

    // Remove common suffix variations (for URL comparison)
    url = System.Text.RegularExpressions.Regex.Replace(url, @"-stock$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    url = System.Text.RegularExpressions.Regex.Replace(url, @"-موجود$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    url = System.Text.RegularExpressions.Regex.Replace(url, @"-available$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    return url.ToLowerInvariant();
}

static string? ExtractProductIdFromUrl(string url, Shop shop)
{
    if (string.IsNullOrEmpty(url))
        return null;

    try
    {
        var uri = new Uri(url);
        var path = uri.AbsolutePath.TrimEnd('/');

        return shop switch
        {
            // Kalatik: /product/38682/...
            Shop.Kalatik => System.Text.RegularExpressions.Regex.Match(path, @"/product/(\d+)/").Groups[1].Value,

            // Kalamik: /fa/product/slug - normalize the slug
            Shop.Kalamik => NormalizeProductSlugForComparison(path.Split('/').LastOrDefault()),

            // Lipak: Handles both /categories/.../lp-{slug}/ and /product/{slug}/
            Shop.Lipak => ExtractLipakSlug(path),

            // GooshiOnline: /slug or /product-id - normalize for comparison
            Shop.GooshiOnline => NormalizeProductSlugForComparison(path.TrimStart('/')),

            // Farnaa: /product/{id}/{category}/{slug} - extract product ID
            Shop.Farnaa => System.Text.RegularExpressions.Regex.Match(path, @"/product/(\d+)/").Groups[1].Value,

            // TapsiShop: /product/{id}/{slug} - extract product ID
            Shop.TapsiShop => System.Text.RegularExpressions.Regex.Match(path, @"/product/(\d+)/").Groups[1].Value,

            // Avaneed: /product/{slug} - normalize the slug
            Shop.Avaneed => NormalizeProductSlugForComparison(path.Split('/').LastOrDefault()),

            // Barsam: /product/{slug} - normalize the slug
            Shop.Barsam => NormalizeProductSlugForComparison(path.Split('/').LastOrDefault()),

            // GooshiPlaza: /product/{slug} - normalize the slug
            Shop.GooshiPlaza => NormalizeProductSlugForComparison(path.Split('/').LastOrDefault()),

            // GooshiShop: /gsp-{id}/{slug} - extract product ID
            Shop.GooshiShop => System.Text.RegularExpressions.Regex.Match(path, @"/gsp-(\d+)/").Groups[1].Value,

            // HamrahSeeb: /product/{slug} - normalize the slug
            Shop.HamrahSeeb => NormalizeProductSlugForComparison(path.Split('/').LastOrDefault()),

            // TechnoLife: /product-{id}/{slug} - extract product ID
            Shop.TechnoLife => System.Text.RegularExpressions.Regex.Match(path, @"/product-(\d+)/").Groups[1].Value,

            _ => null
        };
    }
    catch
    {
        return null;
    }
}

static string? ExtractLipakSlug(string path)
{
    string? slug = null;

    // Pattern 1: /categories/.../lp-{slug}/
    var categoryMatch = System.Text.RegularExpressions.Regex.Match(path, @"/lp-([^/]+)/?$");
    if (categoryMatch.Success)
    {
        slug = categoryMatch.Groups[1].Value;
    }
    else
    {
        // Pattern 2: /product/{slug}/
        var productMatch = System.Text.RegularExpressions.Regex.Match(path, @"/product/([^/]+)/?$");
        if (productMatch.Success)
        {
            slug = productMatch.Groups[1].Value;
        }
        else
        {
            // Fallback: return last path segment
            var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            slug = segments.LastOrDefault();
        }
    }

    // Normalize the slug for comparison
    return NormalizeProductSlugForComparison(slug);
}

/// <summary>
/// Normalizes a product slug for comparison by removing common variant suffixes
/// (region, year, stock status) and prefixes.
/// </summary>
static string? NormalizeProductSlugForComparison(string? slug)
{
    if (string.IsNullOrEmpty(slug))
        return slug;

    var normalized = slug.ToLowerInvariant();

    // Remove common prefixes
    var prefixesToRemove = new[] { "mobile-", "laptop-", "tablet-", "lp-" };
    foreach (var prefix in prefixesToRemove)
    {
        if (normalized.StartsWith(prefix))
        {
            normalized = normalized.Substring(prefix.Length);
            break;
        }
    }

    // Remove region/origin suffixes
    normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"-vietnam$", "");
    normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"-india$", "");
    normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"-china$", "");
    normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"-global$", "");
    normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"-eu$", "");

    // Remove year suffixes (e.g., -2022, -2023, -2024, -2025)
    normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"-20\d{2}$", "");

    // Remove stock/availability suffixes
    normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"-stock$", "");
    normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"-موجود$", "");
    normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"-available$", "");

    // Remove trailing numbers that might be variant identifiers (but keep model numbers)
    // Only remove if preceded by a dash and the number is short (1-2 digits)
    normalized = System.Text.RegularExpressions.Regex.Replace(normalized, @"-\d{1,2}$", "");

    return normalized;
}

class ValidationResult
{
    public Shop Shop { get; set; }
    public int TotalWithManualLinks { get; set; }
    public int ExactMatches { get; set; }
    public int SameProductDifferentUrl { get; set; }
    public int Mismatches { get; set; }
    public int MatcherNoMatch { get; set; }
}

class NineteenKalaMatchResult
{
    public string Url { get; set; } = "";
    public double Score { get; set; }
    public string ProductSlug { get; set; } = "";
}

class ZitroMatchResult
{
    public string Url { get; set; } = "";
    public double Score { get; set; }
    public string ProductId { get; set; } = "";
    public string ProductSlug { get; set; } = "";
}

class Mobile140SitemapMatchResult
{
    public string Url { get; set; } = "";
    public double Score { get; set; }
    public string ProductSlug { get; set; } = "";
}
