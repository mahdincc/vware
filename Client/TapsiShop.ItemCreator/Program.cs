using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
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

var tapsiSettings = new TapsiShopSettings();
builder.Configuration.GetSection("TapsiShop").Bind(tapsiSettings);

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
string? fixedPriceInput = null;
long? fixedPriceOverride = null;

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
    else if (arg.Equals("--fixed-price", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
    {
        fixedPriceInput = args[++i];
    }
    else if (arg.StartsWith("--fixed-price=", StringComparison.OrdinalIgnoreCase))
    {
        fixedPriceInput = arg.Substring("--fixed-price=".Length);
    }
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

if (string.IsNullOrWhiteSpace(tapsiSettings.StoreId))
{
    const string missingStoreMessage = "TapsiShop StoreId is not configured. Please set TapsiShop:StoreId in appsettings.json or environment.";
    logger.LogError(missingStoreMessage);
    Console.WriteLine(missingStoreMessage);
    Environment.Exit(1);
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
    sourceItems.AddRange(await CreateItemsFromPublicLinkAsync(publicLink, logger, tapsiSettings, fixedPriceOverride));
    logger.LogInformation("Using public link mode.");
}
else if (!string.IsNullOrWhiteSpace(searchUrl))
{
    if (!string.IsNullOrWhiteSpace(singleLink) || !string.IsNullOrWhiteSpace(linksFile))
    {
        logger.LogWarning("--search-url overrides --link and --links-file inputs.");
    }

    logger.LogInformation("Launching fetch_search_results.py...");
    sourceItems.AddRange(await CreateItemsFromSearchUrlAsync(searchUrl, logger, tapsiSettings, fixedPriceOverride));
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
    TapsiShopSettings tapsiSettings,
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

    var chosenPrice = ResolvePrice(info, tapsiSettings, fixedPriceOverride, logger);

    logger.LogInformation(
        "Parsed item from scraper: HSIN={Hsin}, ConfigStoreId={StoreId}, FinalPrice={FinalPrice}, Name={Name}",
        info.Hsin,
        tapsiSettings.StoreId,
        chosenPrice,
        info.Name);

    var items = BuildVariantItems(info, chosenPrice, logger);
    logger.LogInformation("Prepared {Count} item(s) for HSIN={Hsin}.", items.Count, info.Hsin);
    return items;
}

static long ResolvePrice(ProductInfo info, TapsiShopSettings tapsiSettings, long? fixedPriceOverride, ILogger logger)
{
    if (fixedPriceOverride.HasValue)
    {
        logger.LogInformation("Using fixed price override: {Price}", fixedPriceOverride.Value);
        return fixedPriceOverride.Value;
    }

    if (tapsiSettings.DefaultPrice > 0)
    {
        logger.LogInformation("Using default configured price: {Price}", tapsiSettings.DefaultPrice);
        return tapsiSettings.DefaultPrice;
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
    TapsiShopSettings tapsiSettings,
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

        var chosenPrice = ResolvePrice(product, tapsiSettings, fixedPriceOverride, logger);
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

public class TapsiShopSettings
{
    public string StoreId { get; set; } = string.Empty;

    public long DefaultPrice { get; set; } = 0;
}
