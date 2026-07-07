using Domains;
using Domains.Models.Calculator;
using Microsoft.Extensions.Options;
using Serilog;
using SnappShopAdmin.Enums;
using SnappShopAdmin.Models;
using VWare.Calculator.Service.Base;
using VWare.Calculator.Service.Helper;
using AutomationProductService = SnappShopAdmin.Services.Automation.ProductService;
using PanelProductService = SnappShopAdmin.Services.ProductService;

namespace VWare.Calculator.Service.Infrastructure;

/// <summary>
/// Service responsible for managing SnappShop product inventory operations.
/// Handles stock resets, product disabling, and bulk stock changes.
/// Extracted from Core.cs to improve maintainability and testability.
/// </summary>
public class SnappShopInventoryService : BaseClass
{
    private static readonly Serilog.ILogger _logger = Log.ForContext<SnappShopInventoryService>();

    private readonly DbService _dbService;
    private readonly IOptionsMonitor<SettingsModel> _settingsMonitor;

    private SettingsModel Settings => _settingsMonitor.CurrentValue;

    public SnappShopInventoryService(
        DbService dbService,
        IOptionsMonitor<SettingsModel> settingsMonitor)
    {
        _dbService = dbService ?? throw new ArgumentNullException(nameof(dbService));
        _settingsMonitor = settingsMonitor ?? throw new ArgumentNullException(nameof(settingsMonitor));
    }

    /// <summary>
    /// Resets all SnappShop product inventory and optionally disables products.
    /// </summary>
    /// <param name="alsoDisable">If true, also disables all products after resetting stock.</param>
    /// <param name="skipProductIds">Product IDs to exclude from reset (e.g., products with "skip" status that are managed manually).</param>
    /// <returns>Success status, count of stock resets, count of disabled products, and count of skipped products.</returns>
    public async Task<(bool Success, int StockResetCount, int DisabledCount, int SkippedCount)> ResetSnappShopInventoryAsync(
        bool alsoDisable,
        HashSet<string>? skipProductIds = null)
    {
        var (stockOk, stockCount, skippedCount) = await ChangeAllProductStockAsync(0, skipProductIds);

        bool success = stockOk;
        int disabledCount = 0;

        if (alsoDisable)
        {
            var (disableOk, disabled) = await DisableAllProductAsync();
            success = success && disableOk;
            disabledCount = disabled;
        }

        return (success, stockCount, disabledCount, skippedCount);
    }

