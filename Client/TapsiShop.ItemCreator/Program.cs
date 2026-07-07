using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TapsiShop.ItemCreator.Models;
using TapsiShop.ItemCreator.Services;

var builder = Host.CreateApplicationBuilder(args);

builder.Configuration
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
    .AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: true)
    .AddEnvironmentVariables()
    .AddCommandLine(args);

builder.Services
    .AddOptions<TapsiShopOptions>()
    .Bind(builder.Configuration.GetRequiredSection("TapsiShop"))
    .ValidateDataAnnotations()
    .Validate(
        o => !string.IsNullOrWhiteSpace(o.BaseUrl),
        "TapsiShop:BaseUrl is required.")
    .Validate(
        o => !string.IsNullOrWhiteSpace(o.ClientName),
        "TapsiShop:ClientName is required.")
    .Validate(
        o => !string.IsNullOrWhiteSpace(o.ClientVersion),
        "TapsiShop:ClientVersion is required.")
    .Validate(
        o => !string.IsNullOrWhiteSpace(o.VendorUserName),
        "TapsiShop:VendorUserName is required.")
    .Validate(
        o => !string.IsNullOrWhiteSpace(o.VendorPassword),
        "TapsiShop:VendorPassword is required.")
    .Validate(
        o => o.DefaultPrice > 0,
        "TapsiShop:DefaultPrice must be greater than zero.")
    .Validate(
        o => o.SearchPageSize > 0,
        "TapsiShop:SearchPageSize must be greater than zero.")
    .Validate(
        o => o.MaxSearchPages > 0,
        "TapsiShop:MaxSearchPages must be greater than zero.")
    .Validate(
        o => o.StorePageSize > 0,
        "TapsiShop:StorePageSize must be greater than zero.")
    .Validate(
        o => o.MaxStorePages > 0,
        "TapsiShop:MaxStorePages must be greater than zero.")
    .ValidateOnStart();
builder.Services.Configure<LinkInputOptions>(builder.Configuration.GetSection("LinkInput"));

builder.Services.AddHttpClient<ITapsiShopClient, TapsiShopClient>((sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<TapsiShopOptions>>().Value;

    if (string.IsNullOrWhiteSpace(options.BaseUrl))
    {
        throw new InvalidOperationException("TapsiShop BaseUrl is not configured.");
    }

    var baseUri = new Uri(options.BaseUrl);
    client.BaseAddress = baseUri;

    if (string.IsNullOrWhiteSpace(options.ClientName))
    {
        throw new InvalidOperationException("TapsiShop ClientName is not configured.");
    }

    if (string.IsNullOrWhiteSpace(options.ClientVersion))
    {
        throw new InvalidOperationException("TapsiShop ClientVersion is not configured.");
    }

    client.DefaultRequestHeaders.Add("client-name", options.ClientName);
    client.DefaultRequestHeaders.Add("client-version", options.ClientVersion);
    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
})
    .ConfigurePrimaryHttpMessageHandler(sp =>
    {
        var tapsiApiClient = sp.GetRequiredService<TapsiTapsiApiClient>();
        return new HttpClientHandler
        {
            CookieContainer = tapsiApiClient.CookieContainer,
            UseCookies = true,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        };
    });

builder.Services.AddSingleton<TapsiTapsiApiClient>();
builder.Services.AddSingleton<ICreatedItemsStore, JsonFileCreatedItemsStore>();
builder.Services.AddSingleton<TapsiItemCreatorService>();
builder.Services.AddSingleton<LinkSourceItemProvider>();
builder.Services.AddHttpClient<ITapsiShopSearchClient, TapsiShopSearchClient>()
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
    {
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
    });
builder.Services.AddHttpClient<ITapsiStoreProductClient, TapsiStoreProductClient>()
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
    {
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
    });
builder.Services.AddSingleton<SimpleProductItemPreparer>();
builder.Services.AddScoped<ITapsiCategoryImporter, TapsiCategoryImporter>();
builder.Services.AddScoped<ITapsiStoreImporter, TapsiStoreImporter>();

using var host = builder.Build();

var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("TapsiShop.ItemCreator");
var tapsiOptions = host.Services.GetRequiredService<IOptions<TapsiShopOptions>>().Value;
var linkProvider = host.Services.GetRequiredService<LinkSourceItemProvider>();
var creator = host.Services.GetRequiredService<TapsiItemCreatorService>();
var tapsiShopClient = host.Services.GetRequiredService<ITapsiShopClient>();

if (args.Length >= 1 && args[0].Equals("--refresh-login", StringComparison.OrdinalIgnoreCase))
{
    var exitCode = await RunRefreshLoginAsync(host.Services);
    Environment.Exit(exitCode);
}

if (args.Length >= 1 && args[0].Equals("--refresh-public-token", StringComparison.OrdinalIgnoreCase))
{
    var exitCode = await RunRefreshPublicTokenAsync(host.Services);
    Environment.Exit(exitCode);
}

if (args.Length >= 2 && args[0].Equals("--from-url", StringComparison.OrdinalIgnoreCase))
{
    var url = args[1];
    var exitCode = await RunFromUrlAsync(url, args, host.Services);
    Environment.Exit(exitCode);
}

if (args.Length >= 2 && args[0].Equals("--from-sell-url", StringComparison.OrdinalIgnoreCase))
{
    var url = args[1];
    var exitCode = await RunFromSellUrlAsync(url, args, host.Services);
    Environment.Exit(exitCode);
}

if (args.Length >= 2 && args[0].Equals("--from-search-url", StringComparison.OrdinalIgnoreCase))
{
    var url = args[1];
    var exitCode = await RunFromSearchUrlModeAsync(url, args, host.Services);
    Environment.Exit(exitCode);
}

if (args.Length >= 2 && args[0].Equals("--from-category-url", StringComparison.OrdinalIgnoreCase))
{
    var url = args[1];
    var exitCode = await RunFromCategoryUrlAsync(url, args, host.Services);
    Environment.Exit(exitCode);
}

