using System.Globalization;
using Application.Persistence;
using Domains;
using Domains.Models.Calculator;
using Domains.ViewModels;
using GiliX.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;
using Shop = Domains.Enums.Shop;

namespace VWare.Crawler.Service.Persistence
{
    public sealed class CrawlerDataPersister
    {
        private static readonly (Shop Shop, string SellerName)[] OfflineManualSources =
        {
            (Shop.OfflinePurchased, "OfflinePurchased"),
            (Shop.OfflineInput1, "OfflineInput1"),
            (Shop.OfflineInput2, "OfflineInput2"),
        };

        private readonly ApplicationDbContext _dbContext;
        private readonly CanonicalVariantResolver _variantResolver;
        private readonly ILogger<CrawlerDataPersister> _logger;
        private readonly Dictionary<string, SupplierOffer> _offerCache = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _productKeys = new(StringComparer.OrdinalIgnoreCase);

        public CrawlerDataPersister(
            ApplicationDbContext dbContext,
            CanonicalVariantResolver variantResolver,
            ILogger<CrawlerDataPersister> logger)
        {
            _dbContext = dbContext;
            _variantResolver = variantResolver;
            _logger = logger;
        }

        public async Task<Domains.Crawler> StartLegacyRunAsync(CancellationToken cancellationToken)
        {
            await _dbContext.Crawlers
                .Where(current => current.IsActive)
                .ExecuteUpdateAsync(setters => setters.SetProperty(property => property.IsActive, false), cancellationToken);

            var now = DateTime.UtcNow;
            var crawler = new Domains.Crawler
            {
                IsActive = true,
                IsSystemic = true,
                Title = $"{now:yyyy-MM-dd HH:mm:ss}"
            };

            _dbContext.Crawlers.Add(crawler);
            await _variantResolver.SaveChangesHandlingVariantConflictsAsync();
            return crawler;
        }

        public async Task PersistCrawledProductsAsync(
            Domains.Crawler crawler,
            SettingsModel settings,
            IReadOnlyDictionary<(Shop Shop, string Link), List<ProductShopViewModel>> productCache,
            CancellationToken cancellationToken)
        {
            foreach (var entry in productCache)
            {
                var shop = entry.Key.Shop;
                var link = entry.Key.Link;
                var productList = entry.Value;

                foreach (var data in productList)
                {
                    var productKey = BuildProductKey(shop, link, data);
                    if (!_productKeys.Add(productKey))
                    {
                        continue;
                    }

                    var product = new Product
                    {
                        Brand = data.Brand,
                        Category = data.Category,
                        Color = data.Color,
                        DeliveryType = data.DeliveryType,
                        EnName = data.EnName,
                        Name = data.Name,
                        IsInBox = data.IsInBox,
                        Link = data.Link ?? link,
                        Price = data.Price,
                        PriceDiscountPercent = data.PriceDiscountPercent,
                        PriceWithDiscount = data.PriceWithDiscount,
                        PriceUnit = data.PriceUnit,
                        Seller = data.Seller ?? string.Empty,
                        SellerLink = data.SellerLink,
                        Warranty = data.Warranty,
                        IsSystemic = true,
                        CrawlerId = crawler.Id,
                    };

                    _dbContext.Products.Add(product);

                    var normalizedLink = (data.Link ?? link).UrlCorrection();
                    var variant = await _variantResolver.ResolveOrCreateVariantAsync(
                        settings.VendorKey,
                        data.Name,
                        data.Brand,
                        data.Category,
                        data.Color,
                        data.Warranty);

                    if (variant == null || string.IsNullOrWhiteSpace(normalizedLink))
                    {
                        continue;
                    }

                    var offer = new SupplierOffer
                    {
                        VendorKey = NormalizeVendorKeyForStorage(settings.VendorKey),
                        VWareProductVariantId = variant.Id,
                        Shop = shop,
                        Seller = data.Seller?.Trim(),
                        Link = normalizedLink,
                        ColorRaw = data.Color,
                        WarrantyRaw = data.Warranty,
                        Price = data.Price,
                        PriceWithDiscount = data.PriceWithDiscount > 0 ? data.PriceWithDiscount : null,
                        CanGetBox = data.IsInBox,
                        IsInBox = data.IsInBox,
                        CrawlerRunId = crawler.Id
                    };

                    PersistSupplierOffer(offer);
                }
            }

            await _variantResolver.SaveChangesHandlingVariantConflictsAsync();
            _logger.LogInformation("Persisted {ProductCount} products and {OfferCount} supplier offers.",
                _productKeys.Count,
                _offerCache.Count);
        }