    /// <summary>
    /// Resets stock to 0 for specific products only (not all products).
    /// Used for incremental reset when products lose their prices.
    /// </summary>
    /// <param name="productIds">List of product IDs to reset.</param>
    /// <param name="skipProductIds">Product IDs to exclude from reset (e.g., products with "skip" status that are managed manually).</param>
    /// <returns>Success status, count of products reset, and count of skipped products.</returns>
    public async Task<(bool Success, int Count, int SkippedCount)> ResetSpecificProductsStockAsync(
        List<string> productIds,
        HashSet<string>? skipProductIds = null)
    {
        if (productIds == null || productIds.Count == 0)
        {
            return (true, 0, 0);
        }

        // Filter out products with skip status
        int skippedCount = 0;
        if (skipProductIds != null && skipProductIds.Count > 0)
        {
            var originalCount = productIds.Count;
            productIds = productIds.Where(id => !skipProductIds.Contains(id)).ToList();
            skippedCount = originalCount - productIds.Count;

            if (skippedCount > 0)
            {
                _logger.Warning("{Method}: Skipping {Count} products with SKIP status from specific reset", GetThis(), skippedCount);
            }

            if (productIds.Count == 0)
            {
                _logger.Information("{Method}: All products were skipped, nothing to reset", GetThis());
                return (true, 0, skippedCount);
            }
        }

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        _logger.Information("{Method}: Resetting stock for {Count} specific products...", GetThis(), productIds.Count);

        var token = GetAutomationToken();
        var shopCode = Settings.Calculator.SnappShop.ShopCode;

        try
        {
            var productUpdateList = productIds.Select(id => new ProductAutomationChangeUpdate_Product
            {
                Id = id,
                Stock = 0,
                Price = 1001 // Dummy price for validation
            }).ToList();

            AutomationProductService productService = new();

            int batchSize = 50;
            int delayBetweenBatchesMs = 3000;
            int successCount = 0;
            List<string> errors = new();

            for (int index = 0; index < productUpdateList.Count; index += batchSize)
            {
                var batch = productUpdateList.Skip(index).Take(batchSize).ToList();
                var updateModel = new ProductAutomationChangeUpdateModel { Products = batch };

                var result = await productService.ProductChangeStockAsync(
                    token, shopCode, updateModel, Settings.Calculator.SnappShop.UserAgent);

                if (result != null && result.IsSuccess)
                {
                    successCount += batch.Count;
                }
                else
                {
                    errors.Add($"Batch {index / batchSize + 1} failed");
                }

                if (index + batchSize < productUpdateList.Count)
                {
                    await Task.Delay(delayBetweenBatchesMs);
                }
            }

            stopwatch.Stop();
            _logger.Information("{Method}: Reset {Count}/{Total} products in {Duration} (skipped: {Skipped})",
                GetThis(), successCount, productIds.Count, stopwatch.Elapsed, skippedCount);

            return (errors.Count == 0, successCount, skippedCount);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "{Method}: Failed to reset specific products", GetThis());
            return (false, 0, skippedCount);
        }
    }

    /// <summary>
    /// Disables all active products in the SnappShop panel.
    /// </summary>
    /// <returns>Success status and count of disabled products.</returns>
    public async Task<(bool Success, int DisabledCount)> DisableAllProductAsync()
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        bool result = false;
        var panelToken = GetPanelToken();
        var automationToken = GetAutomationToken();
        var shopCode = Settings.Calculator.SnappShop.ShopCode;

        List<ProductList_Data> productListData = new();
        List<string> productIdList = new();

        try
        {
            PanelProductService productService = new();

            Dictionary<string, string> categories = new()
            {
                { "Mobile", "AqZkDJ" },
                { "WearableGadget", "5Db1Lq" },
                { "Headset", "JqlK0Z" },
                { "Tablet", "rg3QqA" },
                { "SmartWristband", "3gR3W0" },
                { "HomeGamingConsoles", "ngywqR" }
            };

            foreach (var categoryId in categories.Values)
            {
                var pList = await productService.ProductListAsync(panelToken, shopCode, 1, categoryId: categoryId);
                if (pList.IsSuccess && pList.Value.Data != null)
                {
                    productListData = productListData.Concat(pList.Value.Data!).ToList();

                    var totalPages = pList.Value.Meta.Pagination.TotalPages ?? 1;
                    if (totalPages > 1)
                    {
                        for (int i = 2; i <= totalPages; i++)
                        {
                            pList = await productService.ProductListAsync(panelToken, shopCode, i, categoryId: categoryId);
                            if (pList.IsSuccess && pList.Value.Data != null)
                                productListData = productListData.Concat(pList.Value.Data!).ToList();
                            else
                                _logger.Error("{Method}: {Message}", GetThis(), GetAllResultErrorMessages(pList.Errors));
                        }
                    }
                }
                else
                {
                    string msg = "ProductList not found!!!";
                    foreach (var err in pList.Errors)
                        msg += ", " + err;

                    _logger.Error("{Method}: {Message}", GetThis(), msg);
                }
            }

            productIdList = productListData
                .Where(p => p.Active)
                .Select(p => p.Id)
                .Distinct()
                .ToList();

            foreach (var productId in productIdList)
            {
                var rtn = await productService.ProductChangeStatusAsync(
                    automationToken,
                    Status.InActive,
                    shopCode,
                    productId);
                if (rtn.IsFailed)
                    _logger.Error("{Method}: {Message}", GetThis(), GetAllResultErrorMessages(rtn.Errors));
            }

            _logger.Information("{Method}: {Count} Disabled", GetThis(), productIdList.Count);

            result = true;
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                msg += $", Inner: {ex.InnerException.Message}";

            _logger.Error("{Method}: {Message}", GetThis(), msg);
            result = false;
        }

        stopwatch.Stop();
        _logger.Warning("Disabled All Products (Duration: {Duration})", stopwatch.Elapsed);

        return (result, productIdList.Count);
    }

    /// <summary>
    /// Changes stock for all SnappShop products.
    /// </summary>
    /// <param name="stock">Target stock value (default: 0).</param>
    /// <param name="skipProductIds">Product IDs to exclude from stock change (e.g., products with "skip" status that are managed manually).</param>
    /// <returns>Success status, count of affected products, and count of skipped products.</returns>
    public async Task<(bool Success, int AffectedCount, int SkippedCount)> ChangeAllProductStockAsync(
        int stock = 0,
        HashSet<string>? skipProductIds = null)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        bool result = false;
        var token = GetAutomationToken();
        var shopCode = Settings.Calculator.SnappShop.ShopCode;
        using var dbScope = _dbService.CreateDbContext();
        var dbContext = dbScope.Context;

        int affected = 0;
        int skippedCount = 0;

        try
        {
            var allProducts = dbContext.SnappShopProducts
                .Where(p =>
                    !string.IsNullOrWhiteSpace(p.UniqId) &&
                    p.ShopCode == shopCode)
                .ToList();

            // Filter out products with skip status
            List<SnappShopProduct> products;
            if (skipProductIds != null && skipProductIds.Count > 0)
            {
                products = allProducts.Where(p => !skipProductIds.Contains(p.UniqId)).ToList();
                skippedCount = allProducts.Count - products.Count;

                if (skippedCount > 0)
                {
                    _logger.Warning("{Method}: Skipping {Count} products with SKIP status from stock reset", GetThis(), skippedCount);
                }
            }
            else
            {
                products = allProducts;
            }

            List<ProductAutomationChangeUpdate_Product> productUpdateList = new();
            ProductAutomationChangeUpdateModel updateList = new();

            foreach (var product in products)
            {
                ProductAutomationChangeUpdate_Product updProduct = new()
                {
                    Id = product.UniqId,
                    Stock = stock,
                    Price = 1001   // dummy – فقط برای پاس شدن Validation
                };
                productUpdateList.Add(updProduct);
            }

            affected = productUpdateList.Count;

            AutomationProductService productService = new();

            List<string> errList = new();
            int batchSize = 50;
            int delayBetweenBatchesMs = 3000;
            int maxRetries = 5;
            int totalBatches = (int)Math.Ceiling((double)affected / batchSize);
            _logger.Information("{Method}: Resetting stock ({Affected} products, {TotalBatches} batches)...", GetThis(), affected, totalBatches);
            using var stockProgressBar = new ProgressBar();

            for (int index = 0; index < productUpdateList.Count; index += batchSize)
            {
                var puList = productUpdateList.Skip(index).Take(batchSize).ToList();
                updateList.Products = puList;

                int batchNumber = (index / batchSize) + 1;
                bool batchSuccess = false;

                for (int attempt = 0; attempt <= maxRetries; attempt++)
                {
                    if (attempt > 0)
                    {
                        int backoffMs = delayBetweenBatchesMs * (int)Math.Pow(2, attempt);
                        _logger.Warning("Retrying batch #{Batch} (attempt {Attempt}/{MaxRetries}), waiting {Delay}ms...",
                            batchNumber, attempt, maxRetries, backoffMs);
                        await Task.Delay(backoffMs);
                    }

                    var updateResult = await productService.ProductChangeStockAsync(
                        token, shopCode, updateList, Settings.Calculator.SnappShop.UserAgent);

                    if (updateResult != null && updateResult.IsSuccess)
                    {
                        foreach (var product in updateResult.Value)
                        {
                            foreach (var msg in product.Messages)
                            {
                                _logger.Warning(
                                    "{Method}: product: id: {Id}, Sku: {Sku}, msg: {Msg}",
                                    GetThis(),
                                    product.Id,
                                    product.Sku,
                                    msg);
                            }
                        }
                        batchSuccess = true;
                        break;
                    }

                    // Check if rate limited
                    var errMsg = updateResult != null ? GetAllResultErrorMessages(updateResult.Errors) : "";
                    bool isRateLimited = errMsg.Contains("RateLimit", StringComparison.OrdinalIgnoreCase);

                    if (!isRateLimited || attempt == maxRetries)
                    {
                        // Non-rate-limit error or exhausted retries
                        if (updateResult != null)
                        {
                            errList.Add($"{GetThis()}: {errMsg}");
                        }
                        else
                        {
                            errList.Add($"{GetThis()}: Error in ProductChangeStockAsync!");
                        }
                        break;
                    }
                }

                _logger.Information("Set Stock for Products in batch #{Batch}/{Total}{Status}",
                    batchNumber, totalBatches, !batchSuccess ? " [FAILED]" : "");
                stockProgressBar.Report((double)batchNumber / totalBatches);

                // Throttle between batches to prevent rate limiting
                if (index + batchSize < productUpdateList.Count)
                {
                    await Task.Delay(delayBetweenBatchesMs);
                }
            }

            stockProgressBar.Report(1.0);
            stockProgressBar.Dispose();

            if (errList.Count > 0)
            {
                _logger.Error("{Method}: {Message}", GetThis(), GetAllResultErrorMessages(errList));
                result = false;
            }
            else
            {
                result = true;
            }
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                msg += $", Inner: {ex.InnerException.Message}";

            _logger.Error("{Method}: {Message}", GetThis(), msg);
            result = false;
        }

        _logger.Information("{Method}: Finish Change All Product Stock", GetThis());
        stopwatch.Stop();
        _logger.Warning("Changed All Products Stock (set to: {Stock}) (Duration: {Duration}) (Skipped: {Skipped})", stock, stopwatch.Elapsed, skippedCount);

        return (result, affected, skippedCount);
    }

    private string GetPanelToken()
    {
        return Settings.Calculator.SnappShop.Token;
    }

    private string GetAutomationToken()
    {
        return Settings.Calculator.SnappShop.TokenApi;
    }
}
