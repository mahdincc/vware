using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Clients;
using Crawler.Core;
using Crawler.Infrastructure.Policies;
using Crawler.Interfaces;
using Crawler.Providers;
using Crawler.Models.Shops;
using Domains.Enums;
using Domains.Models.Calculator;
using Domains.Models.Crawler;
using Domains.ViewModels;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Serilog;
using VWare.Crawler.Service.Configuration;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Execution;
using VWare.Crawler.Service.Shops;
using VWare.Crawler.Service.Sinks;
using VWare.Crawler.Service.Sources;

return await MainAsync(args);

static async Task<int> MainAsync(string[] args)
{
    ConfigureLogging();
    var cli = LabCliOptions.Parse(args);
    if (cli.ShowHelp)
    {
        PrintUsage();
        return 0;
    }

    var environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
    var configuration = BuildConfiguration(environment);
    Mobile140ApiClientOptions.Default = configuration.GetSection("Mobile140").Get<Mobile140ApiClientOptions>() ?? new Mobile140ApiClientOptions();
    var config = configuration.Get<LabRootConfig>() ?? new LabRootConfig();
    ApplyCliOverrides(config, cli);

    if (string.IsNullOrWhiteSpace(cli.Shop))
    {
        Log.Error("Missing --shop argument.");
        return 1;
    }

    if (!Enum.TryParse(cli.Shop, true, out Shop shop))
    {
        Log.Error("Unsupported shop '{Shop}'.", cli.Shop);
        return 1;
    }

    if (!config.Settings.Calculator.TryGetValue(shop.ToString(), out var profile))
    {
        Log.Error("No calculator profile configured for shop '{Shop}'.", shop);
        return 1;
    }

    var cancellation = new CancellationTokenSource();
    Console.CancelKeyPress += (_, eventArgs) =>
    {
        eventArgs.Cancel = true;
        cancellation.Cancel();
    };

    var outputPath = ResolveOutputPath(cli, config);
    Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

    if (cli.SourceEquals("fixtures"))
    {
        return await RunFixturePipelineAsync(shop, cli, config, outputPath, cancellation.Token);
    }

    var loadResult = await LoadSeedsAsync(shop, cli, config, cancellation.Token);
    if (loadResult.Seeds.Count == 0 && loadResult.Skipped.Count == 0)
    {
        Log.Error("No crawl targets resolved for {Shop}.", shop);
        return 1;
    }

    await using var writer = new LabResultWriter(outputPath, Log.Logger);

    foreach (var skipped in loadResult.Skipped)
    {
        writer.WriteEntry(skipped);
    }

    using var envScope = CreateEnvScope(shop, config, cli);
    var providerInstance = CreateProvider(shop, profile);
    if (providerInstance is null)
    {
        Log.Error("Provider factory missing for shop '{Shop}'.", shop);
        return 1;
    }

    switch (providerInstance)
    {
        case KalamikProvider kalamik:
            ConfigureKalamikProvider(kalamik, config, cli);
            var telemetry = new KalamikLabTelemetryCollector();
            kalamik.TelemetrySink = telemetry;
            var kalamikRunner = new KalamikRunner(kalamik, telemetry, writer, Log.Logger);
            await kalamikRunner.RunAsync(loadResult.Seeds, cancellation.Token);
            var snapshot = KalamikPolicy.Shared.CaptureSnapshot();
            await writer.WriteSummaryAsync(snapshot, Log.Logger);
            break;
        default:
            var genericRunner = new GenericRunner(providerInstance, writer, Log.Logger);
            await genericRunner.RunAsync(loadResult.Seeds, cancellation.Token);
            await writer.WriteSummaryAsync(null, Log.Logger);
            break;
    }

    return 0;
}

static IConfigurationRoot BuildConfiguration(string environment)
{
    return new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json", optional: true, reloadOnChange: false)
        .AddJsonFile($"appsettings.{environment}.json", optional: true, reloadOnChange: false)
        .AddEnvironmentVariables(prefix: "VWARE_LAB_")
        .Build();
}

static void ConfigureLogging()
{
    Log.Logger = new LoggerConfiguration()
        .MinimumLevel.Information()
        .WriteTo.Console()
        .CreateLogger();
}

static void ApplyCliOverrides(LabRootConfig config, LabCliOptions cli)
{
    if (!string.IsNullOrWhiteSpace(cli.SheetName))
    {
        config.Settings.GoogleSheet.Name = cli.SheetName!;
    }

    if (!string.IsNullOrWhiteSpace(cli.SpreadId))
    {
        config.Settings.GoogleSheet.SpreadId = cli.SpreadId!;
    }

    if (!string.IsNullOrWhiteSpace(cli.CredentialsPath))
    {
        config.Settings.CredentialsPath = cli.CredentialsPath!;
    }

    if (!string.IsNullOrWhiteSpace(cli.GoldenPath))
    {
        config.Lab.GoldenPath = cli.GoldenPath!;
    }

    if (cli.CompareShape)
    {
        config.Lab.CompareShape = true;
    }
}

static string ResolveOutputPath(LabCliOptions cli, LabRootConfig config)
{
    if (!string.IsNullOrWhiteSpace(cli.Output))
    {
        return Path.GetFullPath(cli.Output!);
    }

    return Path.GetFullPath(config.Lab.DefaultOutput);
}

static (List<CrawlSeed> Seeds, List<LabLogEntry> Skipped) CreateResult(List<CrawlSeed> seeds, List<LabLogEntry> skipped)
{
    return (seeds, skipped);
}

