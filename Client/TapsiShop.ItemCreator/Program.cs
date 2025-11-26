using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using TapsiShop.ItemCreator.Models;
using TapsiShop.ItemCreator.Services;

var builder = Host.CreateApplicationBuilder(args);

builder.Configuration
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
    .AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: true)
    .AddEnvironmentVariables();

builder.Services.Configure<TapsiShopOptions>(builder.Configuration.GetSection("TapsiShop"));
builder.Services.AddSingleton(provider =>
{
    var configuration = provider.GetRequiredService<IConfiguration>();
    var items = configuration.GetSection("Items").Get<List<TapsiCreateSourceItem>>() ?? new List<TapsiCreateSourceItem>();
    return items;
});

builder.Services.AddHttpClient<TapsiTapsiApiClient>((provider, client) =>
{
    var options = provider.GetRequiredService<IOptions<TapsiShopOptions>>().Value;
    if (!string.IsNullOrWhiteSpace(options.BaseUrl))
    {
        client.BaseAddress = new Uri(options.BaseUrl);
    }
});

builder.Services.AddSingleton<TapsiItemCreatorService>();

using var host = builder.Build();

var items = host.Services.GetRequiredService<List<TapsiCreateSourceItem>>();

if (items.Count == 0)
{
    Console.WriteLine("No items found in configuration. Please populate the Items section in appsettings.json.");
    return;
}

var creator = host.Services.GetRequiredService<TapsiItemCreatorService>();

var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("TapsiShop.ItemCreator");

logger.LogInformation("Starting TapsiShop item creation for {Count} item(s).", items.Count);

await creator.CreateAsync(items);

logger.LogInformation("Finished processing.");
