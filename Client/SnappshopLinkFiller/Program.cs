using SnappshopLinkFiller.Config;
using SnappshopLinkFiller.Services;
using VWare.SnappShop.Client;
using Microsoft.Extensions.DependencyInjection;

Console.WriteLine("Snappshop Link Filler starting...");

var services = new ServiceCollection();

services.AddSingleton<AppSettings>();
services.AddSingleton<SnappShopClientOptions>(sp =>
{
    var settings = sp.GetRequiredService<AppSettings>();
    return new SnappShopClientOptions
    {
        BaseUrl = settings.SnappshopBaseUrl,
        Token = settings.SnappshopToken,
        VendorId = settings.SnappshopVendorId,
        ShopCode = settings.SnappshopShopCode
    };
});
services.AddSingleton<ISnappShopClient, SnappShopClient>();
services.AddSingleton<IGoogleSheetService, GoogleSheetService>();
services.AddSingleton<ISnappshopScraper, SnappshopScraper>();

var serviceProvider = services.BuildServiceProvider();

if (args.Length == 1 && args[0].StartsWith("https://seller.snappshop.ir/inventory/edit-product/", StringComparison.OrdinalIgnoreCase))
{
    var client = serviceProvider.GetRequiredService<ISnappShopClient>();
    var editUrl = args[0];

    Console.WriteLine($"[TEST] Calling GetPublicProductLinkByEditUrlAsync for: {editUrl}");

    var publicUrl = await client.GetPublicProductLinkByEditUrlAsync(editUrl);

    Console.WriteLine(publicUrl is null
        ? "[TEST] No public product URL returned (null)."
        : $"[TEST] Public product URL: {publicUrl}");

    // Example manual test:
    // dotnet run -- "https://seller.snappshop.ir/inventory/edit-product/1mjBxM"
    return;
}

var sheetService = serviceProvider.GetRequiredService<IGoogleSheetService>();
var scraperService = serviceProvider.GetRequiredService<ISnappshopScraper>();

Console.WriteLine("Reading rows needing Snappshop link...");

var rows = await sheetService.GetRowsNeedingSnappshopLinkAsync();

Console.WriteLine($"Found {rows.Count} rows where column L is set and column M is empty.");

foreach (var row in rows)
{
    if (string.IsNullOrWhiteSpace(row.SnappshopEditLink))
    {
        continue;
    }

    Console.WriteLine($"Processing row {row.RowId} with edit link: {row.SnappshopEditLink}");

    var publicLink = await scraperService.ExtractProductPublicLinkAsync(row.SnappshopEditLink);

    if (string.IsNullOrWhiteSpace(publicLink))
    {
        Console.WriteLine($"  [WARN] Could not extract public product link for row {row.RowId}.");
        continue;
    }

    Console.WriteLine($"  [OK] Found public product link: {publicLink}");
    await sheetService.UpdateSnappshopLinkAsync(row.RowId, publicLink);

    // Be gentle with remote server
    await Task.Delay(1500);
}

Console.WriteLine("All rows processed.");