static async Task<(List<CrawlSeed> Seeds, List<LabLogEntry> Skipped)> LoadSeedsAsync(
    Shop shop,
    LabCliOptions cli,
    LabRootConfig config,
    CancellationToken cancellationToken)
{
    var seeds = new List<CrawlSeed>();
    var skipped = new List<LabLogEntry>();
    var max = cli.Max ?? config.Lab.MaxRows;

    if (cli.SourceEquals("googlesheet"))
    {
        var sheet = config.Settings.GoogleSheet;
        var client = new GoogleSheetClient(config.Settings.CredentialsPath);
        IList<IList<object>> values;
        try
        {
            values = await client.ReadAsync(
                sheet.SpreadId,
                cli.SheetName ?? sheet.Name,
                sheet.ColumnRange,
                cancellationToken);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to read Google Sheet.");
            return CreateResult(seeds, skipped);
        }

        var linkIndex = GetColumnIndex(sheet.ColumnIndex, $"{shop}Link");
        if (linkIndex is null)
        {
            Log.Error("Link column not defined for {Shop}.", shop);
            return CreateResult(seeds, skipped);
        }

        var colorIndex = GetColumnIndex(sheet.ColumnIndex, $"{shop}Color");
        var warrantyIndex = GetColumnIndex(sheet.ColumnIndex, $"{shop}Warranty");
        var startRow = Math.Max(sheet.StartIndex, 1);
        var headerResolution = ResolveHeaderColumns(values, shop);
        var resolvedIndexes = new List<string>();
        ColumnIndexMode? detectedMode = null;

        ColumnIndexMode EnsureIndexMode()
        {
            if (!detectedMode.HasValue)
            {
                detectedMode = DetectColumnIndexMode(values, startRow, linkIndex.Value, shop);
                Log.Information("Detected column index mode for {Shop}: {Mode}", shop, detectedMode.Value);
            }

            return detectedMode.Value;
        }

        int UseConfiguredIndex(int configuredIndex, string columnName)
        {
            var mode = EnsureIndexMode();
            var zeroBased = ApplyColumnIndexMode(configuredIndex, mode);
            resolvedIndexes.Add($"{shop}{columnName}={configuredIndex}(configured)->{zeroBased}(effective zero-based)");
            return zeroBased;
        }

        int UseHeaderIndex(HeaderColumnMatch match, string columnName)
        {
            resolvedIndexes.Add($"{shop}{columnName}=header:{match.OneBasedIndex}('{match.HeaderText}')");
            Log.Information("Resolved {Shop}{Column} by header: column {ColumnIndex} (1-based) header '{Header}' -> {ZeroBased} (zero-based)",
                shop,
                columnName,
                match.OneBasedIndex,
                match.HeaderText,
                match.ZeroBasedIndex);
            return match.ZeroBasedIndex;
        }

        var linkZeroBased = headerResolution.Link is { } linkMatch
            ? UseHeaderIndex(linkMatch, "Link")
            : UseConfiguredIndex(linkIndex.Value, "Link");

        int? colorZeroBased = null;
        if (headerResolution.Color is { } colorMatch)
        {
            colorZeroBased = UseHeaderIndex(colorMatch, "Color");
        }
        else if (colorIndex.HasValue)
        {
            colorZeroBased = UseConfiguredIndex(colorIndex.Value, "Color");
        }

        int? warrantyZeroBased = null;
        if (headerResolution.Warranty is { } warrantyMatch)
        {
            warrantyZeroBased = UseHeaderIndex(warrantyMatch, "Warranty");
        }
        else if (warrantyIndex.HasValue)
        {
            warrantyZeroBased = UseConfiguredIndex(warrantyIndex.Value, "Warranty");
        }

        if (resolvedIndexes.Count > 0)
        {
            Log.Information("Resolved column indexes for {Shop}: {Columns}", shop, string.Join(", ", resolvedIndexes));
        }

        var firstRowChecked = false;
        var firstUrlLogged = false;

        for (var rowIdx = startRow - 1; rowIdx < values.Count && seeds.Count < max; rowIdx++)
        {
            var row = values[rowIdx];
            var sheetRowIndex = rowIdx + 1;
            var cellValue = GetCellValue(row, linkZeroBased);

            if (!firstRowChecked)
            {
                firstRowChecked = true;
                if (LooksLikeHeaderValue(cellValue, shop))
                {
                    Log.Information("Skipping header row {Row} for {Shop} (value='{Value}').", sheetRowIndex, shop, cellValue);
                    continue;
                }
            }

            var url = cellValue?.Trim();
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out _))
            {
                skipped.Add(LabLogEntry.CreateSkipped(shop, sheetRowIndex, url, "invalid-url", "sheet"));
                continue;
            }

            if (!firstUrlLogged)
            {
                firstUrlLogged = true;
                Log.Information("First {Shop} sheet URL resolved at row {Row}: {Url}", shop, sheetRowIndex, url);
            }

            var colorTitle = colorZeroBased.HasValue ? GetCellValue(row, colorZeroBased.Value)?.Trim() : null;
            var warrantyRaw = warrantyZeroBased.HasValue ? GetCellValue(row, warrantyZeroBased.Value)?.Trim() : null;
            var desiredWarrantyMonths = KalamikVariantUtils.ExtractWarrantyMonths(warrantyRaw);

            Log.Debug("Row {Row} resolved for {Shop}: url={Url}, desiredColor='{Color}', desiredWarrantyMonths={Warranty}",
                sheetRowIndex,
                shop,
                url,
                string.IsNullOrWhiteSpace(colorTitle) ? "<none>" : colorTitle,
                desiredWarrantyMonths?.ToString(CultureInfo.InvariantCulture) ?? "<null>");

            seeds.Add(new CrawlSeed
            {
                Shop = shop,
                RowIndex = sheetRowIndex,
                Url = url.Trim(),
                DesiredColorTitle = colorTitle,
                DesiredWarrantyMonths = desiredWarrantyMonths,
                ColorHint = colorTitle,
                WarrantyHint = warrantyRaw,
                Source = "sheet"
            });
        }

        return CreateResult(seeds, skipped);
    }

    if (cli.SourceEquals("urls"))
    {
        var rowIndex = 1;
        foreach (var url in cli.Urls)
        {
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out _))
            {
                skipped.Add(LabLogEntry.CreateSkipped(shop, rowIndex++, url, "invalid-url", "cli"));
                continue;
            }

            seeds.Add(new CrawlSeed
            {
                Shop = shop,
                RowIndex = rowIndex++,
                Url = url.Trim(),
                Source = "cli"
            });

            if (seeds.Count >= max)
            {
                break;
            }
        }

        return CreateResult(seeds, skipped);
    }

    if (cli.SourceEquals("fixtures"))
    {
        var root = cli.FixturePath;
        if (string.IsNullOrWhiteSpace(root))
        {
            root = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Kalamik Pages");
        }

        if (File.Exists(root))
        {
            seeds.Add(CreateFixtureSeed(shop, root, 1));
        }
        else if (Directory.Exists(root))
        {
            var files = Directory.EnumerateFiles(root, "*.*", SearchOption.TopDirectoryOnly)
                .Where(f => f.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase);

            var row = 1;
            foreach (var file in files)
            {
                seeds.Add(CreateFixtureSeed(shop, file, row++));
                if (seeds.Count >= max)
                {
                    break;
                }
            }
        }
        else
        {
            Log.Error("Fixture path '{Path}' not found.", root);
        }

        return CreateResult(seeds, skipped);
    }

    Log.Error("Unsupported source '{Source}'. Use GoogleSheet, Urls, or Fixtures.", cli.Source);
    return CreateResult(seeds, skipped);
}

static CrawlSeed CreateFixtureSeed(Shop shop, string path, int row)
{
    return new CrawlSeed
    {
        Shop = shop,
        RowIndex = row,
        Url = $"fixture://{Path.GetFileName(path)}",
        Source = "fixture",
        FixturePath = Path.GetFullPath(path)
    };
}

static int? GetColumnIndex(GoogleSheetColumnsIndexModel columns, string propertyName)
{
    var property = typeof(GoogleSheetColumnsIndexModel).GetProperty(propertyName);
    if (property == null)
    {
        return null;
    }

    var value = property.GetValue(columns);
    return value is int index ? index : null;
}

static string? GetCellValue(IList<object> row, int index)
{
    return index < row.Count ? row[index]?.ToString() : null;
}

static HeaderColumnResolution ResolveHeaderColumns(IList<IList<object>> values, Shop shop)
{
    if (values.Count == 0)
    {
        return HeaderColumnResolution.Empty;
    }

    var header = values[0];
    return shop switch
    {
        Shop.Kalamik => ResolveKalamikHeaderColumns(header),
        _ => HeaderColumnResolution.Empty
    };
}

static HeaderColumnResolution ResolveKalamikHeaderColumns(IList<object> headerRow)
{
    return new HeaderColumnResolution
    {
        Link = FindHeaderMatch(headerRow, KalamikLinkHeaderMatches),
        Color = FindHeaderMatch(headerRow, KalamikColorHeaderMatches),
        Warranty = FindHeaderMatch(headerRow, KalamikWarrantyHeaderMatches)
    };
}

static HeaderColumnMatch? FindHeaderMatch(IList<object> headerRow, Func<string, bool> predicate)
{
    for (var i = 0; i < headerRow.Count; i++)
    {
        var text = headerRow[i]?.ToString();
        if (string.IsNullOrWhiteSpace(text))
        {
            continue;
        }

        if (predicate(text))
        {
            return new HeaderColumnMatch(i, text.Trim());
        }
    }

    return null;
}

static bool KalamikLinkHeaderMatches(string header)
{
    var normalized = NormalizeHeaderToken(header);
    if (normalized.Contains("kalamiklink") || normalized.Contains("linkkalamik") || normalized.Contains("kalamikurl"))
    {
        return true;
    }

    return ContainsPersianCombo(header, "کالامیک", "لینک");
}

