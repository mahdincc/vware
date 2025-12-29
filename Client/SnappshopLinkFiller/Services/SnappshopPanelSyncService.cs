using SnappshopLinkFiller.Config;
using SnappshopLinkFiller.Models;
using VWare.SnappShop.Client;

namespace SnappshopLinkFiller.Services
{
    public sealed class SnappshopPanelSyncService : ISnappshopPanelSyncService
    {
        private readonly ISnappShopClient _client;
        private readonly IGoogleSheetService _sheetService;
        private readonly AppSettings _settings;

        public SnappshopPanelSyncService(
            ISnappShopClient client,
            IGoogleSheetService sheetService,
            AppSettings settings)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _sheetService = sheetService ?? throw new ArgumentNullException(nameof(sheetService));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        public async Task<PanelSyncResult> SyncMissingProductsAsync(CancellationToken cancellationToken = default)
        {
            var vendorId = _settings.SnappshopVendorId ?? _settings.SnappshopShopCode;
            if (string.IsNullOrWhiteSpace(vendorId))
            {
                return new PanelSyncResult
                {
                    ErrorSummary = "Snappshop vendor id is not configured."
                };
            }

            var snapshot = await FetchAllVendorProductsAsync(vendorId.Trim(), cancellationToken);
            var sheetIds = await _sheetService.GetExistingSnappshopIdsAsync();
            var missingRows = new List<NewSnappshopRow>();

            foreach (var product in snapshot.Products)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var id = product.Id?.Trim();
                if (string.IsNullOrWhiteSpace(id))
                {
                    Console.WriteLine("[SnappshopLinkFiller] [WARN] Skipping product with empty id.");
                    continue;
                }

                if (sheetIds.Contains(id))
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(product.Sku))
                {
                    Console.WriteLine($"[SnappshopLinkFiller] [WARN] Product {id} has no SKU.");
                }

                if (string.IsNullOrWhiteSpace(product.Title))
                {
                    Console.WriteLine($"[SnappshopLinkFiller] [WARN] Product {id} has no title.");
                }

                missingRows.Add(BuildNewRow(product, id));

                // Respect max items limit for testing
                if (_settings.MaxItemsToSync > 0 && missingRows.Count >= _settings.MaxItemsToSync)
                {
                    Console.WriteLine($"[SnappshopLinkFiller] Reached max items limit ({_settings.MaxItemsToSync}), stopping sync.");
                    break;
                }
            }

            var appendedCount = 0;
            if (!_settings.PanelToSheetDryRun && missingRows.Count > 0)
            {
                appendedCount = await _sheetService.AppendRowsAsync(missingRows);
            }

            return new PanelSyncResult
            {
                PanelTotal = snapshot.TotalCount,
                PanelUnique = snapshot.UniqueCount,
                SheetUniqueIds = sheetIds.Count,
                MissingCount = missingRows.Count,
                AppendedCount = appendedCount,
                DryRun = _settings.PanelToSheetDryRun,
                MissingRows = missingRows
            };
        }

        private NewSnappshopRow BuildNewRow(VendorProduct product, string id)
        {
            var title = product.Title?.Trim();

            // Use direct API fields instead of resolvers
            var category = product.Category?.Title ?? CategoryResolver.Resolve(title);
            var brand = product.Brand?.TitleEn ?? product.Brand?.Title ?? BrandResolver.Resolve(title);
            var color = product.GetColorValue() ?? ColorResolver.Resolve(title, product.VariationAttributes);
            var warranty = GuaranteeResolver.ResolveMonths(product.Warranty?.Title, title);
            var productCode = product.ProductNumber?.ToString() ?? product.Sku?.Trim();
            var publicUrl = product.GetPublicUrl() ?? string.Empty;

            return new NewSnappshopRow
            {
                Category = category,
                Brand = brand,
                Status = "new",
                SnappshopId = id,
                SnappshopProductCode = productCode,
                SnappshopName = title,
                SnappshopEditLink = $"https://seller.snappshop.ir/inventory/edit-product/{id}",
                SnappshopLink = publicUrl,
                SnappshopColor = color,
                SnappshopGuarantee = warranty
            };
        }

        private async Task<PanelProductsSnapshot> FetchAllVendorProductsAsync(string vendorId, CancellationToken cancellationToken)
        {
            var products = new List<VendorProduct>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var totalCount = 0;

            var page = 1;
            var totalPages = 1;
            var retryCount = 0;
            const int maxRetries = 3;

            while (page <= totalPages)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var pageResult = await _client.GetVendorProductsAsync(vendorId, page);
                var pageProducts = pageResult.Products ?? Array.Empty<VendorProduct>();

                // Check for rate limit (empty result mid-pagination)
                if (pageProducts.Count == 0 && page <= totalPages && totalPages > 1 && retryCount < maxRetries)
                {
                    retryCount++;
                    var backoffMs = retryCount * 2000; // 2s, 4s, 6s
                    Console.WriteLine($"[SnappshopLinkFiller] Rate limit hit at page {page}, waiting {backoffMs}ms before retry {retryCount}/{maxRetries}...");
                    await Task.Delay(backoffMs, cancellationToken);
                    continue; // Retry same page
                }

                retryCount = 0; // Reset on success
                totalCount += pageProducts.Count;

                foreach (var product in pageProducts)
                {
                    var id = product.Id?.Trim();
                    if (string.IsNullOrWhiteSpace(id))
                    {
                        continue;
                    }

                    if (seen.Add(id))
                    {
                        products.Add(product);
                    }
                }

                if (page == 1)
                {
                    totalPages = pageResult.TotalPages > 0 ? pageResult.TotalPages : 1;
                }
                else if (pageResult.TotalPages > 0)
                {
                    totalPages = pageResult.TotalPages;
                }

                if (pageProducts.Count == 0 && pageResult.TotalPages == 0)
                {
                    break;
                }

                page++;

                // Delay to avoid rate limiting (Snappshop API limit)
                if (page <= totalPages)
                {
                    await Task.Delay(500, cancellationToken);
                }
            }

            return new PanelProductsSnapshot(products, totalCount);
        }

        private sealed record PanelProductsSnapshot(IReadOnlyList<VendorProduct> Products, int TotalCount)
        {
            public int UniqueCount => Products.Count;
        }
    }
}