if (args.Length >= 2 && args[0].Equals("--from-store-url", StringComparison.OrdinalIgnoreCase))
{
    var url = args[1];
    var exitCode = await RunFromStoreUrlAsync(url, args, host.Services);
    Environment.Exit(exitCode);
}

string? singleLink = null;
string? linksFile = null;
string? publicLink = null;
string? scraperSearchUrl = null;
string? fromSellUrl = null;
string? fromSearchUrl = null;
string? fromCategoryUrl = null;
string? fromStoreUrl = null;
string? fixedPriceInput = null;
long? fixedPriceOverride = null;
string? listSiblingsId = null;

for (var i = 0; i < args.Length; i++)
{
    var arg = args[i];
    if (arg.Equals("--link", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
    {
        singleLink = args[++i];
    }
    else if (arg.StartsWith("--link=", StringComparison.OrdinalIgnoreCase))
    {
        singleLink = arg.Substring("--link=".Length);
    }
    else if (arg.Equals("--links-file", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
    {
        linksFile = args[++i];
    }
    else if (arg.StartsWith("--links-file=", StringComparison.OrdinalIgnoreCase))
    {
        linksFile = arg.Substring("--links-file=".Length);
    }
    else if (arg.Equals("--public-link", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
    {
        publicLink = args[++i];
    }
    else if (arg.StartsWith("--public-link=", StringComparison.OrdinalIgnoreCase))
    {
        publicLink = arg.Substring("--public-link=".Length);
    }
    else if (arg.Equals("--search-url", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
    {
        scraperSearchUrl = args[++i];
    }
    else if (arg.StartsWith("--search-url=", StringComparison.OrdinalIgnoreCase))
    {
        scraperSearchUrl = arg.Substring("--search-url=".Length);
    }
    else if (arg.Equals("--from-sell-url", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
    {
        fromSellUrl = args[++i];
    }
    else if (arg.StartsWith("--from-sell-url=", StringComparison.OrdinalIgnoreCase))
    {
        fromSellUrl = arg.Substring("--from-sell-url=".Length);
    }
    else if (arg.Equals("--from-search-url", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
    {
        fromSearchUrl = args[++i];
    }
    else if (arg.StartsWith("--from-search-url=", StringComparison.OrdinalIgnoreCase))
    {
        fromSearchUrl = arg.Substring("--from-search-url=".Length);
    }
    else if (arg.Equals("--from-category-url", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
    {
        fromCategoryUrl = args[++i];
    }
    else if (arg.StartsWith("--from-category-url=", StringComparison.OrdinalIgnoreCase))
    {
        fromCategoryUrl = arg.Substring("--from-category-url=".Length);
    }
    else if (arg.Equals("--from-store-url", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
    {
        fromStoreUrl = args[++i];
    }
    else if (arg.StartsWith("--from-store-url=", StringComparison.OrdinalIgnoreCase))
    {
        fromStoreUrl = arg.Substring("--from-store-url=".Length);
    }
    else if (arg.Equals("--fixed-price", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
    {
        fixedPriceInput = args[++i];
    }
    else if (arg.StartsWith("--fixed-price=", StringComparison.OrdinalIgnoreCase))
    {
        fixedPriceInput = arg.Substring("--fixed-price=".Length);
    }
    else if (arg.Equals("--list-siblings", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
    {
        listSiblingsId = args[++i];
    }
    else if (arg.StartsWith("--list-siblings=", StringComparison.OrdinalIgnoreCase))
    {
        listSiblingsId = arg.Substring("--list-siblings=".Length);
    }
}

if (!string.IsNullOrWhiteSpace(tapsiOptions.StoreId))
{
    tapsiOptions.StoreId = tapsiOptions.StoreId.Trim();
}

if (!string.IsNullOrWhiteSpace(fixedPriceInput))
{
    if (long.TryParse(fixedPriceInput, out var parsedFixedPrice) && parsedFixedPrice >= 0)
    {
        fixedPriceOverride = parsedFixedPrice;
    }
    else
    {
        logger.LogWarning("Ignoring invalid --fixed-price value: {Value}", fixedPriceInput);
    }
}

if (!string.IsNullOrWhiteSpace(listSiblingsId))
{
    await RunListSiblingsAsync(tapsiShopClient, listSiblingsId, logger);
    Environment.Exit(0);
}

var hasFromSellUrl = !string.IsNullOrWhiteSpace(fromSellUrl);
var hasFromSearchUrl = !string.IsNullOrWhiteSpace(fromSearchUrl);
var hasFromCategoryUrl = !string.IsNullOrWhiteSpace(fromCategoryUrl);
var hasFromStoreUrl = !string.IsNullOrWhiteSpace(fromStoreUrl);

if (hasFromSellUrl || hasFromSearchUrl || hasFromCategoryUrl || hasFromStoreUrl)
{
    var activeModes = new List<string>();
    if (hasFromSellUrl)
    {
        activeModes.Add("--from-sell-url");
    }

    if (hasFromSearchUrl)
    {
        activeModes.Add("--from-search-url");
    }

    if (hasFromCategoryUrl)
    {
        activeModes.Add("--from-category-url");
    }

    if (hasFromStoreUrl)
    {
        activeModes.Add("--from-store-url");
    }

    if (activeModes.Count > 1)
    {
        const string conflictMessage = "--from-sell-url, --from-search-url, --from-category-url and --from-store-url cannot be used together.";
        logger.LogError(conflictMessage);
        Console.WriteLine(conflictMessage);
        Environment.Exit(1);
    }

    int exitCode;
    if (hasFromSellUrl)
    {
        exitCode = await RunFromSellUrlAsync(fromSellUrl!, args, host.Services);
    }
    else if (hasFromSearchUrl)
    {
        exitCode = await RunFromSearchUrlModeAsync(fromSearchUrl!, args, host.Services);
    }
    else
    {
        if (hasFromStoreUrl)
        {
            exitCode = await RunFromStoreUrlAsync(fromStoreUrl!, args, host.Services);
        }
        else
        {
            exitCode = await RunFromCategoryUrlAsync(fromCategoryUrl!, args, host.Services);
        }
    }

    Environment.Exit(exitCode);
}

var sourceItems = new List<TapsiCreateSourceItem>();
var productDetailFailures = new List<ProductDetailFailure>();

if (!string.IsNullOrWhiteSpace(publicLink))
{
    if (!string.IsNullOrWhiteSpace(scraperSearchUrl))
    {
        const string conflictMessage = "--public-link and --search-url cannot be used together.";
        logger.LogError(conflictMessage);
        Console.WriteLine(conflictMessage);
        Environment.Exit(1);
    }

    if (!string.IsNullOrWhiteSpace(singleLink) || !string.IsNullOrWhiteSpace(linksFile))
    {
        logger.LogWarning("--public-link overrides --link and --links-file inputs.");
    }

    logger.LogInformation("Launching fetch_product_info.py...");
    sourceItems.AddRange(await CreateItemsFromPublicLinkAsync(publicLink, logger, tapsiOptions, fixedPriceOverride));
    logger.LogInformation("Using public link mode.");
}
else if (!string.IsNullOrWhiteSpace(scraperSearchUrl))
{
    if (!string.IsNullOrWhiteSpace(singleLink) || !string.IsNullOrWhiteSpace(linksFile))
    {
        logger.LogWarning("--search-url overrides --link and --links-file inputs.");
    }

    logger.LogInformation("Launching fetch_search_results.py...");
    sourceItems.AddRange(await CreateItemsFromSearchUrlAsync(scraperSearchUrl, logger, tapsiOptions, fixedPriceOverride));
    logger.LogInformation("Using search URL mode.");
}
else
{
    var collectedLinks = new List<string>();
    if (!string.IsNullOrWhiteSpace(singleLink))
    {
        logger.LogInformation("Using single link mode with 1 link.");
        collectedLinks.Add(singleLink);
    }

    if (!string.IsNullOrWhiteSpace(linksFile))
    {
        try
        {
            var lines = File.ReadAllLines(linksFile);
            var linkLines = lines.Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
            collectedLinks.AddRange(linkLines);
            logger.LogInformation("Using links file mode. Loaded {Count} link(s) from {File}.", linkLines.Count, linksFile);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to read links file: {File}", linksFile);
        }
    }

    if (collectedLinks.Count == 0)
    {
        const string noLinkMessage = "No link input provided. Use --link or --links-file.";
        logger.LogError(noLinkMessage);
        Console.WriteLine(noLinkMessage);
        Environment.Exit(1);
    }

    logger.LogInformation("Using link-based mode. {Count} link(s) received.", collectedLinks.Count);

    var linkResult = await linkProvider.GetItemsFromLinksAsync(collectedLinks, CancellationToken.None);
    sourceItems.AddRange(linkResult.Items);
    productDetailFailures = linkResult.ProductDetailFailures;
}

if (sourceItems.Count == 0)
{
    const string noItemsMessage = "No valid source items could be resolved from the supplied links or search input. Check logs for parsing or network/API errors.";
    logger.LogError(noItemsMessage);
    Console.WriteLine(noItemsMessage);
    Environment.Exit(1);
}

logger.LogInformation("Starting TapsiShop item creation for {Count} item(s).", sourceItems.Count);

var success = await creator.CreateAsync(sourceItems, productDetailFailures);

logger.LogInformation("Finished processing.");

if (!success)
{
    Environment.Exit(1);
}

static async Task<List<TapsiCreateSourceItem>> CreateItemsFromPublicLinkAsync(
    string publicLink,
    ILogger logger,
    TapsiShopOptions tapsiOptions,
    long? fixedPriceOverride)
{
    var output = await RunPythonScriptAsync("fetch_product_info.py", new[] { "--url", publicLink }, logger);
    logger.LogInformation("Received product info from scraper.");
    var serializerOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
    ProductInfo? info;
    try
    {
        info = JsonSerializer.Deserialize<ProductInfo>(output, serializerOptions);
    }
    catch (JsonException ex)
    {
        const string message = "Invalid product data returned by scraper";
        logger.LogError(ex, message);
        Console.WriteLine(message);
        Environment.Exit(1);
        throw;
    }

    if (info == null || string.IsNullOrWhiteSpace(info.Hsin))
    {
        const string message = "Invalid product data returned by scraper (missing HSIN).";
        logger.LogError(message);
        Console.WriteLine(message);
        Environment.Exit(1);
        throw new InvalidOperationException(message);
    }

    if (string.IsNullOrWhiteSpace(info.Name))
    {
        logger.LogDebug("Scraper returned empty product name for HSIN={Hsin}.", info.Hsin);
    }

    logger.LogDebug("Scraper price/storeId ignored; using config and CLI overrides.");

    var chosenPrice = ResolvePrice(info, tapsiOptions, fixedPriceOverride, logger);

    logger.LogInformation(
        "Parsed item from scraper: HSIN={Hsin}, ConfigStoreId={StoreId}, FinalPrice={FinalPrice}, Name={Name}",
        info.Hsin,
        tapsiOptions.StoreId,
        chosenPrice,
        info.Name);

    var items = BuildVariantItems(info, chosenPrice, logger);
    logger.LogInformation("Prepared {Count} item(s) for HSIN={Hsin}.", items.Count, info.Hsin);
    return items;
}

static long ResolvePrice(ProductInfo info, TapsiShopOptions tapsiOptions, long? fixedPriceOverride, ILogger logger)
{
    if (fixedPriceOverride.HasValue)
    {
        logger.LogInformation("Using fixed price override: {Price}", fixedPriceOverride.Value);
        return fixedPriceOverride.Value;
    }

    if (tapsiOptions.DefaultPrice > 0)
    {
        logger.LogInformation("Using default configured price: {Price}", tapsiOptions.DefaultPrice);
        return tapsiOptions.DefaultPrice;
    }

    if (info.FinalPrice.HasValue && info.FinalPrice.Value > 0)
    {
        logger.LogInformation("Using scraper price as fallback: {Price}", info.FinalPrice.Value);
        return info.FinalPrice.Value;
    }

    logger.LogWarning("[TapsiShop.ItemCreator] Warning: no price provided (CLI/config/scraper). Using 0 as default.");
    return 0;
}

static List<TapsiCreateSourceItem> BuildVariantItems(ProductInfo info, long chosenPrice, ILogger logger)
{
    var variantNames = (info.Variants ?? new List<ProductVariant>())
        .Select(v => v?.ColorName?.Trim())
        .Where(name => !string.IsNullOrWhiteSpace(name))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    if (variantNames.Count == 0)
    {
        logger.LogInformation("No color variants detected for HSIN={Hsin}; creating single default item.", info.Hsin);
        return new List<TapsiCreateSourceItem>
        {
            new()
            {
                SourceSimpleProductId = info.Hsin!,
                BaseFinalPrice = chosenPrice
            }
        };
    }

    logger.LogInformation(
        "Creating {Count} color variant item(s) for HSIN={Hsin}: {Variants}",
        variantNames.Count,
        info.Hsin,
        string.Join(", ", variantNames));

    return variantNames
        .Select(colorName => new TapsiCreateSourceItem
        {
            SourceSimpleProductId = info.Hsin!,
            BaseFinalPrice = chosenPrice,
            ColorName = colorName
        })
        .ToList();
}

static async Task<List<TapsiCreateSourceItem>> CreateItemsFromSearchUrlAsync(
    string searchUrl,
    ILogger logger,
    TapsiShopOptions tapsiOptions,
    long? fixedPriceOverride)
{
    var output = await RunPythonScriptAsync("fetch_search_results.py", new[] { "--url", searchUrl }, logger);
    logger.LogInformation("Received product info from scraper.");
    var serializerOptions = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
    List<ProductInfo>? products;
    try
    {
        products = JsonSerializer.Deserialize<List<ProductInfo>>(output, serializerOptions);
    }
    catch (JsonException ex)
    {
        const string message = "Invalid product data returned by scraper";
        logger.LogError(ex, message);
        Console.WriteLine(message);
        Environment.Exit(1);
        throw;
    }

    if (products == null)
    {
        const string message = "Invalid product data returned by scraper";
        logger.LogError(message);
        Console.WriteLine(message);
        Environment.Exit(1);
    }

    logger.LogInformation("Fetched {Count} products from search results.", products!.Count);

    var validProducts = products
        .Where(p => !string.IsNullOrWhiteSpace(p.Hsin))
        .ToList();

    var hsins = validProducts.Select(p => p.Hsin!).Distinct().ToList();
    if (hsins.Count > 0)
    {
        logger.LogInformation("Creating items for: HSIN {Hsins}", string.Join(", ", hsins));
    }

    var items = new List<TapsiCreateSourceItem>();
    foreach (var product in validProducts)
    {
        if (string.IsNullOrWhiteSpace(product.Name))
        {
            logger.LogDebug("Scraper returned empty product name for HSIN={Hsin} in search results.", product.Hsin);
        }

        var chosenPrice = ResolvePrice(product, tapsiOptions, fixedPriceOverride, logger);
        var item = new TapsiCreateSourceItem
        {
            SourceSimpleProductId = product.Hsin!,
            BaseFinalPrice = chosenPrice
        };

        items.Add(item);
        logger.LogInformation("Parsed item: HSIN={Hsin}, FinalPrice={Price}", product.Hsin, chosenPrice);
    }

    return items;
}

static async Task RunListSiblingsAsync(
    ITapsiShopClient tapsiShopClient,
    string simpleProductId,
    ILogger logger)
{
    logger.LogInformation("Fetching siblings for SimpleProductId={SimpleProductId}.", simpleProductId);
    IReadOnlyList<TapsiShopSibling> siblings;
    try
    {
        siblings = await tapsiShopClient.GetSimpleProductSiblingsAsync(simpleProductId, CancellationToken.None);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Failed to fetch siblings for SimpleProductId={SimpleProductId}.", simpleProductId);
        Console.WriteLine($"Failed to fetch siblings for {simpleProductId}: {ex.Message}");
        return;
    }

    if (siblings.Count == 0)
    {
        Console.WriteLine($"No siblings found for SimpleProductId={simpleProductId}.");
        return;
    }

    PrintSiblingsTable(siblings);
}

static void PrintSiblingsTable(IReadOnlyList<TapsiShopSibling> siblings)
{
    Console.WriteLine("Id".PadRight(22) + " | " + "Sku".PadRight(18) + " | " + "Price".PadRight(12) + " | " + "Current".PadRight(7) + " | " + "Variant");
    Console.WriteLine(new string('-', 22 + 3 + 18 + 3 + 12 + 3 + 7 + 3 + 30));

    foreach (var s in siblings)
    {
        var priceText = s.Price.HasValue ? s.Price.Value.ToString("N0", CultureInfo.InvariantCulture) : "-";
        var variantText = TruncateForTable(s.VariantSummary ?? "-", 60);
        var skuText = TruncateForTable(s.Sku ?? "-", 18);
        var idText = TruncateForTable(s.SimpleProductId, 22);

        Console.WriteLine($"{idText.PadRight(22)} | {skuText.PadRight(18)} | {priceText.PadRight(12)} | {s.IsCurrent.ToString().PadRight(7)} | {variantText}");
    }
}

static string TruncateForTable(string value, int maxLength)
{
    if (string.IsNullOrWhiteSpace(value))
    {
        return value ?? string.Empty;
    }

    return value.Length <= maxLength ? value : value.Substring(0, maxLength - 3) + "...";
}

static async Task<int> RunRefreshLoginAsync(IServiceProvider services)
{
    var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("TapsiShop.ItemCreator.RefreshLogin");
    var apiClient = services.GetRequiredService<TapsiTapsiApiClient>();

    var result = await apiClient.RefreshLoginAsync(CancellationToken.None);
    if (result.Success)
    {
        var domainsText = string.IsNullOrWhiteSpace(result.Domains) ? "(none)" : result.Domains;
        logger.LogInformation("Login refresh succeeded. Cookies loaded: {Count}. Domains: {Domains}", result.LoadedCookieCount, domainsText);
        Console.WriteLine($"Login refresh succeeded. Cookies loaded: {result.LoadedCookieCount}. Domains: {domainsText}");
        return 0;
    }

    logger.LogError("Login refresh failed. {Message}", result.ErrorMessage ?? "Unknown error.");
    if (result.Diagnostics != null)
    {
        logger.LogError(
            "Login helper diagnostics: Command={Command}, ExitCode={ExitCode}, Timeout={Timeout}, Stderr='{Stderr}'",
            result.Diagnostics.Command,
            result.Diagnostics.ExitCode?.ToString() ?? "n/a",
            result.Diagnostics.TimedOut,
            result.Diagnostics.Stderr);
    }

    Console.WriteLine($"Login refresh failed. {result.ErrorMessage ?? "Unknown error."} See logs for details.");
    return 1;
}

static async Task<int> RunRefreshPublicTokenAsync(IServiceProvider services)
{
    var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("TapsiShop.ItemCreator.RefreshPublicToken");
    try
    {
        await RunPythonScriptAsync("tapsi_shop_public_token.py", Array.Empty<string>(), logger);
        logger.LogInformation("Public token refresh succeeded.");
        Console.WriteLine("Public token refresh succeeded. Token saved to public_guest_token.json");
        return 0;
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Public token refresh failed.");
        Console.WriteLine($"Public token refresh failed. {ex.Message}");
        return 1;
    }
}

static async Task<int> RunFromUrlAsync(
    string url,
    string[] args,
    IServiceProvider services)
{
    var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("TapsiShop.ItemCreator.FromUrl");
    var options = services.GetRequiredService<IOptions<TapsiShopOptions>>().Value;
    var creator = services.GetRequiredService<TapsiItemCreatorService>();
    var preparer = services.GetRequiredService<SimpleProductItemPreparer>();

    var fixedPriceOverride = ParseFixedPriceFromArgs(args, logger);

    if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
    {
        logger.LogError("Invalid URL provided for --from-url: {Url}", url);
        Console.WriteLine($"Invalid URL: {url}");
        return 1;
    }

    var simpleProductId = ExtractSimpleProductId(uri);
    if (string.IsNullOrWhiteSpace(simpleProductId))
    {
        logger.LogError("Unable to extract simpleProductId from URL: {Url}", url);
        Console.WriteLine("Unable to extract simpleProductId from URL.");
        return 1;
    }

    try
    {
        var preparedItem = await preparer.PrepareItemFromSimpleProductAsync(simpleProductId, fixedPriceOverride, logger, CancellationToken.None);
        var sourceItems = new List<TapsiCreateSourceItem>
        {
            preparedItem.Item
        };

        var productDetailFailures = new List<ProductDetailFailure>();

        var success = await creator.CreateAsync(sourceItems, productDetailFailures, CancellationToken.None);
        return success ? 0 : 1;
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Failed to prepare item for SimpleProductId={SimpleProductId}.", simpleProductId);
        Console.WriteLine($"Failed to prepare item: {ex.Message}");
        return 1;
    }
}

static async Task<int> RunFromSellUrlAsync(
    string sellUrl,
    string[] args,
    IServiceProvider services)
{
    var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("TapsiShop.ItemCreator.FromSellUrl");
    var creator = services.GetRequiredService<TapsiItemCreatorService>();
    var preparer = services.GetRequiredService<SimpleProductItemPreparer>();

    var fixedPriceOverride = ParseFixedPriceFromArgs(args, logger);

    if (!Uri.TryCreate(sellUrl, UriKind.Absolute, out var uri))
    {
        logger.LogError("Invalid URL provided for --from-sell-url: {Url}", sellUrl);
        Console.WriteLine($"Invalid URL: {sellUrl}");
        return 1;
    }

    logger.LogInformation("Processing vendor sell URL: {Url}", sellUrl);

    var queryParams = SearchUrlHelper.ParseQueryParameters(uri.Query);
    if (!queryParams.TryGetValue("products", out var productsParam) || string.IsNullOrWhiteSpace(productsParam))
    {
        const string missingProductsMessage = "Missing 'products' query parameter in vendor sell URL.";
        logger.LogError(missingProductsMessage);
        Console.WriteLine(missingProductsMessage);
        return 1;
    }

    var decodedProducts = Uri.UnescapeDataString(productsParam);
    List<SellUrlProduct>? products;
    try
    {
        products = JsonSerializer.Deserialize<List<SellUrlProduct>>(decodedProducts, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Failed to parse products payload from sell URL.");
        Console.WriteLine("Failed to parse products payload from sell URL.");
        return 1;
    }

    if (products == null || products.Count == 0)
    {
        logger.LogWarning("No products found in vendor sell URL payload.");
        Console.WriteLine("No products found in vendor sell URL payload.");
        return 1;
    }

    var simpleProductIds = products
        .Where(p => !string.IsNullOrWhiteSpace(p.Id))
        .Select(p => p.Id!)
        .Distinct()
        .ToList();

    logger.LogInformation("Parsed {Count} product(s) from vendor sell URL.", products.Count);
    logger.LogInformation("SimpleProductIds: {Ids}", simpleProductIds.Count == 0 ? "(none)" : string.Join(", ", simpleProductIds));

    var preparedItems = new List<TapsiCreateSourceItem>();
    var preparationFailures = new List<PreCreationFailure>();

    foreach (var product in products)
    {
        if (string.IsNullOrWhiteSpace(product.Id))
        {
            preparationFailures.Add(PreCreationFailure.Create("(missing)", "Missing simpleProductId in sell URL entry.", product.Name));
            continue;
        }

        try
        {
            var prepared = await preparer.PrepareItemFromSimpleProductAsync(product.Id, fixedPriceOverride, logger, CancellationToken.None);
            preparedItems.Add(prepared.Item);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to prepare item for SimpleProductId={SimpleProductId}.", product.Id);
            preparationFailures.Add(PreCreationFailure.Create(product.Id, ex.Message, product.Name));
        }
    }

    if (preparedItems.Count == 0)
    {
        logger.LogError("No items prepared from vendor sell URL. Preparation failures: {Count}", preparationFailures.Count);
        Console.WriteLine("No items prepared from vendor sell URL.");
        return 1;
    }

    logger.LogInformation("Prepared {Count} item(s) from vendor sell URL.", preparedItems.Count);

    var summaryContext = new CreateSummaryContext
    {
        TotalInputCount = products.Count,
        PreparationFailures = preparationFailures
    };

    var success = await creator.CreateAsync(preparedItems, Array.Empty<ProductDetailFailure>(), CancellationToken.None, summaryContext);
    return success ? 0 : 1;
}

static async Task<int> RunFromSearchUrlModeAsync(
    string searchUrl,
    string[] args,
    IServiceProvider services)
{
    var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("TapsiShop.ItemCreator.FromSearchUrl");
    var creator = services.GetRequiredService<TapsiItemCreatorService>();
    var preparer = services.GetRequiredService<SimpleProductItemPreparer>();
    var searchClient = services.GetRequiredService<ITapsiShopSearchClient>();
    var tapsiOptions = services.GetRequiredService<IOptions<TapsiShopOptions>>().Value;

    var fixedPriceOverride = ParseFixedPriceFromArgs(args, logger);

    if (!Uri.TryCreate(searchUrl, UriKind.Absolute, out var uri))
    {
        logger.LogError("Invalid URL provided for --from-search-url: {Url}", searchUrl);
        Console.WriteLine($"Invalid URL: {searchUrl}");
        return 1;
    }

    logger.LogInformation("Processing search URL: {Url}", searchUrl);

    var filters = SearchUrlHelper.ParseQueryParameters(uri.Query);
    logger.LogInformation("Search filters: {Filters}", FormatFiltersForLog(filters));

    var searchRequest = SearchUrlHelper.BuildSearchRequestFromQuery(filters, searchUrl, tapsiOptions.SearchPageSize);
    logger.LogInformation(
        "Search request payload: categories=[{Categories}] brands=[{Brands}] term=\"{Term}\" searchOption={SearchOption} pageSize={PageSize} pageNumber={PageNumber}",
        searchRequest.CategoryIds.Count == 0 ? "(none)" : string.Join(", ", searchRequest.CategoryIds),
        searchRequest.BrandIds.Count == 0 ? "(none)" : string.Join(", ", searchRequest.BrandIds),
        searchRequest.Term ?? string.Empty,
        searchRequest.SearchOption,
        searchRequest.PageSize,
        searchRequest.PageNumber);

    IReadOnlyList<TapsiShopSearchProduct> products;
    try
    {
        products = await searchClient.SearchAsync(searchRequest, CancellationToken.None);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Failed to fetch products from search API.");
        Console.WriteLine("Failed to fetch products from search API. See logs for details.");
        return 1;
    }

    if (products.Count == 0)
    {
        logger.LogWarning("Search returned zero products for URL: {Url}", searchUrl);
        Console.WriteLine("Search returned zero products.");
        return 1;
    }

    var simpleProductIds = products
        .Where(p => !string.IsNullOrWhiteSpace(p.SimpleProductId))
        .Select(p => p.SimpleProductId)
        .Distinct()
        .ToList();

    logger.LogInformation(
        "Search returned {Count} product(s). Attempting to prepare items for {DistinctCount} unique SimpleProductIds.",
        products.Count,
        simpleProductIds.Count);
    logger.LogInformation("SimpleProductIds: {Ids}", simpleProductIds.Count == 0 ? "(none)" : string.Join(", ", simpleProductIds));

    var preparedItems = new List<TapsiCreateSourceItem>();
    var preparationFailures = new List<PreCreationFailure>();

    foreach (var product in products)
    {
        if (string.IsNullOrWhiteSpace(product.SimpleProductId))
        {
            preparationFailures.Add(PreCreationFailure.Create("(missing)", "Missing simpleProductId in search result.", product.Name));
            continue;
        }

        try
        {
            var prepared = await preparer.PrepareItemFromSimpleProductAsync(product.SimpleProductId, fixedPriceOverride, logger, CancellationToken.None);
            preparedItems.Add(prepared.Item);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to prepare item for search result SimpleProductId={SimpleProductId}.", product.SimpleProductId);
            preparationFailures.Add(PreCreationFailure.Create(product.SimpleProductId, ex.Message, product.Name));
        }
    }

    if (preparedItems.Count == 0)
    {
        logger.LogError("No items prepared from search results. Preparation failures: {Count}", preparationFailures.Count);
        Console.WriteLine("No items prepared from search results.");
        return 1;
    }

    logger.LogInformation("Prepared {Count} item(s) from search results.", preparedItems.Count);

    var summaryContext = new CreateSummaryContext
    {
        TotalInputCount = products.Count,
        PreparationFailures = preparationFailures
    };

    var success = await creator.CreateAsync(preparedItems, Array.Empty<ProductDetailFailure>(), CancellationToken.None, summaryContext);
    return success ? 0 : 1;
}

static async Task<int> RunFromCategoryUrlAsync(
    string categoryUrl,
    string[] args,
    IServiceProvider services)
{
    var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("TapsiShop.ItemCreator.FromCategoryUrl");
    var creator = services.GetRequiredService<TapsiItemCreatorService>();
    var importer = services.GetRequiredService<ITapsiCategoryImporter>();

    var fixedPriceOverride = ParseFixedPriceFromArgs(args, logger);

    if (!Uri.TryCreate(categoryUrl, UriKind.Absolute, out _))
    {
        logger.LogError("Invalid URL provided for --from-category-url: {Url}", categoryUrl);
        Console.WriteLine($"Invalid URL: {categoryUrl}");
        return 1;
    }

    logger.LogInformation("Processing category URL: {Url}", categoryUrl);

    var importRequest = new TapsiCategoryImportRequest
    {
        CategoryUrl = categoryUrl,
        FixedPriceOverride = fixedPriceOverride.HasValue ? fixedPriceOverride.Value : null
    };

    TapsiCategoryImportResult importResult;
    try
    {
        importResult = await importer.ImportAsync(importRequest, CancellationToken.None);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Failed to import category URL: {Url}", categoryUrl);
        Console.WriteLine("Failed to import category URL. See logs for details.");
        return 1;
    }

    if (importResult.Items.Count == 0)
    {
        var failureMessage = importResult.Failures.Count > 0
            ? string.Join("; ", importResult.Failures)
            : "No items could be prepared from the supplied category.";
        logger.LogWarning("Category import produced no prepared items. Details: {Details}", failureMessage);
        Console.WriteLine("Category import produced no prepared items.");
        return 1;
    }

    var summaryContext = new CreateSummaryContext
    {
        TotalInputCount = importResult.Items.Count + importResult.Failures.Count,
        PreparationFailures = importResult.Failures
            .Select(failure => PreCreationFailure.Create("(category)", failure))
            .ToList()
    };

    var success = await creator.CreateAsync(importResult.Items, Array.Empty<ProductDetailFailure>(), CancellationToken.None, summaryContext);
    return success ? 0 : 1;
}

static async Task<int> RunFromStoreUrlAsync(
    string storeUrl,
    string[] args,
    IServiceProvider services)
{
    var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("TapsiShop.ItemCreator.FromStoreUrl");
    var creator = services.GetRequiredService<TapsiItemCreatorService>();
    var importer = services.GetRequiredService<ITapsiStoreImporter>();

    var fixedPriceOverride = ParseFixedPriceFromArgs(args, logger);
    var categoryFilterId = ExtractStoreCategoryId(args);

    if (!Uri.TryCreate(storeUrl, UriKind.Absolute, out _))
    {
        logger.LogError("Invalid URL provided for --from-store-url: {Url}", storeUrl);
        Console.WriteLine($"Invalid URL: {storeUrl}");
        return 1;
    }

    logger.LogInformation("Processing store URL: {Url}", storeUrl);

    TapsiCategoryImportResult importResult;
    try
    {
        importResult = await importer.ImportFromStoreUrlAsync(
            storeUrl,
            fixedPriceOverride.HasValue ? (decimal?)fixedPriceOverride.Value : null,
            categoryFilterId,
            CancellationToken.None);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Failed to import store URL: {Url}", storeUrl);
        Console.WriteLine("Failed to import store URL. See logs for details.");
        return 1;
    }

    if (importResult.Items.Count == 0)
    {
        var failureMessage = importResult.Failures.Count > 0
            ? string.Join("; ", importResult.Failures)
            : "No items could be prepared from the supplied store.";
        logger.LogWarning("Store import produced no prepared items. Details: {Details}", failureMessage);
        Console.WriteLine("Store import produced no prepared items.");
        return 1;
    }

    var summaryContext = new CreateSummaryContext
    {
        TotalInputCount = importResult.Items.Count + importResult.Failures.Count,
        PreparationFailures = importResult.Failures
            .Select(failure => PreCreationFailure.Create("(store)", failure))
            .ToList()
    };

    var success = await creator.CreateAsync(importResult.Items, Array.Empty<ProductDetailFailure>(), CancellationToken.None, summaryContext);
    return success ? 0 : 1;
}

static long? ParseFixedPriceFromArgs(IEnumerable<string> args, ILogger logger)
{
    string? fixedPriceInput = null;
    var argList = args.ToList();
    for (var i = 0; i < argList.Count; i++)
    {
        var arg = argList[i];
        if (arg.Equals("--fixed-price", StringComparison.OrdinalIgnoreCase) && i + 1 < argList.Count)
        {
            fixedPriceInput = argList[++i];
            break;
        }

        if (arg.StartsWith("--fixed-price=", StringComparison.OrdinalIgnoreCase))
        {
            fixedPriceInput = arg.Substring("--fixed-price=".Length);
            break;
        }
    }

    if (string.IsNullOrWhiteSpace(fixedPriceInput))
    {
        return null;
    }

    if (long.TryParse(fixedPriceInput, out var parsedFixedPrice) && parsedFixedPrice >= 0)
    {
        return parsedFixedPrice;
    }

    logger.LogWarning("Ignoring invalid --fixed-price value: {Value}", fixedPriceInput);
    return null;
}

static string? ExtractStoreCategoryId(IEnumerable<string> args)
{
    var argList = args.ToList();
    for (var i = 0; i < argList.Count; i++)
    {
        var arg = argList[i];
        if (arg.Equals("--store-category-id", StringComparison.OrdinalIgnoreCase) && i + 1 < argList.Count)
        {
            return argList[++i];
        }

        if (arg.StartsWith("--store-category-id=", StringComparison.OrdinalIgnoreCase))
        {
            return arg.Substring("--store-category-id=".Length);
        }
    }

    return null;
}

static string FormatFiltersForLog(IReadOnlyDictionary<string, string> filters)
{
    if (filters.Count == 0)
    {
        return "(none)";
    }

    return string.Join(", ", filters.Select(kvp => $"{kvp.Key}={kvp.Value}"));
}

static string ExtractSimpleProductId(Uri uri)
{
    var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
    return segments.Length == 0 ? string.Empty : segments[^1];
}

static async Task<string> RunPythonScriptAsync(string script, IEnumerable<string> scriptArguments, ILogger logger)
{
    var pythonExe = Environment.GetEnvironmentVariable("TAPSI_PYTHON_PATH");
    if (string.IsNullOrWhiteSpace(pythonExe))
    {
        pythonExe = "python";
    }

    var workingDirectory = Directory.GetCurrentDirectory();
    var scriptFullPath = Path.Combine(workingDirectory, script);
    if (!File.Exists(scriptFullPath))
    {
        var fallbackDirectory = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", ".."));
        var fallbackFullPath = Path.Combine(fallbackDirectory, script);
        if (File.Exists(fallbackFullPath))
        {
            logger.LogInformation(
                "Script {Script} not found in current directory {CurrentDir}. Using fallback directory {FallbackDir}.",
                script,
                workingDirectory,
                fallbackDirectory);
            workingDirectory = fallbackDirectory;
            scriptFullPath = fallbackFullPath;
        }
    }

    if (!File.Exists(scriptFullPath))
    {
        throw new FileNotFoundException($"Script '{script}' not found. Checked directory: {workingDirectory}");
    }

    var argumentList = scriptArguments.ToList();
    var startInfo = new ProcessStartInfo
    {
        FileName = pythonExe,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        CreateNoWindow = true,
        WorkingDirectory = workingDirectory
    };

    startInfo.ArgumentList.Add(script);
    foreach (var argument in argumentList)
    {
        startInfo.ArgumentList.Add(argument);
    }

    var formattedArgs = string.Join(" ", startInfo.ArgumentList.Select(FormatArgForLog));
    logger.LogInformation(
        "Launching {Script} via: {PythonExe} {Args} (cwd={Cwd})",
        script,
        startInfo.FileName,
        formattedArgs,
        workingDirectory);

    using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };

    var stdoutBuilder = new StringBuilder();
    var stderrBuilder = new StringBuilder();

    process.OutputDataReceived += (_, e) =>
    {
        if (e.Data != null)
        {
            stdoutBuilder.AppendLine(e.Data);
        }
    };

    process.ErrorDataReceived += (_, e) =>
    {
        if (e.Data != null)
        {
            stderrBuilder.AppendLine(e.Data);
        }
    };

    if (!process.Start())
    {
        throw new InvalidOperationException($"Unable to start script {script}.");
    }

    process.BeginOutputReadLine();
    process.BeginErrorReadLine();

    const int timeoutMs = 60_000;
    var waitForExitTask = process.WaitForExitAsync();
    var completedTask = await Task.WhenAny(waitForExitTask, Task.Delay(timeoutMs));
    var timedOut = completedTask != waitForExitTask;

    if (timedOut)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception killEx)
        {
            logger.LogWarning(killEx, "Failed to kill {Script} process after timeout.", script);
        }

        var partialStderr = stderrBuilder.ToString();
        logger.LogError(
            "{Script} timed out after {TimeoutMs} ms. Partial stderr:\n{Stderr}",
            script,
            timeoutMs,
            partialStderr);

        throw new TimeoutException($"{script} timed out after {timeoutMs} ms.");
    }

    await waitForExitTask;
    process.WaitForExit();

    var stdout = stdoutBuilder.ToString().Trim();
    var stderr = stderrBuilder.ToString().Trim();
    var exitCode = process.ExitCode;

    logger.LogInformation("{Script} exited with code {ExitCode}.", script, exitCode);
    if (!string.IsNullOrWhiteSpace(stderr))
    {
        logger.LogInformation("{Script} stderr:\n{Stderr}", script, stderr);
    }

    if (exitCode != 0)
    {
        throw new InvalidOperationException($"{script} failed with exit code {exitCode}. stderr:\n{stderr}");
    }

    if (string.IsNullOrWhiteSpace(stdout))
    {
        throw new InvalidOperationException($"{script} produced no stdout (expected a single JSON object).");
    }

    var lines = stdout.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
    var jsonLine = lines[^1].Trim();

    logger.LogInformation("{Script} stdout JSON:\n{Json}", script, jsonLine);

    return jsonLine;
}

static string SanitizeBearerToken(string? token)
{
    if (string.IsNullOrWhiteSpace(token))
    {
        return string.Empty;
    }

    var trimmed = token.Trim().Trim('{', '}');
    const string bearerPrefix = "Bearer ";
    if (trimmed.StartsWith(bearerPrefix, StringComparison.OrdinalIgnoreCase))
    {
        return trimmed.Substring(bearerPrefix.Length).Trim();
    }

    return trimmed;
}

static string FormatArgForLog(string arg) => arg.Any(char.IsWhiteSpace) ? $"\"{arg}\"" : arg;

internal sealed class ProductVariant
{
    [JsonPropertyName("colorName")]
    public string? ColorName { get; init; }
}

internal sealed record ProductInfo
{
    [JsonPropertyName("hsin")]
    public string? Hsin { get; init; }

    [JsonPropertyName("store_id")]
    public string? StoreIdSnake { get; init; }

    [JsonPropertyName("storeId")]
    public string? StoreIdCamel { get; init; }

    [JsonIgnore]
    public string? StoreId => StoreIdCamel ?? StoreIdSnake;

    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("final_price_toman")]
    public long? FinalPriceSnake { get; init; }

    [JsonPropertyName("finalPrice")]
    public long? FinalPriceCamel { get; init; }

    [JsonIgnore]
    public long? FinalPrice => FinalPriceCamel ?? FinalPriceSnake;

    [JsonPropertyName("priceText")]
    public string? PriceText { get; init; }

    [JsonPropertyName("originalPriceText")]
    public string? OriginalPriceText { get; init; }

    [JsonPropertyName("originalPrice")]
    public long? OriginalPrice { get; init; }

    [JsonPropertyName("image_url")]
    public string? ImageUrlSnake { get; init; }

    [JsonPropertyName("imageUrl")]
    public string? ImageUrlCamel { get; init; }

    [JsonIgnore]
    public string? ImageUrl => ImageUrlCamel ?? ImageUrlSnake;

    [JsonPropertyName("url")]
    public string? SourceUrl { get; init; }

    [JsonPropertyName("variants")]
    public List<ProductVariant>? Variants { get; init; }
}

internal sealed class SellUrlProductCategory
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }
}

internal sealed class SellUrlProduct
{
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("defaultImage")]
    public string? DefaultImage { get; init; }

    [JsonPropertyName("finalPrice")]
    public long? FinalPrice { get; init; }

    [JsonPropertyName("category")]
    public SellUrlProductCategory? Category { get; init; }
}
