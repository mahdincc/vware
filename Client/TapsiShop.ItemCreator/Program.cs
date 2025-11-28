using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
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

string? singleLink = null;
string? linksFile = null;

for (var i = 0; i < args.Length; i++)
{
    var arg = args[i];
    if (arg == "--link" && i + 1 < args.Length)
    {
        singleLink = args[++i];
    }
    else if (arg == "--links-file" && i + 1 < args.Length)
    {
        linksFile = args[++i];
    }
}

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

if (linkResult.Items.Count == 0)
{
    const string noItemsMessage = "No valid source items could be resolved from the supplied links. Check logs for parsing or network/API errors.";
    logger.LogError(noItemsMessage);
    Console.WriteLine(noItemsMessage);
    Environment.Exit(1);
}

var creator = host.Services.GetRequiredService<TapsiItemCreatorService>();

logger.LogInformation("Starting TapsiShop item creation for {Count} item(s).", linkResult.Items.Count);

var success = await creator.CreateAsync(linkResult.Items, linkResult.ProductDetailFailures);

logger.LogInformation("Finished processing.");

if (!success)
{
    Environment.Exit(1);
}
