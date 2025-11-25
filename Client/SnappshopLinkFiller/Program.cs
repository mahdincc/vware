/*
 * Auth wiring (Codex): Default AuthMode is TokenThenOtp so SnappshopLinkFiller first uses the configured token and, on access-denied, falls back to interactive OTP via ISnappShopAuthProvider (token/otp/composite providers in VWare.SnappShop.Client). OTP prompts will appear during manual/normal runs when login is required; user must complete them. Google Sheets and pricing logic remain unchanged.
 */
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
        AutomationBaseUrl = settings.SnappshopAutomationBaseUrl,
        Token = settings.SnappshopToken,
        VendorId = settings.SnappshopVendorId,
        ShopCode = settings.SnappshopShopCode,
        UserAgent = settings.SnappshopUserAgent,
        NameInSnappShop = settings.SnappshopNameInSnappShop,
        AuthMode = settings.AuthMode,
        OtpPhoneNumber = settings.SnappshopOtpPhoneNumber
    };
});
services.AddSingleton<ISnappShopAuthProvider>(sp =>
{
    var opts = sp.GetRequiredService<SnappShopClientOptions>();
    return opts.AuthMode switch
    {
        SnappShopAuthMode.OtpOnly => new SnappShopOtpAuthProvider(opts),
        SnappShopAuthMode.TokenThenOtp => new SnappShopCompositeAuthProvider(
            new SnappShopTokenAuthProvider(opts),
            new SnappShopOtpAuthProvider(opts)),
        _ => new SnappShopTokenAuthProvider(opts),
    };
});
services.AddSingleton<ISnappShopClient, SnappShopClient>();
services.AddSingleton<IGoogleSheetService, GoogleSheetService>();
services.AddSingleton<ISnappshopScraper, SnappshopScraper>();

var serviceProvider = services.BuildServiceProvider();

var settings = serviceProvider.GetRequiredService<AppSettings>();
Console.WriteLine($"[SnappshopLinkFiller] SnappShop AuthMode = {settings.AuthMode}");

if (args.Length == 1 && args[0].StartsWith("https://seller.snappshop.ir/inventory/edit-product/", StringComparison.OrdinalIgnoreCase))
{
    var client = serviceProvider.GetRequiredService<ISnappShopClient>();
    var editUrl = args[0];

    Console.WriteLine($"[TEST] Calling GetPublicProductLinkByEditUrlAsync for: {editUrl}");

    try
    {
        var publicUrl = await client.GetPublicProductLinkByEditUrlAsync(editUrl);

        Console.WriteLine(publicUrl is null
            ? "[TEST] No public product URL returned (null)."
            : $"[TEST] Public product URL: {publicUrl}");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[TEST] Exception from GetPublicProductLinkByEditUrlAsync: {ex}");
    }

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
/*
 * SnappshopLinkFiller flow review (Codex):
 * - Verified GoogleSheetService reads "Robot - Data Model" (A2:M), maps L (index 11) for edit link and M (index 12) for public link, filters rows with L set and M empty, and writes back to M{rowId}.
 * - Normal mode now loops only over rows needing a public link, uses ISnappShopClient via ISnappshopScraper to resolve the public URL from the edit URL, and writes it to column M with throttling.
 * - Manual test mode (single edit-url arg) calls GetPublicProductLinkByEditUrlAsync and logs parsing/admin API/public URL results; catches and prints exceptions.
 * - SnappShopClient parses /inventory/edit-product/{key}, calls SnappShopAdmin ProductInfo with token/vendor/shop from options, logs steps, and normalizes the returned Url to https://snappshop.ir/product/... when relative.
 * - Auth/config reuse: SnappshopLinkFiller passes BaseUrl/Token/Vendor/ShopCode into SnappShopClientOptions, aligning with VWare.SnappShop.Service token-based SnappShopAdmin usage (no HTML scraping or OTP here).
 * - Default BaseUrl kept at https://apix.snappshop.ir (same as SnappShopAdmin defaults); override via AppSettings as needed.
 * - Example manual test: dotnet run -- "https://seller.snappshop.ir/inventory/edit-product/1mjBxM"
 */