static bool KalamikColorHeaderMatches(string header)
{
    var normalized = NormalizeHeaderToken(header);
    if (normalized.Contains("kalamikcolor") || normalized.Contains("colorkalamik"))
    {
        return true;
    }

    if (header.Contains("Kalamik Color", StringComparison.OrdinalIgnoreCase))
    {
        return true;
    }

    return ContainsPersianCombo(header, "کالامیک", "رنگ");
}

static bool KalamikWarrantyHeaderMatches(string header)
{
    var normalized = NormalizeHeaderToken(header);
    if (normalized.Contains("kalamikwarranty") ||
        normalized.Contains("kalamikguarantee") ||
        normalized.Contains("kalamikgaranti") ||
        normalized.Contains("snappshopguarantee") ||
        normalized.Contains("snappshopgaranti") ||
        normalized.Contains("snappshopwarranty"))
    {
        return true;
    }

    if (header.Contains("Snappshop Guarantee", StringComparison.OrdinalIgnoreCase))
    {
        return true;
    }

    return ContainsPersianCombo(header, "کالامیک", "گارانتی", "ضمانت");
}

static bool ContainsPersianCombo(string header, string required, params string[] optional)
{
    if (string.IsNullOrWhiteSpace(required))
    {
        return false;
    }

    var lower = header.ToLowerInvariant();
    if (!lower.Contains(required))
    {
        return false;
    }

    foreach (var token in optional)
    {
        if (lower.Contains(token))
        {
            return true;
        }
    }

    return false;
}

static string NormalizeHeaderToken(string header)
{
    var lower = header.ToLowerInvariant();
    var chars = new char[lower.Length];
    var length = 0;
    foreach (var ch in lower)
    {
        if (char.IsWhiteSpace(ch) || ch == '-' || ch == '_' || ch == ':' || ch == '/')
        {
            continue;
        }

        chars[length++] = ch;
    }

    return new string(chars, 0, length);
}

static ColumnIndexMode DetectColumnIndexMode(
    IList<IList<object>> values,
    int startRow,
    int configuredIndex,
    Shop shop)
{
    const int detectionWindow = 20;
    var zeroBasedCount = CountValidUrls(values, startRow, configuredIndex, shop, detectionWindow);
    var oneBasedIndex = ToZeroBasedColumnIndex(configuredIndex);
    var oneBasedCount = CountValidUrls(values, startRow, oneBasedIndex, shop, detectionWindow);

    if (oneBasedCount > zeroBasedCount)
    {
        return ColumnIndexMode.OneBased;
    }

    return zeroBasedCount > 0 ? ColumnIndexMode.ZeroBased : ColumnIndexMode.OneBased;
}

static int CountValidUrls(
    IList<IList<object>> values,
    int startRow,
    int columnIndex,
    Shop shop,
    int maxRows)
{
    if (columnIndex < 0)
    {
        return 0;
    }

    var start = Math.Max(startRow - 1, 0);
    var end = Math.Min(values.Count, start + maxRows);
    var count = 0;

    for (var rowIdx = start; rowIdx < end; rowIdx++)
    {
        var row = values[rowIdx];
        var value = GetCellValue(row, columnIndex)?.Trim();
        if (IsValidShopUrl(value, shop))
        {
            count++;
        }
    }

    return count;
}

static bool IsValidShopUrl(string? value, Shop shop)
{
    if (string.IsNullOrWhiteSpace(value))
    {
        return false;
    }

    if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
    {
        return false;
    }

    if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
    {
        return false;
    }

    var expectedHost = GetShopDomain(shop);
    if (string.IsNullOrWhiteSpace(expectedHost))
    {
        return true;
    }

    return uri.Host.Contains(expectedHost, StringComparison.OrdinalIgnoreCase);
}

static string? GetShopDomain(Shop shop)
{
    return shop switch
    {
        Shop.Kalamik => "kalamik.com",
        Shop.Zitro => "zitro.ir",
        _ => null
    };
}

static int ToZeroBasedColumnIndex(int oneBased)
{
    return Math.Max(oneBased - 1, 0);
}

static int ApplyColumnIndexMode(int value, ColumnIndexMode mode)
{
    return mode == ColumnIndexMode.ZeroBased
        ? Math.Max(value, 0)
        : ToZeroBasedColumnIndex(value);
}

static bool LooksLikeHeaderValue(string? value, Shop shop)
{
    if (string.IsNullOrWhiteSpace(value))
    {
        return false;
    }

    var trimmed = value.Trim();
    if (trimmed.StartsWith("http", StringComparison.OrdinalIgnoreCase))
    {
        return false;
    }

    var lower = trimmed.ToLowerInvariant();
    if (lower.Contains("link") || lower.Contains(shop.ToString().ToLowerInvariant()))
    {
        return true;
    }

    return false;
}

static IShopFactory? CreateProvider(Shop shop, LabShopProfile profile)
{
    var options = BuildCrawlerOptions(profile);

    return shop switch
    {
        Shop.Kalamik => new KalamikProvider { IsActive = profile.IsActive, Options = options },
        Shop.Zitro => new ZitroProvider(profile.IsActive, options),
        _ => null
    };
}

static CrawlerOptions BuildCrawlerOptions(LabShopProfile profile)
{
    var method = Enum.TryParse(profile.Method, true, out CrawlerMethod parsed)
        ? parsed
        : CrawlerMethod.HtmlAgilityPack;

    return new CrawlerOptions
    {
        Method = method,
        Delay = profile.TaskDelay,
        RepeatCount = profile.NumberCrawlAttempts,
        ShowChrome = profile.ShowChrome,
        BatchSizeForRunTasks = profile.BatchSizeForRunTasks
    };
}

static void ConfigureKalamikProvider(KalamikProvider provider, LabRootConfig config, LabCliOptions cli)
{
    var overrideConfig = config.Lab.Shops.TryGetValue("Kalamik", out var shopOverrides)
        ? shopOverrides
        : new LabShopOverrides();

    var isGoogleSheet = cli.SourceEquals("googlesheet");
    if (isGoogleSheet)
    {
        Log.Information("GoogleSheet mode: sitemap discovery disabled");
        Log.Information("GoogleSheet mode: list traversal disabled");
    }

    var behavior = new KalamikProviderBehavior
    {
        WarmupUrls = MergeLists(overrideConfig.WarmupUrls, cli.WarmupUrls),
        ListUrls = MergeLists(overrideConfig.ListUrls, cli.ListUrls),
        VariantMode = ResolveVariantMode(cli, overrideConfig),
        VariantDelayMin = ResolveDelay(overrideConfig.VariantDelayMinSeconds, TimeSpan.FromSeconds(2)),
        EnableSitemapDiscovery = !isGoogleSheet,
        EnableListTraversal = !isGoogleSheet,
        VariantDelayMax = ResolveDelay(overrideConfig.VariantDelayMaxSeconds, TimeSpan.FromSeconds(4))
    };

    provider.Behavior = behavior;
}

static KalamikVariantMode ResolveVariantMode(LabCliOptions cli, LabShopOverrides overrides)
{
    var source = cli.VariantMode ?? overrides.VariantMode;
    return string.Equals(source, "all", StringComparison.OrdinalIgnoreCase)
        ? KalamikVariantMode.All
        : KalamikVariantMode.DefaultOnly;
}

static TimeSpan ResolveDelay(double? seconds, TimeSpan fallback)
{
    return seconds.HasValue && seconds.Value > 0
        ? TimeSpan.FromSeconds(seconds.Value)
        : fallback;
}

static IReadOnlyList<string> MergeLists(IReadOnlyList<string> defaults, IReadOnlyList<string> overrides)
{
    if (overrides.Count == 0)
    {
        return defaults;
    }

    return defaults.Concat(overrides).Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).Distinct().ToArray();
}

