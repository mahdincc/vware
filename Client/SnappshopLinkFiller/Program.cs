/*
 * Auth wiring (Codex): Default AuthMode is TokenThenOtp so SnappshopLinkFiller first uses the configured token and, on access-denied, falls back to interactive OTP via ISnappShopAuthProvider (token/otp/composite providers in VWare.SnappShop.Client). OTP prompts will appear during manual/normal runs when login is required; user must complete them. Google Sheets and pricing logic remain unchanged.
 */
using SnappshopLinkFiller.Config;
using SnappshopLinkFiller.Models;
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
services.AddSingleton<ISnappshopPanelSyncService, SnappshopPanelSyncService>();

var serviceProvider = services.BuildServiceProvider();

var settings = serviceProvider.GetRequiredService<AppSettings>();
Console.WriteLine($"[SnappshopLinkFiller] SnappShop AuthMode = {settings.AuthMode}");
Console.WriteLine($"[SnappshopLinkFiller] Panel sync enabled = {settings.EnablePanelToSheetSync}, dry run = {settings.PanelToSheetDryRun}");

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
var panelSyncService = serviceProvider.GetRequiredService<ISnappshopPanelSyncService>();

PanelSyncResult? panelSyncResult = null;
string? panelSyncError = null;
var runTimestamp = DateTimeOffset.UtcNow;

if (settings.EnablePanelToSheetSync)
{
    Console.WriteLine("[SnappshopLinkFiller] Syncing panel products into sheet...");
    try
    {
        panelSyncResult = await panelSyncService.SyncMissingProductsAsync();
        if (!string.IsNullOrWhiteSpace(panelSyncResult.ErrorSummary))
        {
            panelSyncError = panelSyncResult.ErrorSummary;
        }

        Console.WriteLine(
            $"[SnappshopLinkFiller] Panel totals: fetched={panelSyncResult.PanelTotal}, unique={panelSyncResult.PanelUnique}, " +
            $"sheet-ids={panelSyncResult.SheetUniqueIds}, missing={panelSyncResult.MissingCount}, appended={panelSyncResult.AppendedCount}, dry-run={panelSyncResult.DryRun}");
    }
    catch (Exception ex)
    {
        panelSyncError = ex.Message;
        Console.WriteLine($"[SnappshopLinkFiller] [ERROR] Panel sync failed: {ex}");
    }
}
else
{
    Console.WriteLine("[SnappshopLinkFiller] Panel-to-sheet sync disabled.");
}

Console.WriteLine("Reading rows needing Snappshop link...");

var rows = await sheetService.GetRowsNeedingSnappshopLinkAsync();

Console.WriteLine($"Found {rows.Count} rows where column I (edit link) is set and column J (public link) is empty.");

var processed = 0;
var succeeded = 0;
var failed = 0;

foreach (var row in rows)
{
    if (string.IsNullOrWhiteSpace(row.SnappshopEditLink))
    {
        continue;
    }

    processed++;
    Console.WriteLine($"Processing row {row.RowId} with edit link: {row.SnappshopEditLink}");

    try
    {
        var publicLink = await scraperService.ExtractProductPublicLinkAsync(row.SnappshopEditLink);

        if (string.IsNullOrWhiteSpace(publicLink))
        {
            failed++;
            Console.WriteLine($"  [WARN] Could not extract public product link for row {row.RowId}.");
            continue;
        }

        Console.WriteLine($"  [OK] Found public product link: {publicLink}");
        await sheetService.UpdateSnappshopLinkAsync(row.RowId, publicLink);
        succeeded++;
    }
    catch (Exception ex)
    {
        failed++;
        Console.WriteLine($"  [ERROR] Failed to process row {row.RowId}: {ex}");
    }
    finally
    {
        // Be gentle with remote server
        await Task.Delay(1500);
    }
}

Console.WriteLine($"[SnappshopLinkFiller] Public link fill summary: processed={processed}, success={succeeded}, failed={failed}.");

if (settings.EnableNewItemsSheet && panelSyncResult != null && panelSyncResult.MissingRows.Count > 0)
{
    var newItemRows = panelSyncResult.MissingRows
        .Select(row => (IList<object>)new List<object>
        {
            runTimestamp.ToString("yyyy-MM-dd HH:mm:ss"),
            row.SnappshopId,
            row.SnappshopProductCode ?? string.Empty,
            row.SnappshopName ?? string.Empty,
            row.Category,
            row.Brand,
            row.SnappshopColor,
            row.SnappshopGuarantee
        })
        .ToList();

    try
    {
        await sheetService.AppendRowsToSheetAsync(settings.NewItemsSheetName, newItemRows);
        Console.WriteLine($"[SnappshopLinkFiller] New items log appended to {settings.NewItemsSheetName}.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[SnappshopLinkFiller] [WARN] Failed to append new items log: {ex}");
    }
}

if (settings.EnableSyncLogSheet)
{
    var vendorId = settings.SnappshopVendorId ?? settings.SnappshopShopCode ?? string.Empty;
    var logEntry = new SyncLogEntry
    {
        Timestamp = runTimestamp,
        VendorId = vendorId,
        PanelTotal = panelSyncResult?.PanelTotal ?? 0,
        SheetUniqueIds = panelSyncResult?.SheetUniqueIds ?? 0,
        MissingDetected = panelSyncResult?.MissingCount ?? 0,
        Appended = panelSyncResult?.AppendedCount ?? 0,
        PublicLinkFilled = succeeded,
        PublicLinkFailures = failed,
        ErrorSummary = panelSyncError
    };

    try
    {
        await sheetService.AppendRowsToSheetAsync(settings.SyncLogSheetName, new List<IList<object>> { logEntry.ToSheetRow() });
        Console.WriteLine($"[SnappshopLinkFiller] Sync log appended to {settings.SyncLogSheetName}.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[SnappshopLinkFiller] [WARN] Failed to append sync log: {ex}");
    }
}

Console.WriteLine("All rows processed.");
/*
 * SnappshopLinkFiller flow review (Codex):
 * - GoogleSheetService reads "Robot - Data Model" (A2:L), maps I (index 8) for edit link and J (index 9) for public link, filters rows with I set and J empty, and writes back to J{rowId}.
 * - Normal mode first syncs missing panel products into the sheet (C-L), then fills public links for rows with edit link set and public link missing.
 * - Manual test mode (single edit-url arg) calls GetPublicProductLinkByEditUrlAsync and logs parsing/admin API/public URL results; catches and prints exceptions.
 * - SnappShopClient parses /inventory/edit-product/{key}, calls SnappShopAdmin ProductInfo with token/vendor/shop from options, logs steps, and normalizes the returned Url to https://snappshop.ir/product/... when relative.
 * - Auth/config reuse: SnappshopLinkFiller passes BaseUrl/Token/Vendor/ShopCode into SnappShopClientOptions, aligning with VWare.SnappShop.Service token-based SnappShopAdmin usage (no HTML scraping or OTP here).
 * - Default BaseUrl kept at https://apix.snappshop.ir (same as SnappShopAdmin defaults); override via AppSettings as needed.
 * - Example manual test: dotnet run -- "https://seller.snappshop.ir/inventory/edit-product/1mjBxM"
 */
