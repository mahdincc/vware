using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Models.Shops;
using Domains;
using Domains.Helpers;
using Domains.Models.Calculator;
using Application.Persistence;

namespace VWare.Calculator.Service.Infrastructure
{
    public class SnappShopOfferSnapshotWriter
    {
        private readonly DbService _dbService;

        public SnappShopOfferSnapshotWriter(DbService dbService)
        {
            _dbService = dbService ?? throw new ArgumentNullException(nameof(dbService));
        }

        public async Task WriteSnapshotsAsync(Guid crawlRunId, string productUrl, SnappShopModel model, CancellationToken ct)
        {
            if (model == null || model.Data == null)
                return;

            var sw = Stopwatch.StartNew();

            var snapshots = new List<SnappShopOfferSnapshot>();

            var data = model.Data;

            // helpers
            var vendorLookup = data.Vendors?.ToDictionary(v => v.Id, v => v) ?? new Dictionary<string, SnappShop_VendorInfo>();
            var warrantyLookup = data.Warranties?.ToDictionary(w => w.Id, w => w) ?? new Dictionary<string, SnappShop_Warranty>();
            var configurable = data.ConfigurableAttribute ?? new List<SnappShop_ConfigurableAttribute>();

            // find category
            var lastCategory = data.Categories?.LastOrDefault();

            // iterate variants - ONE SNAPSHOT PER VARIANT (not per vendor)
            var variants = data.Variants ?? new List<SnappShop_Variant>();

            foreach (var variant in variants)
            {
                var variationId = variant.VariationId;
                string? colorValueId = variant.AttributeIds?.FirstOrDefault()?.AttributeValueId;

                string? colorRaw = null;
                if (!string.IsNullOrEmpty(colorValueId))
                {
                    var ca = configurable.FirstOrDefault(c => c.Value != null && c.Value.Id == colorValueId);
                    colorRaw = ca?.Value?.Title;
                }

                // Normalize color and build variant key
                var colorNormalized = VariantKeyBuilder.NormalizeColor(colorRaw);
                var normalizedVariantKey = VariantKeyBuilder.Build(data.Id, colorRaw);

                // Build CompetitorOffers from all vendors on this variant
                var competitors = new List<CompetitorOffer>();
                SnappShop_Vendor? vwareVendor = null;
                int vwareRank = 0;

                int vendorIndex = 1;
                foreach (var vendor in variant.Vendor ?? Enumerable.Empty<SnappShop_Vendor>())
                {
                    var vendorInfo = vendorLookup.TryGetValue(vendor.VendorId ?? "", out var vi) ? vi : null;
                    var vendorTitle = vendorInfo?.Title ?? "Unknown";
                    var isVWare = IsVWareSeller(vendorTitle);

                    var deliveryTypeRaw = DeliveryTypeNormalizer.BuildFromFlags(
                        vendor.Shipment?.Asap?.Enabled == true,
                        vendor.Shipment?.Normal?.Enabled == true,
                        vendor.Shipment?.ShipBySeller?.Enabled == true
                    );
                    var deliveryTypeNormalized = DeliveryTypeNormalizer.NormalizeFromFlags(
                        vendor.Shipment?.Asap?.Enabled == true,
                        vendor.Shipment?.Normal?.Enabled == true,
                        vendor.Shipment?.ShipBySeller?.Enabled == true
                    );

                    var competitor = new CompetitorOffer
                    {
                        SellerName = vendorTitle,
                        SellerId = vendor.VendorId,
                        Price = Convert.ToDecimal(vendor.Price),
                        SpecialPrice = vendor.SpecialPrice > 0 ? Convert.ToDecimal(vendor.SpecialPrice) : null,
                        DeliveryType = deliveryTypeNormalized,
                        DeliveryTypeRaw = deliveryTypeRaw,
                        InStock = vendor.Stock > 0 || vendor.IsAvailableInVendorInventory == true,
                        StockQuantity = vendor.Stock,
                        IsInBox = vendorIndex == 1,
                        SellerRank = vendorIndex,
                        SellerRating = vendor.VendorRate,
                        IsVWare = isVWare
                    };

                    competitors.Add(competitor);

                    if (isVWare)
                    {
                        vwareVendor = vendor;
                        vwareRank = vendorIndex;
                    }

                    vendorIndex++;
                }

                // Derive BuyBox
                var buyBoxResult = BuyBoxDeriver.Derive(competitors);

                // For VWare's snapshot, use VWare's vendor data if available, otherwise use first vendor
                var primaryVendor = vwareVendor ?? variant.Vendor?.FirstOrDefault();
                if (primaryVendor == null)
                    continue;

                var primaryVendorInfo = vendorLookup.TryGetValue(primaryVendor.VendorId ?? "", out var pvi) ? pvi : null;
                var primaryWarranty = warrantyLookup.TryGetValue(primaryVendor.WarrantyId ?? "", out var pw) ? pw : null;

                var snap = new SnappShopOfferSnapshot
                {
                    CrawlRunId = crawlRunId,
                    Shop = Domains.Enums.Shop.SnappShop,
                    VendorKey = null,
                    CapturedAtUtc = DateTime.UtcNow,

                    ProductUrl = productUrl,
                    SnappShopProductId = data.Id,
                    ParentProductId = null,
                    ProductNumber = long.TryParse(data.Id, out var pn) ? pn : (long?)null,
                    Sku = null,
                    CategoryId = lastCategory?.Id,
                    CategoryTitle = lastCategory?.Title,
                    BrandTitleFa = data.Brand?.TitleFa,
                    BrandTitleEn = data.Brand?.TitleEn,
                    TitleFa = data.Content?.TitleFa,
                    TitleEn = data.Content?.TitleEn,

                    VariationId = variationId,
                    AttributeValueId = colorValueId,
                    ColorRaw = colorRaw,
                    ColorNormalized = colorNormalized,
                    NormalizedVariantKey = normalizedVariantKey,
                    WarrantyId = primaryVendor.WarrantyId,
                    WarrantyTitle = primaryWarranty?.Name,
                    WarrantyDuration = primaryWarranty?.Duration,
                    VWareProductVariantId = null,

                    VendorId = primaryVendor.VendorId,
                    VendorTitle = primaryVendorInfo?.Title,
                    VendorHref = primaryVendorInfo?.Href,
                    VendorProductInfoId = primaryVendor.VendorProductInfoId,

                    Price = Convert.ToDecimal(primaryVendor.Price),
                    SpecialPrice = primaryVendor.SpecialPrice > 0 ? Convert.ToDecimal(primaryVendor.SpecialPrice) : null,
                    SpecialPricePercentDiscount = primaryVendor.SpecialPricePercentDiscount != 0 ? primaryVendor.SpecialPricePercentDiscount : (int?)null,
                    SpecialPriceDiscountType = primaryVendor.SpecialPriceDiscountType,
                    PriceUnit = "تومان",

                    Stock = primaryVendor.Stock,
                    IsAvailableInShop = primaryVendor.IsAvailableInShop,
                    IsAvailableInVendorInventory = primaryVendor.IsAvailableInVendorInventory,
                    ShowRemainingStock = primaryVendor.ShowRemainingStock,
                    VendorRate = primaryVendor.VendorRate,
                    ProductAvailabilityMeta = data.Page?.ExtraMeta?.FirstOrDefault(m => m.Property?.ToLower() == "product:availability")?.Content,

                    ShipNormalEnabled = primaryVendor.Shipment?.Normal?.Enabled,
                    ShipAsapEnabled = primaryVendor.Shipment?.Asap?.Enabled,
                    ShipBySellerEnabled = primaryVendor.Shipment?.ShipBySeller?.Enabled,
                    HeavyEnabled = primaryVendor.Shipment?.Heavy?.Enabled,
                    HeavyShipBySellerEnabled = primaryVendor.Shipment?.HeavyShipBySeller?.Enabled,
                    DeliveryTypeText = ComputeDeliveryType(primaryVendor),

                    IsInBox = vwareRank == 1,
                    SellerRank = vwareRank > 0 ? vwareRank : (int?)null,

                    // Competitor data (all sellers on this variant)
                    CompetitorsJson = JsonSerializer.Serialize(competitors),
                    CompetitorCount = competitors.Count,

                    // Derived BuyBox
                    BuyBoxPrice = buyBoxResult.Price,
                    BuyBoxSellerName = buyBoxResult.SellerName,
                    BuyBoxDerivationMode = buyBoxResult.Mode,

                    RawJson = null, // Don't store raw JSON per variant to save space
                    RawDomText = null
                };

                snapshots.Add(snap);
            }

            // persist - idempotent per crawlRunId + productUrl: remove existing then insert
            try
            {
                using var scope = _dbService.CreateDbContext();
                var db = scope.Context;

                var existing = db.SnappShopOfferSnapshots
                    .Where(s => s.CrawlRunId == crawlRunId && s.ProductUrl == productUrl)
                    .ToList();

                if (existing.Any())
                {
                    db.SnappShopOfferSnapshots.RemoveRange(existing);
                }

                if (snapshots.Any())
                {
                    db.SnappShopOfferSnapshots.AddRange(snapshots);
                }

                await db.SaveChangesAsync(ct);
            }
            catch (Exception ex)
            {
                Serilog.Log.Error("SnappShopOfferSnapshotWriter: error persisting snapshots for {ProductUrl}: {Error}", productUrl, ex.Message);
            }

            sw.Stop();
            Serilog.Log.Information("SnappShopOfferSnapshotWriter: persisted {Offers} offers for {ProductUrl} in {Elapsed} ms", snapshots.Count, productUrl, sw.ElapsedMilliseconds);
        }

        private static string? ComputeDeliveryType(SnappShop_Vendor vendor)
        {
            if (vendor?.Shipment == null) return null;
            return DeliveryTypeNormalizer.BuildFromFlags(
                vendor.Shipment.Asap?.Enabled == true,
                vendor.Shipment.Normal?.Enabled == true,
                vendor.Shipment.ShipBySeller?.Enabled == true
            );
        }

        /// <summary>
        /// Checks if a seller name matches VWare's identifiers.
        /// </summary>
        private static bool IsVWareSeller(string? sellerName)
        {
            if (string.IsNullOrWhiteSpace(sellerName))
                return false;

            var name = sellerName.Trim().ToLowerInvariant();

            // VWare seller identifiers (case-insensitive)
            var vwareIdentifiers = new[]
            {
                "vware",
                "v-ware",
                "ویوار",
                "وی ور",
                "وی‌ور",
                "v ware"
            };

            return vwareIdentifiers.Any(id => name.Contains(id));
        }
    }
}