static IDisposable? CreateEnvScope(Shop shop, LabRootConfig config, LabCliOptions cli)
{
    if (shop != Shop.Kalamik)
    {
        return null;
    }

    if (!config.Lab.Shops.TryGetValue("Kalamik", out var settings) || settings.Policy is null)
    {
        return null;
    }

    var overrides = new Dictionary<string, string?>();
    if (settings.Policy.DelayMinSeconds.HasValue)
    {
        overrides["KALAMIK_DELAY_MIN_SECONDS"] = settings.Policy.DelayMinSeconds.Value.ToString(CultureInfo.InvariantCulture);
    }

    if (settings.Policy.DelayMaxSeconds.HasValue)
    {
        overrides["KALAMIK_DELAY_MAX_SECONDS"] = settings.Policy.DelayMaxSeconds.Value.ToString(CultureInfo.InvariantCulture);
    }

    if (settings.Policy.Tier1Minutes.HasValue)
    {
        overrides["KALAMIK_TIER1_MINUTES"] = settings.Policy.Tier1Minutes.Value.ToString(CultureInfo.InvariantCulture);
    }

    if (settings.Policy.Tier2Minutes.HasValue)
    {
        overrides["KALAMIK_TIER2_MINUTES"] = settings.Policy.Tier2Minutes.Value.ToString(CultureInfo.InvariantCulture);
    }

    if (settings.Policy.Tier3MinHours.HasValue)
    {
        overrides["KALAMIK_TIER3_MIN_HOURS"] = settings.Policy.Tier3MinHours.Value.ToString(CultureInfo.InvariantCulture);
    }

    if (settings.Policy.Tier3MaxHours.HasValue)
    {
        overrides["KALAMIK_TIER3_MAX_HOURS"] = settings.Policy.Tier3MaxHours.Value.ToString(CultureInfo.InvariantCulture);
    }

    return overrides.Count == 0 ? null : new EnvScope(overrides);
}

static async Task<int> RunFixturePipelineAsync(
    Shop shop,
    LabCliOptions cli,
    LabRootConfig config,
    string outputPath,
    CancellationToken cancellationToken)
{
    var settings = BuildFixtureServiceSettings(shop, cli, config, outputPath);
    var runRequest = new CrawlRunRequest
    {
        Source = CrawlSource.Fixtures,
        ShopFilter = shop,
        Max = settings.Max ?? config.Lab.MaxRows,
        Variants = cli.VariantMode,
        UseDb = false,
        OutputPath = outputPath,
        FixturesPath = settings.FixturesPath,
        CorrelationId = Guid.NewGuid().ToString("N"),
        RunId = Guid.NewGuid().ToString("N"),
        Environment = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production",
        IsSmokeRun = false
    };

    if (!config.Settings.Calculator.TryGetValue(shop.ToString(), out var labProfile))
    {
        Log.Error("No calculator profile configured for shop '{Shop}'.", shop);
        return 1;
    }

    var method = ResolveCrawlerMethod(config, shop);
    var options = new CrawlerOptions
    {
        Method = method,
        RepeatCount = ResolveRepeatCount(config, shop),
        Delay = ResolveTaskDelay(config, shop),
        BatchSizeForRunTasks = ResolveBatchSize(config, shop),
        ShowChrome = labProfile.ShowChrome
    };

    var creator = new LabShopCreator(shop)
    {
        IsActive = labProfile.IsActive,
        Options = options
    };

    var profile = new ShopRuntimeProfile
    {
        Shop = shop,
        Options = options,
        Method = method,
        IsActive = labProfile.IsActive,
        Creator = creator
    };

    var targets = FixtureCatalog.LoadTargets(runRequest.FixturesPath ?? string.Empty, shop, runRequest.Max);
    if (targets.Count == 0)
    {
        Log.Warning("No fixtures found.");
        return 1;
    }

    var attempts = targets.Select(target => new CrawlAttempt
    {
        Target = target,
        ShopProfile = profile,
        NormalizedLink = target.Url,
        ShouldCrawl = true,
        UrlHash = CrawlAttempt.ComputeUrlHash(target.Url)
    }).ToList();

    var kalamikProvider = new KalamikProvider();
    var parsers = new IShopPageParser[]
    {
        new KalamikFixtureParser(kalamikProvider),
        new SnappShopFixtureParser(),
        new GooshiOnlineFixtureParser(),
        new Mobile140FixtureParser(),
        new MoboniazFixtureParser()
    };

    var parserRegistry = new ShopParserRegistry(parsers);
    var executor = new FixtureMethodExecutor(new FixtureCrawlProvider(), parserRegistry);
    var executorResolver = new MethodExecutorResolver(new IMethodExecutor[] { executor });
    var throttle = new ShopThrottle(settings.Throttling);
    var shopCrawler = new ShopCrawler(settings, throttle, executorResolver, NullLogger<ShopCrawler>.Instance);
            var kpiEvaluator = new VWare.Crawler.Service.Diagnostics.KpiEvaluator(
                Options.Create(new VWare.Crawler.Service.Configuration.KpiThresholdOptions()),
                NullLogger<VWare.Crawler.Service.Diagnostics.KpiEvaluator>.Instance);

            var resultSink = new CrawlResultSink(
                NullCrawlRepository.Instance,
                new DefaultNormalizer(),
                NullCrawlerQaExporter.Instance,
                kpiEvaluator,
                NullLogger<CrawlResultSink>.Instance);

    var plan = new CrawlPlan
    {
        Request = runRequest,
        Attempts = attempts,
        ResultSink = resultSink
    };

    var crawlResults = new ConcurrentDictionary<(Shop Shop, string Link), CrawlParseResult>();
    await resultSink.BeginRunAsync(plan, cancellationToken);
    var summary = await shopCrawler.CrawlAsync(shop, attempts, plan, crawlResults, resultSink, cancellationToken);
    var summaries = new Dictionary<Shop, CrawlRunSummary> { [shop] = summary };
    await resultSink.EndRunAsync(plan, crawlResults, summaries, cancellationToken);

    var goldenPath = ResolveGoldenPath(cli, config);
    if (!string.IsNullOrWhiteSpace(goldenPath))
    {
        var compareShape = cli.CompareShape || config.Lab.CompareShape;
        return await CompareOrUpdateGoldenAsync(outputPath, goldenPath!, cli.UpdateGolden, compareShape, cancellationToken);
    }

    return 0;
}

static CrawlerServiceSettings BuildFixtureServiceSettings(
    Shop shop,
    LabCliOptions cli,
    LabRootConfig config,
    string outputPath)
{
    var settings = new CrawlerServiceSettings
    {
        Source = "Fixtures",
        FixturesPath = ResolveFixturePath(cli),
        Max = cli.Max ?? config.Lab.MaxRows,
        UseDb = false,
        OutputPath = outputPath,
        Throttling = new VWare.Crawler.Service.Configuration.ThrottleOptions
        {
            MinDelayMs = 0,
            MaxConcurrency = 1
        }
    };
    return settings;
}

static string ResolveFixturePath(LabCliOptions cli)
{
    if (!string.IsNullOrWhiteSpace(cli.FixturePath))
    {
        return cli.FixturePath!;
    }

    return Path.Combine(Directory.GetCurrentDirectory(), "Fixtures");
}

static CrawlerMethod ResolveCrawlerMethod(LabRootConfig config, Shop shop)
{
    if (config.Settings.Calculator.TryGetValue(shop.ToString(), out var profile) &&
        Enum.TryParse(profile.Method, true, out CrawlerMethod method))
    {
        return method;
    }

    return CrawlerMethod.HtmlAgilityPack;
}

static decimal ResolveTaskDelay(LabRootConfig config, Shop shop)
{
    if (config.Settings.Calculator.TryGetValue(shop.ToString(), out var profile))
    {
        return profile.TaskDelay;
    }

    return 0.5m;
}

static int ResolveRepeatCount(LabRootConfig config, Shop shop)
{
    if (config.Settings.Calculator.TryGetValue(shop.ToString(), out var profile))
    {
        return profile.NumberCrawlAttempts;
    }

    return 1;
}