        public async Task UpsertOfflineManualSuppliersAsync(RobotDataModelRow row, CancellationToken cancellationToken)
        {
            var normalizedLink = row.SnappShopLink?.UrlCorrection();
            if (string.IsNullOrWhiteSpace(normalizedLink))
            {
                return;
            }

            var color = row.SnappShopColor?.Trim();
            if (string.IsNullOrWhiteSpace(color))
            {
                return;
            }

            var warrantyText = row.SnappShopGuarantee;
            var productName = row.SnappShopName?.Trim();
            if (string.IsNullOrWhiteSpace(productName))
            {
                productName = normalizedLink;
            }

            var hasChanges = false;
            foreach (var src in OfflineManualSources)
            {
                var cell = src.Shop switch
                {
                    Shop.OfflinePurchased => row.PurchasedPrice,
                    Shop.OfflineInput1 => row.OfflineInput1,
                    Shop.OfflineInput2 => row.OfflineInput2,
                    _ => null
                };

                var txt = cell?.Replace(",", "").Trim();
                var existing = await _dbContext.Products.FirstOrDefaultAsync(p =>
                    p.Link == normalizedLink &&
                    p.Color == color &&
                    p.Seller == src.SellerName, cancellationToken);

                if (string.IsNullOrWhiteSpace(txt) || !decimal.TryParse(txt, NumberStyles.Any, CultureInfo.InvariantCulture, out var price) || price <= 0)
                {
                    if (existing != null)
                    {
                        _dbContext.Products.Remove(existing);
                        hasChanges = true;
                        _logger.LogInformation(
                            "Removed offline supplier price because cell was empty/invalid. Link={Link} Color={Color} Supplier={Supplier}",
                            normalizedLink,
                            color,
                            src.SellerName);
                    }

                    continue;
                }

                var priceLong = (long)Math.Round(price);

                if (existing != null)
                {
                    existing.Price = priceLong;
                    existing.PriceWithDiscount = priceLong;
                    existing.PriceDiscountPercent = 0;
                    existing.IsInBox = true;
                    existing.Warranty = warrantyText;
                    existing.CrawlerId = null;
                    existing.Name = string.IsNullOrWhiteSpace(existing.Name) ? productName : existing.Name;
                    existing.EnName ??= productName;
                }
                else
                {
                    var product = new Product
                    {
                        Brand = null,
                        Category = null,
                        Color = color,
                        DeliveryType = null,
                        EnName = productName,
                        Name = productName,
                        IsInBox = true,
                        Link = normalizedLink,
                        Price = priceLong,
                        PriceDiscountPercent = 0,
                        PriceWithDiscount = priceLong,
                        PriceUnit = null,
                        Seller = src.SellerName,
                        SellerLink = null,
                        Warranty = warrantyText,
                        IsSystemic = true,
                        CrawlerId = null,
                    };
                    _dbContext.Products.Add(product);
                }

                hasChanges = true;
                _logger.LogInformation(
                    "Upserted offline supplier price. Link={Link} Color={Color} Supplier={Supplier} BuyPrice={Price}",
                    normalizedLink,
                    color,
                    src.SellerName,
                    priceLong);
            }

            if (hasChanges)
            {
                await _variantResolver.SaveChangesHandlingVariantConflictsAsync();
            }
        }

        private void PersistSupplierOffer(SupplierOffer offer)
        {
            var key = BuildSupplierOfferKey(offer);
            if (_offerCache.ContainsKey(key))
            {
                return;
            }

            _dbContext.SupplierOffers.Add(offer);
            _offerCache[key] = offer;
        }

        private static string BuildProductKey(Shop shop, string link, ProductShopViewModel data)
        {
            var seller = data.Seller?.Trim() ?? string.Empty;
            var color = data.Color?.Trim() ?? string.Empty;
            var warranty = data.Warranty?.Trim() ?? string.Empty;
            var price = data.Price.ToString(CultureInfo.InvariantCulture);
            var discount = data.PriceWithDiscount.ToString(CultureInfo.InvariantCulture);
            return $"{shop}|{link}|{seller}|{color}|{warranty}|{price}|{discount}";
        }

        private static string BuildSupplierOfferKey(SupplierOffer offer)
        {
            var color = offer.ColorRaw?.Trim() ?? string.Empty;
            var warranty = offer.WarrantyRaw?.Trim() ?? string.Empty;
            var seller = offer.Seller?.Trim() ?? string.Empty;
            return $"{offer.VWareProductVariantId}|{offer.Shop}|{offer.Link}|{seller}|{color}|{warranty}";
        }

        private static string NormalizeVendorKeyForStorage(string? vendorKey)
        {
            return string.IsNullOrWhiteSpace(vendorKey) ? string.Empty : vendorKey.Trim();
        }
    }
}
