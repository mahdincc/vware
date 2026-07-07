using Application.Persistence;
using Domains;
using Domains.Models.Calculator;
using Microsoft.Extensions.Options;
using Serilog;
using VWare.Calculator.Service.Base;
using VWare.Calculator.Service.Infrastructure.Time;
using VWare.SnappShop.Client;

namespace VWare.Calculator.Service.Infrastructure;

/// <summary>
/// Service responsible for synchronizing SnappShop products from the vendor API to the local database.
/// Extracted from Core.cs to improve maintainability and testability.
/// </summary>
public class SnappShopProductSyncService : BaseClass
{
    private static readonly Serilog.ILogger _logger = Log.ForContext<SnappShopProductSyncService>();

    private readonly DbService _dbService;
    private readonly ISnappShopClient _snappShopClient;
    private readonly IAppClock _clock;
    private readonly IOptionsMonitor<SettingsModel> _settingsMonitor;

    public SnappShopProductSyncService(
        DbService dbService,
        ISnappShopClient snappShopClient,
        IAppClock clock,
        IOptionsMonitor<SettingsModel> settingsMonitor)
    {
        _dbService = dbService ?? throw new ArgumentNullException(nameof(dbService));
        _snappShopClient = snappShopClient ?? throw new ArgumentNullException(nameof(snappShopClient));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _settingsMonitor = settingsMonitor ?? throw new ArgumentNullException(nameof(settingsMonitor));
    }

    /// <summary>
    /// Syncs products from SnappShop automation API to database.
    /// Uses ISnappShopClient.GetVendorProductsAsync() which fetches all products for the vendor.
    /// </summary>
    public async Task<bool> SyncSnappShopProductsToDBAsync()
    {
        var settings = _settingsMonitor.CurrentValue;
        string shopCode = settings.Calculator.SnappShop.ShopCode;

        _logger.Information("{Method}: [Sync] Using automation API (VendorId/ShopCode: {ShopCode})", GetThis(), shopCode);
        _logger.Information("{Method}: [Sync] Fetching products from SnappShop...", GetThis());

        List<string> errorList = new();
        DbContextScope? dbScope = null;
        var allVendorProducts = new List<VendorProduct>();

        try
        {
            // Fetch all pages from automation API
            int page = 1;
            int totalPages = 1;

            while (page <= totalPages)
            {
                _logger.Information("{Method}: [Sync] Fetching page {Page}...", GetThis(), page);
                var result = await _snappShopClient.GetVendorProductsAsync(shopCode, page);

                if (result.Products.Count == 0 && page == 1)
                {
                    _logger.Error("{Method}: [Sync] No products returned from API. Token may be expired.", GetThis());
                    return false;
                }

                allVendorProducts.AddRange(result.Products);
                totalPages = result.TotalPages;

                _logger.Information("{Method}: [Sync] Page {Page}/{TotalPages}: {Count} products", GetThis(), page, totalPages, result.Products.Count);

                if (result.Products.Count < 20 || page >= totalPages)
                    break;

                page++;
                await Task.Delay(500); // Rate limiting
            }

            _logger.Information("{Method}: [Sync] Total products fetched: {Count}", GetThis(), allVendorProducts.Count);

            if (allVendorProducts.Count == 0)
            {
                _logger.Warning("{Method}: [Sync] No products to sync.", GetThis());
                return false;
            }

            // Upsert to database
            dbScope = _dbService.CreateDbContext();
            var dbContext = dbScope.Context;
            var existingProducts = dbContext.SnappShopProducts
                .ToList()
                .ToDictionary(p => p.UniqId, p => p);

            int insertCount = 0;
            int updateCount = 0;

            foreach (var product in allVendorProducts)
            {
                try
                {
                    var color = product.GetColorValue();
                    var publicUrl = product.GetPublicUrl();

                    // Handle required fields with defaults for NULL values
                    var productId = product.Id;
                    var productNumber = product.ProductNumber ?? 0;
                    var parentProductId = productId; // Use own ID as parent if not available
                    var link = publicUrl ?? $"https://snappshop.ir/product/{productId}";
                    var categoryId = product.Category?.Id ?? "unknown";
                    var categoryTitle = product.Category?.Title ?? "Unknown";

                    if (existingProducts.TryGetValue(product.Id, out var existing))
                    {
                        // Update existing
                        existing.Title = product.Title ?? "";
                        existing.TitleEn = product.TitleEn;
                        existing.ProductId = productId;
                        existing.ProductNumber = productNumber;
                        existing.ParentProductId = existing.ParentProductId ?? parentProductId; // Keep existing parent if available
                        existing.Sku = product.Sku;
                        existing.Link = link;
                        existing.CategoryId = categoryId;
                        existing.CategoryTitle = categoryTitle;
                        existing.WarrantyId = product.Warranty?.Id;
                        existing.WarrantyTitle = product.Warranty?.Title;
                        existing.Color = color;
                        existing.IsActive = true;
                        updateCount++;
                    }
                    else
                    {
                        // Insert new
                        var snappShopProduct = new SnappShopProduct
                        {
                            UniqId = productId,
                            Title = product.Title ?? "",
                            TitleEn = product.TitleEn,
                            ProductId = productId,
                            ProductNumber = productNumber,
                            ParentProductId = parentProductId,
                            Sku = product.Sku,
                            Link = link,
                            CategoryId = categoryId,
                            CategoryTitle = categoryTitle,
                            WarrantyId = product.Warranty?.Id,
                            WarrantyTitle = product.Warranty?.Title,
                            Color = color,
                            IsActive = true,
                            ShopCode = shopCode
                        };
                        dbContext.SnappShopProducts.Add(snappShopProduct);
                        existingProducts[snappShopProduct.UniqId] = snappShopProduct;
                        insertCount++;
                    }
                }
                catch (Exception ex)
                {
                    string err = $"Error processing product {product.Id}: {GetAllErrorMessages(ex)}";
                    _logger.Error("{Method}: [Sync] {Error}", GetThis(), err);
                    errorList.Add(err);
                }
            }

            await dbContext.SaveChangesAsync();

            _logger.Information("{Method}: [Sync] Completed: {InsertCount} inserted, {UpdateCount} updated", GetThis(), insertCount, updateCount);
        }
        catch (Exception ex)
        {
            string err = $"Error in {GetThis()}: {GetAllErrorMessages(ex)}";
            _logger.Error("{Method}: [Sync] {Error}", GetThis(), err);
            errorList.Add(err);
            return false;
        }
        finally
        {
            dbScope?.Dispose();
        }

        if (errorList.Count > 0)
        {
            Directory.CreateDirectory(@"C:\Logs\");
            string fileName = $"{_clock.FormatTehran(_clock.TehranNow, "yyyyMMdd-HHmmss")}-sync-errors.txt";
            File.WriteAllLines(@"C:\Logs\" + fileName, errorList);
            _logger.Warning("{Method}: [Sync] {ErrorCount} errors logged to C:\\Logs\\{FileName}", GetThis(), errorList.Count, fileName);
        }

        _logger.Information("{Method}: [Sync] Finished.", GetThis());
        return true;
    }
}