static int ResolveBatchSize(LabRootConfig config, Shop shop)
{
    if (config.Settings.Calculator.TryGetValue(shop.ToString(), out var profile))
    {
        return profile.BatchSizeForRunTasks;
    }

    return 1;
}

static string? ResolveGoldenPath(LabCliOptions cli, LabRootConfig config)
{
    if (!string.IsNullOrWhiteSpace(cli.GoldenPath))
    {
        return Path.GetFullPath(cli.GoldenPath!);
    }

    if (!string.IsNullOrWhiteSpace(config.Lab.GoldenPath))
    {
        return Path.GetFullPath(config.Lab.GoldenPath);
    }

    return null;
}

static async Task<int> CompareOrUpdateGoldenAsync(
    string outputPath,
    string goldenPath,
    bool updateGolden,
    bool compareShape,
    CancellationToken cancellationToken)
{
    if (updateGolden)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(goldenPath)!);
        File.Copy(outputPath, goldenPath, overwrite: true);
        Log.Information("Golden file updated at {Path}", goldenPath);
        return 0;
    }

    if (!File.Exists(goldenPath))
    {
        Log.Error("Golden file not found at {Path}", goldenPath);
        return 2;
    }

    var (actual, actualShapes) = await LoadEntriesAsync(outputPath, cancellationToken);
    var (expected, expectedShapes) = await LoadEntriesAsync(goldenPath, cancellationToken);

    var missing = expected.Keys.Except(actual.Keys).ToList();
    var extra = actual.Keys.Except(expected.Keys).ToList();
    var mismatched = new List<string>();

    foreach (var key in expected.Keys)
    {
        if (!actual.TryGetValue(key, out var actualEntry))
        {
            continue;
        }

        var expectedEntry = expected[key];
        if (expectedEntry.Price != actualEntry.Price ||
            !string.Equals(expectedEntry.Currency, actualEntry.Currency, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(expectedEntry.StockStatus, actualEntry.StockStatus, StringComparison.OrdinalIgnoreCase))
        {
            mismatched.Add(key);
        }
    }

    if (compareShape)
    {
        foreach (var key in expectedShapes.Keys)
        {
            if (!actualShapes.TryGetValue(key, out var actualShape))
            {
                continue;
            }

            var expectedShape = expectedShapes[key];
            if (!string.Equals(expectedShape, actualShape, StringComparison.Ordinal))
            {
                mismatched.Add(key);
            }
        }
    }

    if (missing.Count == 0 && extra.Count == 0 && mismatched.Count == 0)
    {
        Log.Information("Golden comparison succeeded. Entries={Count}", actual.Count);
        return 0;
    }

    Log.Error("Golden comparison failed. Missing={Missing} Extra={Extra} Mismatched={Mismatched}", missing.Count, extra.Count, mismatched.Count);
    return 2;
}

static async Task<(Dictionary<string, CrawlLogEntry> Entries, Dictionary<string, string> Shapes)> LoadEntriesAsync(
    string path,
    CancellationToken cancellationToken)
{
    var entries = new Dictionary<string, CrawlLogEntry>(StringComparer.OrdinalIgnoreCase);
    var shapes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    await foreach (var line in ReadLinesAsync(path, cancellationToken))
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            continue;
        }

        using var doc = JsonDocument.Parse(line);
        if (doc.RootElement.TryGetProperty("type", out var typeProp) &&
            string.Equals(typeProp.GetString(), "summary", StringComparison.OrdinalIgnoreCase))
        {
            continue;
        }

        var entry = JsonSerializer.Deserialize<CrawlLogEntry>(line);
        if (entry == null)
        {
            continue;
        }

        var key = BuildEntryKey(entry);
        entries[key] = entry;

        var shape = string.Join(",", doc.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n));
        shapes[key] = shape;
    }

    return (entries, shapes);
}

static async IAsyncEnumerable<string> ReadLinesAsync(string path, [EnumeratorCancellation] CancellationToken cancellationToken)
{
    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
    using var reader = new StreamReader(stream);
    while (!reader.EndOfStream)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var line = await reader.ReadLineAsync();
        if (line != null)
        {
            yield return line;
        }
    }
}

static string BuildEntryKey(CrawlLogEntry entry)
{
    var variantKey = string.IsNullOrWhiteSpace(entry.VariantKey) ? "default" : entry.VariantKey;
    return $"{entry.Url}|{variantKey}";
}

static void PrintUsage()
{
    Console.WriteLine("VWare Crawler Lab");
    Console.WriteLine("Usage:");
    Console.WriteLine("  dotnet run --configuration Release -- --shop Kalamik --source GoogleSheet --sheet \"Robot - Data Model\" --max 50 --output logs\\kalamik-run.jsonl");
    Console.WriteLine("  dotnet run --configuration Release -- --shop Zitro --source Urls --url https://example.com/product");
    Console.WriteLine();
    Console.WriteLine("Arguments:");
    Console.WriteLine("  --shop <Name>               Required shop key (Kalamik, Zitro, ...).");
    Console.WriteLine("  --source <GoogleSheet|Urls|Fixtures>   Source for crawl targets (default GoogleSheet).");
    Console.WriteLine("  --sheet <Name>              Overrides sheet tab name.");
    Console.WriteLine("  --spread <SpreadId>         Overrides spreadsheet id.");
    Console.WriteLine("  --credentials <Path>        Overrides Google credential path.");
    Console.WriteLine("  --max <N>                   Limit number of rows.");
    Console.WriteLine("  --output <Path>             Output JSONL path.");
    Console.WriteLine("  --url <Url>                 Adds manual URL (repeatable).");
    Console.WriteLine("  --fixture <Path>            Fixture file or folder (Fixtures source).");
    Console.WriteLine("  --golden <Path>             Golden JSONL path for fixture comparison.");
    Console.WriteLine("  --updateGolden              Overwrite golden file from current run.");
    Console.WriteLine("  --compareShape              Compare JSON shape against golden entries.");
    Console.WriteLine("  --variants <default|all>    Controls Kalamik variant fetching.");
    Console.WriteLine("  --warmup <Url>              Adds warm-up URL override.");
    Console.WriteLine("  --list <Url>                Adds listing URL override.");
    Console.WriteLine("  --help                      Show usage.");
}

internal sealed record LabCliOptions
{
    public string? Shop { get; init; }
    public string Source { get; init; } = "GoogleSheet";
    public string? SheetName { get; init; }
    public string? SpreadId { get; init; }
    public string? CredentialsPath { get; init; }
    public int? Max { get; init; }
    public string? Output { get; init; }
    public string? VariantMode { get; init; }
    public string? FixturePath { get; init; }
    public string? GoldenPath { get; init; }
    public bool UpdateGolden { get; init; }
    public bool CompareShape { get; init; }
    public bool ShowHelp { get; init; }
    public List<string> Urls { get; } = new();
    public List<string> WarmupUrls { get; } = new();
    public List<string> ListUrls { get; } = new();

    public bool SourceEquals(string expected) =>
        string.Equals(Source, expected, StringComparison.OrdinalIgnoreCase);

