using System;
using System.Collections.Generic;
using System.IO;
using Application.Persistence;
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
using VWare.Crawler.Service.Exporters;
using VWare.Crawler.Service.Infrastructure;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Normalization;
using VWare.Crawler.Service.Orchestration;
using VWare.Crawler.Service.Parsers;
using VWare.Crawler.Service.Persistence;
using VWare.Crawler.Service.Providers;

var cli = CrawlCliOptions.Parse(args);
if (cli.ShowHelp)
{
    PrintUsage();
    return 0;
}

var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
var configuration = BuildConfiguration(environment, cli);
var defaultConnectionString = configuration.GetConnectionString("DefaultConnection");
var activeDatabaseName = ExtractDatabaseName(defaultConnectionString);

var settings = configuration.GetSection("CrawlerService").Get<CrawlerServiceSettings>() ?? new CrawlerServiceSettings();
ApplyCliOverrides(settings, cli);

var source = string.Equals(settings.Source, "fixtures", StringComparison.OrdinalIgnoreCase)
    ? VWare.Crawler.Service.Domain.CrawlSource.Fixtures
    : VWare.Crawler.Service.Domain.CrawlSource.Live;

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

VWare.Crawler.Service.Domain.CrawlRequest? crawlRequest = null;
VWare.Crawler.Service.Domain.RobotSheetRunRequest? robotRequest = null;

if (source == VWare.Crawler.Service.Domain.CrawlSource.Fixtures)
{
    if (!shopFilter.HasValue)
    {
        Console.WriteLine("Missing --shop argument for Fixtures mode.");
        PrintUsage();
        return 1;
    }

    crawlRequest = new VWare.Crawler.Service.Domain.CrawlRequest
    {
        Shop = shopFilter.Value,
        Source = source,
        Max = settings.Max ?? 50,
        Variants = settings.Variants,
        UseDb = settings.UseDb,
        OutputPath = settings.OutputPath,
        FixturesPath = settings.FixturesPath,
        ConnectionString = defaultConnectionString,
        RunKey = null
    };
}
else
{
    robotRequest = new VWare.Crawler.Service.Domain.RobotSheetRunRequest
    {
        ShopFilter = shopFilter,
        MaxRows = settings.Max,
        UseDb = settings.UseDb,
        OutputPath = settings.OutputPath,
        RunKey = null
    };
}

Log.Logger = new LoggerConfiguration()
    .ReadFrom.Configuration(configuration)
    .Enrich.FromLogContext()
    .CreateLogger();

Log.Information("VWare.Crawler.Service connecting to database {Database}", activeDatabaseName ?? "unknown");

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
        .ConfigureServices(services =>
        {
            services.AddSingleton(settings);
            services.Configure<SettingsModel>(configuration.GetSection("Settings"));
            services.AddSingleton<GoogleSheetsHelper>();
            services.AddSingleton<GoogleSheetClient>();
            services.AddSingleton<GoogleSheetRobotDataModelReader>();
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
            services.AddSingleton<CrawlerOrchestrator>();
            services.Configure<CrawlersQaOptions>(configuration.GetSection("CrawlersQA"));
            services.AddSingleton<ICrawlerQaExporter>(sp =>
            {
                var options = sp.GetRequiredService<IOptions<CrawlersQaOptions>>().Value;
                if (!options.Enabled)
                {
                    return NullCrawlerQaExporter.Instance;
                }

                return ActivatorUtilities.CreateInstance<GoogleSheetsCrawlerQaExporter>(sp);
            });

            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(configuration.GetConnectionString("DefaultConnection")));

            services.AddScoped<ICrawlRepository, CrawlerRepository>();
            services.AddScoped<ISnappShopWarrantyResolver, SnappShopWarrantyResolver>();

            if (crawlRequest != null)
            {
                services.AddSingleton(crawlRequest);
                services.AddHostedService<CrawlerWorker>();
            }
            else if (robotRequest != null)
            {
                services.AddSingleton(robotRequest);
                services.AddScoped<RobotSheetCrawler>();
                services.AddHostedService<RobotSheetWorker>();
            }
        })
        .Build();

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

static void PrintUsage()
{
    Console.WriteLine("VWare.Crawler.Service usage:");
    Console.WriteLine("  --shop <name>             Shop enum name (required for Fixtures).");
    Console.WriteLine("  --source Fixtures|Live    Crawl source (Live uses Robot sheet).");
    Console.WriteLine("  --fixturesPath <path>     Fixtures root or file path.");
    Console.WriteLine("  --max <N>                 Max pages/rows to crawl.");
    Console.WriteLine("  --output <path>           Output JSONL path.");
    Console.WriteLine("  --variants <value>        Variant mode hint.");
    Console.WriteLine("  --useDb true|false        Enable DB persistence.");
    Console.WriteLine("  --connectionString <cs>   Override DB connection string.");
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
