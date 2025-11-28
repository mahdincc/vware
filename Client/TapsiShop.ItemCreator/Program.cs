using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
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
    .AddEnvironmentVariables();

builder.Services.Configure<TapsiShopOptions>(builder.Configuration.GetSection("TapsiShop"));
builder.Services.Configure<LinkInputOptions>(builder.Configuration.GetSection("LinkInput"));

builder.Services.AddHttpClient<TapsiTapsiApiClient>((provider, client) =>
{
    var options = provider.GetRequiredService<IOptions<TapsiShopOptions>>().Value;
    if (!string.IsNullOrWhiteSpace(options.BaseUrl))
    {
        client.BaseAddress = new Uri(options.BaseUrl);
    }
})
.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
{
    // Intentionally bypass SSL certificate validation for this internal tool.
    ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
});

builder.Services.AddSingleton<TapsiItemCreatorService>();
builder.Services.AddSingleton<LinkSourceItemProvider>();

using var host = builder.Build();

var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("TapsiShop.ItemCreator");
var linkProvider = host.Services.GetRequiredService<LinkSourceItemProvider>();
var creator = host.Services.GetRequiredService<TapsiItemCreatorService>();

string? singleLink = null;
string? linksFile = null;
string? publicLink = null;
string? searchUrl = null;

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
        searchUrl = args[++i];
    }
    else if (arg.StartsWith("--search-url=", StringComparison.OrdinalIgnoreCase))
    {
        searchUrl = arg.Substring("--search-url=".Length);
    }
}

var sourceItems = new List<TapsiCreateSourceItem>();
var productDetailFailures = new List<ProductDetailFailure>();

if (!string.IsNullOrWhiteSpace(publicLink))
{
    if (!string.IsNullOrWhiteSpace(searchUrl))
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
    sourceItems.Add(await CreateItemFromPublicLinkAsync(publicLink, logger));
    logger.LogInformation("Using public link mode.");
}
else if (!string.IsNullOrWhiteSpace(searchUrl))
{
    if (!string.IsNullOrWhiteSpace(singleLink) || !string.IsNullOrWhiteSpace(linksFile))
    {
        logger.LogWarning("--search-url overrides --link and --links-file inputs.");
    }

    logger.LogInformation("Launching fetch_search_results.py...");
    sourceItems.AddRange(await CreateItemsFromSearchUrlAsync(searchUrl, logger));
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

static async Task<TapsiCreateSourceItem> CreateItemFromPublicLinkAsync(string publicLink, ILogger logger)
{
    var output = await RunPythonScriptAsync("fetch_product_info.py", new[] { "--url", publicLink, "--headless" }, logger);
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

    if (info == null || string.IsNullOrWhiteSpace(info.Hsin) || string.IsNullOrWhiteSpace(info.StoreId))
    {
        const string message = "Invalid product data returned by scraper (missing HSIN or StoreId).";
        logger.LogError(message);
        Console.WriteLine(message);
        Environment.Exit(1);
        throw new InvalidOperationException(message);
    }

    logger.LogInformation(
        "Parsed item from scraper: HSIN={Hsin}, StoreId={StoreId}, FinalPrice={FinalPrice}, Name={Name}",
        info.Hsin,
        info.StoreId,
        info.FinalPrice,
        info.Name);

    var item = new TapsiCreateSourceItem
    {
        SourceSimpleProductId = info.Hsin,
        BaseFinalPrice = info.FinalPrice ?? 0
    };

    logger.LogInformation("Parsed item: HSIN={Hsin}, FinalPrice={Price}", info.Hsin, info.FinalPrice ?? 0);
    return item;
}

static async Task<List<TapsiCreateSourceItem>> CreateItemsFromSearchUrlAsync(string searchUrl, ILogger logger)
{
    var output = await RunPythonScriptAsync("fetch_search_results.py", new[] { "--url", searchUrl, "--headless" }, logger);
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
        .Where(p => !string.IsNullOrWhiteSpace(p.Hsin) && !string.IsNullOrWhiteSpace(p.StoreId))
        .ToList();

    var hsins = validProducts.Select(p => p.Hsin!).Distinct().ToList();
    if (hsins.Count > 0)
    {
        logger.LogInformation("Creating items for: HSIN {Hsins}", string.Join(", ", hsins));
    }

    var items = new List<TapsiCreateSourceItem>();
    foreach (var product in validProducts)
    {
        var item = new TapsiCreateSourceItem
        {
            SourceSimpleProductId = product.Hsin!,
            BaseFinalPrice = product.FinalPrice ?? 0
        };

        items.Add(item);
        logger.LogInformation("Parsed item: HSIN={Hsin}, StoreId={StoreId}, FinalPrice={Price}", product.Hsin, product.StoreId, product.FinalPriceToman ?? 0);
    }

    return items;
}

static async Task<string> RunPythonScriptAsync(string script, IEnumerable<string> scriptArguments, ILogger logger)
{
    var startInfo = new ProcessStartInfo
    {
        FileName = "python",
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        CreateNoWindow = true,
        WorkingDirectory = Directory.GetCurrentDirectory()
    };

    startInfo.ArgumentList.Add(script);
    foreach (var argument in scriptArguments)
    {
        startInfo.ArgumentList.Add(argument);
    }

    try
    {
        using var process = Process.Start(startInfo);
        if (process == null)
        {
            throw new InvalidOperationException($"Unable to start script {script}.");
        }

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        await Task.WhenAll(stdoutTask, stderrTask);
        await process.WaitForExitAsync();

        if (process.ExitCode != 0)
        {
            var stderr = stderrTask.Result;
            throw new InvalidOperationException($"Script '{script}' exited with code {process.ExitCode}: {stderr}");
        }

        return stdoutTask.Result;
    }
    catch (Win32Exception ex)
    {
        const string message = "Python not found or script failed";
        logger.LogError(ex, message);
        Console.WriteLine(message);
        Environment.Exit(1);
        throw;
    }
    catch (InvalidOperationException ex)
    {
        const string message = "Python not found or script failed";
        logger.LogError(ex, message);
        Console.WriteLine(message);
        Environment.Exit(1);
        throw;
    }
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

    [JsonPropertyName("image_url")]
    public string? ImageUrlSnake { get; init; }

    [JsonPropertyName("imageUrl")]
    public string? ImageUrlCamel { get; init; }

    [JsonIgnore]
    public string? ImageUrl => ImageUrlCamel ?? ImageUrlSnake;

    [JsonPropertyName("url")]
    public string? SourceUrl { get; init; }
}