    public static LabCliOptions Parse(string[] args)
    {
        var options = new LabCliOptions();
        var urls = new List<string>();
        var warmups = new List<string>();
        var lists = new List<string>();

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "--shop":
                    options = options with { Shop = ReadNext(args, ref i) };
                    break;
                case "--source":
                    options = options with { Source = ReadNext(args, ref i) ?? "GoogleSheet" };
                    break;
                case "--sheet":
                    options = options with { SheetName = ReadNext(args, ref i) };
                    break;
                case "--spread":
                    options = options with { SpreadId = ReadNext(args, ref i) };
                    break;
                case "--credentials":
                    options = options with { CredentialsPath = ReadNext(args, ref i) };
                    break;
                case "--max":
                    if (int.TryParse(ReadNext(args, ref i), NumberStyles.Integer, CultureInfo.InvariantCulture, out var max))
                    {
                        options = options with { Max = max };
                    }
                    break;
                case "--output":
                    options = options with { Output = ReadNext(args, ref i) };
                    break;
                case "--variants":
                    options = options with { VariantMode = ReadNext(args, ref i) };
                    break;
                case "--fixture":
                    options = options with { FixturePath = ReadNext(args, ref i) };
                    break;
                case "--golden":
                case "--goldenPath":
                    options = options with { GoldenPath = ReadNext(args, ref i) };
                    break;
                case "--updateGolden":
                    options = options with { UpdateGolden = true };
                    break;
                case "--compareShape":
                    options = options with { CompareShape = true };
                    break;
                case "--url":
                    var urlValue = ReadNext(args, ref i);
                    if (!string.IsNullOrWhiteSpace(urlValue))
                    {
                        urls.Add(urlValue!);
                    }
                    break;
                case "--warmup":
                case "--warmup-url":
                    var warmup = ReadNext(args, ref i);
                    if (!string.IsNullOrWhiteSpace(warmup))
                    {
                        warmups.Add(warmup!);
                    }
                    break;
                case "--list":
                case "--list-url":
                    var list = ReadNext(args, ref i);
                    if (!string.IsNullOrWhiteSpace(list))
                    {
                        lists.Add(list!);
                    }
                    break;
                case "--help":
                case "-h":
                    options = options with { ShowHelp = true };
                    break;
                default:
                    Log.Warning("Ignoring unknown argument '{Arg}'.", arg);
                    break;
            }
        }

        options.Urls.AddRange(urls);
        options.WarmupUrls.AddRange(warmups);
        options.ListUrls.AddRange(lists);
        return options;
    }

    private static string? ReadNext(string[] args, ref int index)
    {
        if (index + 1 >= args.Length)
        {
            return null;
        }

        return args[++index];
    }
}

internal sealed class LabRootConfig
{
    public SettingsSection Settings { get; set; } = new();
    public LabSection Lab { get; set; } = new();
}

internal sealed class SettingsSection
{
    public string? CredentialsPath { get; set; }
    public GoogleSheetModel GoogleSheet { get; set; } = null!;
    public Dictionary<string, LabShopProfile> Calculator { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

internal sealed class LabShopProfile
{
    public bool IsActive { get; set; }
    public string Method { get; set; } = "HtmlAgilityPack";
    public bool ShowChrome { get; set; }
    public int NumberCrawlAttempts { get; set; } = 1;
    public decimal TaskDelay { get; set; }
    public int BatchSizeForRunTasks { get; set; } = 1;
}

internal sealed class LabSection
{
    public string DefaultSource { get; set; } = "GoogleSheet";
    public string DefaultOutput { get; set; } = "logs\\lab-run.jsonl";
    public int MaxRows { get; set; } = 50;
    public string? GoldenPath { get; set; }
    public bool CompareShape { get; set; }
    public Dictionary<string, LabShopOverrides> Shops { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

internal sealed class LabShopOverrides
{
    public List<string> WarmupUrls { get; set; } = new();
    public List<string> ListUrls { get; set; } = new();
    public string VariantMode { get; set; } = "DefaultOnly";
    public double? VariantDelayMinSeconds { get; set; }
    public double? VariantDelayMaxSeconds { get; set; }
    public LabPolicyOverrides? Policy { get; set; }
}

internal sealed class LabPolicyOverrides
{
    public double? DelayMinSeconds { get; set; }
    public double? DelayMaxSeconds { get; set; }
    public double? Tier1Minutes { get; set; }
    public double? Tier2Minutes { get; set; }
    public double? Tier3MinHours { get; set; }
    public double? Tier3MaxHours { get; set; }
}

internal sealed class HeaderColumnResolution
{
    public HeaderColumnMatch? Link { get; init; }
    public HeaderColumnMatch? Color { get; init; }
    public HeaderColumnMatch? Warranty { get; init; }

    public static HeaderColumnResolution Empty { get; } = new HeaderColumnResolution();
}

internal sealed record HeaderColumnMatch(int ZeroBasedIndex, string HeaderText)
{
    public int OneBasedIndex => ZeroBasedIndex + 1;
}

internal enum ColumnIndexMode
{
    ZeroBased,
    OneBased
}

internal sealed class CrawlSeed
{
    public required Shop Shop { get; init; }
    public required int RowIndex { get; init; }
    public required string Url { get; init; }
    public string? DesiredColorTitle { get; init; }
    public int? DesiredWarrantyMonths { get; init; }
    public string? ColorHint { get; init; }
    public string? WarrantyHint { get; init; }
    public string Source { get; init; } = "sheet";
    public string? FixturePath { get; init; }
}

internal sealed record LabRunContext(CrawlSeed Seed);

internal sealed record LabTelemetryEvent(CrawlSeed Seed, KalamikTelemetryPacket Packet);

internal sealed class KalamikLabTelemetryCollector : IKalamikTelemetrySink
{
    private readonly List<LabTelemetryEvent> _events = new();
    private LabRunContext? _current;

    public void SetContext(LabRunContext context) => _current = context;

    public void ClearContext() => _current = null;

    public void Publish(KalamikTelemetryPacket packet)
    {
        var context = _current;
        if (context == null)
        {
            return;
        }

        _events.Add(new LabTelemetryEvent(context.Seed, packet));
    }

    public IReadOnlyList<LabTelemetryEvent> Drain()
    {
        var copy = _events.ToList();
        _events.Clear();
        return copy;
    }
}

internal sealed class KalamikRunner
{
    private readonly KalamikProvider _provider;
    private readonly KalamikLabTelemetryCollector _telemetry;
    private readonly LabResultWriter _writer;
    private readonly ILogger _logger;

    public KalamikRunner(
        KalamikProvider provider,
        KalamikLabTelemetryCollector telemetry,
        LabResultWriter writer,
        ILogger logger)
    {
        _provider = provider;
        _telemetry = telemetry;
        _writer = writer;
        _logger = logger;
    }

    public async Task RunAsync(IReadOnlyList<CrawlSeed> seeds, CancellationToken cancellationToken)
    {
        foreach (var seed in seeds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _telemetry.SetContext(new LabRunContext(seed));
            try
            {
                KalamikVariantPreferences? preferences = null;
                if (!string.IsNullOrWhiteSpace(seed.DesiredColorTitle) || seed.DesiredWarrantyMonths.HasValue)
                {
                    preferences = new KalamikVariantPreferences
                    {
                        DesiredColorTitle = seed.DesiredColorTitle,
                        DesiredWarrantyMonths = seed.DesiredWarrantyMonths
                    };
                }

                using var scope = _provider.PushVariantPreferences(preferences);
                await _provider.GetDataAsync(seed.Url);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Kalamik run failed for {Url}", seed.Url);
                var entry = LabLogEntry.CreateError(seed.Shop, seed.RowIndex, seed.Url, seed.Source, ex.Message, seed.ColorHint, seed.WarrantyHint, seed.DesiredWarrantyMonths, seed.FixturePath);
                _writer.WriteEntry(entry);
            }
            finally
            {
                _telemetry.ClearContext();
                var events = _telemetry.Drain();
                foreach (var evt in events)
                {
                    var entry = LabLogEntry.FromTelemetry(evt);
                    _writer.WriteEntry(entry);
                }
            }
        }
    }
}

internal sealed class GenericRunner
{
    private readonly IShopFactory _provider;
    private readonly LabResultWriter _writer;
    private readonly ILogger _logger;

    public GenericRunner(IShopFactory provider, LabResultWriter writer, ILogger logger)
    {
        _provider = provider;
        _writer = writer;
        _logger = logger;
    }

    public async Task RunAsync(IReadOnlyList<CrawlSeed> seeds, CancellationToken cancellationToken)
    {
        foreach (var seed in seeds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var stopwatch = Stopwatch.StartNew();
            try
            {
                var variants = await _provider.GetDataAsync(seed.Url);
                stopwatch.Stop();
                var entry = LabLogEntry.FromGeneric(seed, variants, stopwatch.Elapsed);
                _writer.WriteEntry(entry);
            }
            catch (Exception ex)
            {
                stopwatch.Stop();
                _logger.Error(ex, "Error while running {Shop} on {Url}", _provider.Name, seed.Url);
                var entry = LabLogEntry.CreateError(seed.Shop, seed.RowIndex, seed.Url, seed.Source, ex.Message, seed.ColorHint, seed.WarrantyHint, seed.DesiredWarrantyMonths, seed.FixturePath);
                entry.ElapsedMs = stopwatch.Elapsed.TotalMilliseconds;
                _writer.WriteEntry(entry);
            }
        }
    }
}

internal sealed class LabLogEntry
{
    [JsonPropertyName("shop")]
    public string Shop { get; set; } = string.Empty;

    [JsonPropertyName("rowIndex")]
    public int RowIndex { get; set; }

    [JsonPropertyName("url")]
    public string Url { get; set; } = string.Empty;

    [JsonPropertyName("urlKind")]
    public string UrlKind { get; set; } = "product";

    [JsonPropertyName("outcome")]
    public string Outcome { get; set; } = string.Empty;

    [JsonPropertyName("source")]
    public string Source { get; set; } = string.Empty;

    [JsonPropertyName("price")]
    public decimal? Price { get; set; }

    [JsonPropertyName("available")]
    public bool? Available { get; set; }

    [JsonPropertyName("availability")]
    public string? Availability { get; set; }

    [JsonPropertyName("sku")]
    public string? Sku { get; set; }

    [JsonPropertyName("mpn")]
    public string? Mpn { get; set; }

    [JsonPropertyName("desiredColorTitle")]
    public string? DesiredColorTitle { get; set; }

    [JsonPropertyName("desiredWarrantyMonths")]
    public int? DesiredWarrantyMonths { get; set; }

    [JsonPropertyName("selectedColorTitle")]
    public string? SelectedColorTitle { get; set; }

    [JsonPropertyName("selectedWarranty")]
    public string? SelectedWarranty { get; set; }

    [JsonPropertyName("selectedWarrantyMonths")]
    public int? SelectedWarrantyMonths { get; set; }

    [JsonPropertyName("colorHint")]
    public string? ColorHint { get; set; }

    [JsonPropertyName("warrantyHint")]
    public string? WarrantyHint { get; set; }

    [JsonPropertyName("fixturePath")]
    public string? FixturePath { get; set; }

    [JsonPropertyName("elapsedMs")]
    public double? ElapsedMs { get; set; }

    [JsonPropertyName("attempt")]
    public int Attempt { get; set; }

    [JsonPropertyName("httpStatus")]
    public int? HttpStatus { get; set; }

    [JsonPropertyName("cookieReuse")]
    public bool CookieReuse { get; set; }

    [JsonPropertyName("hostState")]
    public string? HostState { get; set; }

    [JsonPropertyName("hostPauseMs")]
    public double? HostPauseMs { get; set; }

    [JsonPropertyName("circuitUntil")]
    public DateTimeOffset? CircuitUntil { get; set; }

    [JsonPropertyName("circuitReason")]
    public string? CircuitReason { get; set; }

    [JsonPropertyName("inflight")]
    public int? Inflight { get; set; }

    [JsonPropertyName("timestamp")]
    public DateTimeOffset Timestamp { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("variantId")]
    public string? VariantId { get; set; }

    [JsonPropertyName("rawHtmlLength")]
    public int? RawHtmlLength { get; set; }

    public static LabLogEntry FromTelemetry(LabTelemetryEvent evt)
    {
        var packet = evt.Packet;
        return new LabLogEntry
        {
            Shop = evt.Seed.Shop.ToString(),
            RowIndex = evt.Seed.RowIndex,
            Url = packet.Url,
            UrlKind = packet.Kind.ToString().ToLowerInvariant(),
            Outcome = packet.Outcome.ToString().ToLowerInvariant(),
            Source = evt.Seed.Source,
            Price = packet.Price,
            Available = packet.Available,
            Availability = packet.Available.HasValue
                ? packet.Available.Value ? "in-stock" : "out-of-stock"
                : null,
            Sku = packet.Sku,
            Mpn = packet.Mpn,
            DesiredColorTitle = evt.Seed.DesiredColorTitle ?? evt.Seed.ColorHint,
            DesiredWarrantyMonths = evt.Seed.DesiredWarrantyMonths,
            SelectedColorTitle = packet.Color,
            SelectedWarranty = packet.Warranty,
            SelectedWarrantyMonths = packet.WarrantyMonths,
            ColorHint = evt.Seed.ColorHint,
            WarrantyHint = evt.Seed.WarrantyHint,
            FixturePath = evt.Seed.FixturePath,
            ElapsedMs = packet.Duration.TotalMilliseconds,
            Attempt = packet.Attempt,
            HttpStatus = packet.StatusCode.HasValue ? (int)packet.StatusCode.Value : null,
            CookieReuse = packet.CookieReuse,
            HostState = packet.HostState.State.ToString(),
            HostPauseMs = packet.HostState.RemainingPause?.TotalMilliseconds,
            CircuitUntil = packet.HostState.CircuitUntil,
            CircuitReason = packet.HostState.CircuitReason,
            Inflight = packet.HostState.Inflight,
            Timestamp = packet.Timestamp,
            Message = packet.Message,
            VariantId = packet.VariantId,
            RawHtmlLength = packet.RawHtmlLength
        };
    }

    public static LabLogEntry FromGeneric(CrawlSeed seed, List<ProductShopViewModel> variants, TimeSpan duration)
    {
        var first = variants.FirstOrDefault();
        var outcome = variants.Count > 0 ? "success" : "parsefail";
        bool? available = null;
        string? availability = null;
        if (!string.IsNullOrWhiteSpace(first?.Status))
        {
            available = string.Equals(first.Status, "in-stock", StringComparison.OrdinalIgnoreCase);
            availability = first.Status;
        }

        return new LabLogEntry
        {
            Shop = seed.Shop.ToString(),
            RowIndex = seed.RowIndex,
            Url = seed.Url,
            UrlKind = "product",
            Outcome = outcome,
            Source = seed.Source,
            Price = first?.Price,
            Available = available,
            Availability = availability,
            Sku = first?.PartNumber,
            DesiredColorTitle = seed.DesiredColorTitle ?? seed.ColorHint,
            DesiredWarrantyMonths = seed.DesiredWarrantyMonths,
            SelectedColorTitle = first?.Color,
            SelectedWarranty = first?.Warranty ?? first?.Guarantee,
            ColorHint = seed.ColorHint,
            WarrantyHint = seed.WarrantyHint,
            FixturePath = seed.FixturePath,
            ElapsedMs = duration.TotalMilliseconds,
            Attempt = 1,
            CookieReuse = false,
            Timestamp = DateTimeOffset.UtcNow,
            Message = outcome == "success" ? null : "No variants returned"
        };
    }

    public static LabLogEntry CreateError(
        Shop shop,
        int rowIndex,
        string? url,
        string source,
        string message,
        string? colorHint,
        string? warrantyHint,
        int? desiredWarrantyMonths,
        string? fixturePath)
    {
        return new LabLogEntry
        {
            Shop = shop.ToString(),
            RowIndex = rowIndex,
            Url = url ?? string.Empty,
            UrlKind = "product",
            Outcome = "error",
            Source = source,
            Message = message,
            DesiredColorTitle = colorHint,
            DesiredWarrantyMonths = desiredWarrantyMonths,
            ColorHint = colorHint,
            WarrantyHint = warrantyHint,
            FixturePath = fixturePath,
            Timestamp = DateTimeOffset.UtcNow
        };
    }

    public static LabLogEntry CreateSkipped(Shop shop, int rowIndex, string? url, string reason, string source)
    {
        return new LabLogEntry
        {
            Shop = shop.ToString(),
            RowIndex = rowIndex,
            Url = url ?? string.Empty,
            UrlKind = "product",
            Outcome = "skipped",
            Source = source,
            Message = reason,
            Timestamp = DateTimeOffset.UtcNow
        };
    }
}

internal sealed class LabResultWriter : IAsyncDisposable
{
    private const int FlushInterval = 25;

    private readonly StreamWriter _writer;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly Stopwatch _stopwatch = Stopwatch.StartNew();
    private readonly ILogger _logger;
    private int _total;
    private int _success;
    private int _captcha;
    private double _totalMs;

    public LabResultWriter(string path, ILogger logger)
    {
        _writer = new StreamWriter(File.Open(path, FileMode.Create, FileAccess.Write, FileShare.Read));
        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
        _logger = logger;
    }

    public void WriteEntry(LabLogEntry entry)
    {
        var json = JsonSerializer.Serialize(entry, _jsonOptions);
        _writer.WriteLine(json);

        _total++;
        if (string.Equals(entry.Outcome, "success", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(entry.UrlKind, "product", StringComparison.OrdinalIgnoreCase))
        {
            _success++;
        }

        if (string.Equals(entry.Outcome, "captcha", StringComparison.OrdinalIgnoreCase))
        {
            _captcha++;
        }

        if (entry.ElapsedMs.HasValue)
        {
            _totalMs += entry.ElapsedMs.Value;
        }
        if (_total % FlushInterval == 0)
        {
            _writer.Flush();
            var elapsed = _stopwatch.Elapsed;
            var reqPerMin = elapsed.TotalMinutes > 0
                ? _total / elapsed.TotalMinutes
                : _total;
            _logger.Information(
                "Progress {Shop}: processed={Processed} success={Success} captcha={Captcha} elapsed={Elapsed:hh\\:mm\\:ss} reqPerMin={ReqPerMin:F1}",
                entry.Shop,
                _total,
                _success,
                _captcha,
                elapsed,
                reqPerMin);
        }
    }

    public async Task WriteSummaryAsync(PolicySnapshot? snapshot, ILogger logger)
    {
        _stopwatch.Stop();
        var total = Math.Max(_total, 1);
        var avgMs = _totalMs / total;
        var reqPerMin = _stopwatch.Elapsed.TotalMinutes > 0
            ? _total / _stopwatch.Elapsed.TotalMinutes
            : _total;

        var summary = new LabRunSummary
        {
            TotalEntries = _total,
            SuccessCount = _success,
            CaptchaCount = _captcha,
            AverageDurationMs = avgMs,
            RequestsPerMinute = reqPerMin,
            RunDurationSeconds = _stopwatch.Elapsed.TotalSeconds,
            CircuitTrips = snapshot?.CircuitTrips ?? 0,
            CaptchaHits = snapshot?.CaptchaHits ?? 0
        };

        var json = JsonSerializer.Serialize(summary, _jsonOptions);
        _writer.WriteLine(json);
        await _writer.FlushAsync();
        logger.Information("Run summary: {@Summary}", summary);
    }

    public async ValueTask DisposeAsync()
    {
        await _writer.DisposeAsync();
    }
}

internal sealed class LabRunSummary
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = "summary";

    [JsonPropertyName("total")]
    public int TotalEntries { get; set; }

    [JsonPropertyName("success")]
    public int SuccessCount { get; set; }

    [JsonPropertyName("captcha")]
    public int CaptchaCount { get; set; }

    [JsonPropertyName("averageMs")]
    public double AverageDurationMs { get; set; }

    [JsonPropertyName("requestsPerMinute")]
    public double RequestsPerMinute { get; set; }

    [JsonPropertyName("durationSeconds")]
    public double RunDurationSeconds { get; set; }

    [JsonPropertyName("circuitTrips")]
    public int CircuitTrips { get; set; }

    [JsonPropertyName("captchaHits")]
    public int CaptchaHits { get; set; }

    [JsonPropertyName("successRate")]
    public string SuccessRate =>
        TotalEntries == 0 ? "0%" : $"{(double)SuccessCount / TotalEntries:P1}";

    [JsonPropertyName("captchaRate")]
    public string CaptchaRate =>
        TotalEntries == 0 ? "0%" : $"{(double)CaptchaCount / TotalEntries:P1}";
}

internal sealed class LabShopCreator : ShopCreator
{
    private readonly LabShopFactory _factory;

    public LabShopCreator(Shop shop)
    {
        _factory = new LabShopFactory(shop);
    }

    public override IShopFactory FactoryMethod() => _factory;

    private sealed class LabShopFactory : IShopFactory
    {
        private readonly Shop _shop;

        public LabShopFactory(Shop shop)
        {
            _shop = shop;
        }

        public string Name => _shop.ToString();

        public ConsoleColor Color => ConsoleColor.Gray;

        public string BaseUrl => string.Empty;

        public bool IsActive { get; set; }

        public CrawlerOptions? Options { get; set; }

        public string? Username => null;

        public string? Password => null;

        public Task<List<ProductShopViewModel>> GetDataAsync(string url)
        {
            return Task.FromResult(new List<ProductShopViewModel>());
        }
    }
}

internal sealed class EnvScope : IDisposable
{
    private readonly Dictionary<string, string?> _previous;

    public EnvScope(Dictionary<string, string?> overrides)
    {
        _previous = overrides.ToDictionary(kvp => kvp.Key, kvp => Environment.GetEnvironmentVariable(kvp.Key));
        foreach (var kvp in overrides)
        {
            Environment.SetEnvironmentVariable(kvp.Key, kvp.Value);
        }
    }

    public void Dispose()
    {
        foreach (var kvp in _previous)
        {
            Environment.SetEnvironmentVariable(kvp.Key, kvp.Value);
        }
    }
}

internal sealed class GoogleSheetClient
{
    private readonly SheetsService _service;

    public GoogleSheetClient(string? credentialsPath)
    {
        if (string.IsNullOrWhiteSpace(credentialsPath))
        {
            throw new InvalidOperationException("Google Sheet credentials path is not configured.");
        }

        if (!File.Exists(credentialsPath))
        {
            throw new FileNotFoundException("Google credential file not found.", credentialsPath);
        }

        var credential = GoogleCredential.FromFile(credentialsPath)
            .CreateScoped(SheetsService.Scope.SpreadsheetsReadonly);

        _service = new SheetsService(new BaseClientService.Initializer
        {
            HttpClientInitializer = credential,
            ApplicationName = "VWare.Crawler.Lab"
        });
    }

    public async Task<IList<IList<object>>> ReadAsync(
        string spreadId,
        string sheetName,
        string columnRange,
        CancellationToken cancellationToken)
    {
        var range = string.IsNullOrWhiteSpace(columnRange)
            ? sheetName
            : $"{sheetName}{columnRange}";

        var request = _service.Spreadsheets.Values.Get(spreadId, range);
        request.ValueRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.ValueRenderOptionEnum.UNFORMATTEDVALUE;
        request.MajorDimension = SpreadsheetsResource.ValuesResource.GetRequest.MajorDimensionEnum.ROWS;

        ValueRange response = await request.ExecuteAsync(cancellationToken);
        return response.Values ?? new List<IList<object>>();
    }
}

// Note: real KpiEvaluator from VWare.Crawler.Service.Diagnostics is used above in test wiring.
