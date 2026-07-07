using Calculator.Interfaces;
using Domains.Enums;
using Domains.Models.Calculator;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Calculator
{
    public class Engine : IEngine
    {
        private static readonly ILogger _logger = Log.ForContext<Engine>();
        private static readonly HashSet<Shop> _supplierShops = Enum.GetValues<Shop>()
            .Where(s => s != Shop.SnappShop)
            .ToHashSet();
        public EnginePriceModel? CalculateSnappShopPrice(
            Dictionary<Shop, PriceModel?>? priceDataList,
            SettingsModel settings,
            ExtraPriceModel? extraPrice = null,
            CategoryPricingProfile? categoryProfile = null,
            decimal? buyPriceOverride = null)
        {
            EnginePriceModel? model = null;
            if (priceDataList != null)
            {
                long? mainPrice = null;
                string? link = null;
                Domains.Enums.Shop shop = Shop.SnappShop;
                System.Guid? productId = null;

                long minPrice = long.MaxValue;
                bool isNoCompetitor = false;
                decimal floorPrice = 0;
                foreach (KeyValuePair<Shop, PriceModel?> data in priceDataList)
                {
                    if (data.Value == null || !IsSupplierShop(data.Key))
                    {
                        continue;
                    }

                    if (minPrice > data.Value.ProductPrice)
                    {
                        minPrice = data.Value.ProductPrice;
                        //
                        shop = data.Key;
                        mainPrice = minPrice;
                        link = data.Value.ProductLink;
                        productId = data.Value.ProductId;
                        isNoCompetitor = data.Value.IsNoCompetitor;
                    }
                }
                if (buyPriceOverride == null || buyPriceOverride <= 0)
                {
                    return null;
                }

                decimal sellingPrice = 0;
                decimal? competitivePrice = null;
                if (minPrice > 0 && minPrice != long.MaxValue)
                {
                    decimal competitorCost = minPrice;
                    if (extraPrice != null && extraPrice.ChargerPrice != null && extraPrice.ChargerPrice > 0)
                    {
                        competitorCost = competitorCost + (long)extraPrice.ChargerPrice;
                    }

                    decimal floorCost = buyPriceOverride.Value;
                    if (extraPrice != null && extraPrice.ChargerPrice != null && extraPrice.ChargerPrice > 0)
                    {
                        floorCost = floorCost + (long)extraPrice.ChargerPrice;
                    }

                    decimal minMarginPercent = categoryProfile?.MinMarginPercent ?? settings.Calculator.MinimumProfitPercentage;
                    decimal targetMarginPercent = categoryProfile?.TargetMarginPercent ?? settings.Calculator.MinimumProfitPercentage;
                    decimal maxMarginPercent = categoryProfile?.MaxMarginPercent ?? settings.Calculator.MaximumProfitPercentage;
                    decimal extraBufferPercent = categoryProfile?.ExtraBufferPercent ?? 0;

                    decimal commissionPercent = categoryProfile?.CommissionRate ?? settings.Calculator.SnappShop.Commission;
                    decimal infrastructureFeePercent = categoryProfile?.InfrastructureFeeRate ?? settings.Calculator.SnappShop.InfrastructureFeeRate;

                    decimal chosenMarginPercent = isNoCompetitor ? maxMarginPercent : targetMarginPercent;
                    chosenMarginPercent = Math.Max(chosenMarginPercent, minMarginPercent);
                    chosenMarginPercent += extraBufferPercent;

                    decimal totalRate = (commissionPercent + infrastructureFeePercent) / 100m;
                    if (totalRate >= 1m)
                    {
                        return new EnginePriceModel
                        {
                            FloorPrice = floorPrice,
                            IsNoCompetitor = isNoCompetitor,
                            PurchasePrice = minPrice,
                            SellingPrice = 0,
                            Link = link,
                            MainPrice = mainPrice,
                            Shop = shop,
                            ProductId = productId
                        };
                    }

                    floorPrice = (floorCost * (1 + (minMarginPercent / 100m)) + settings.Calculator.SnappShop.DeliveryCost) / (1 - totalRate);
                    competitivePrice = (competitorCost * (1 + (chosenMarginPercent / 100m)) + settings.Calculator.SnappShop.DeliveryCost) / (1 - totalRate);

                    sellingPrice = Math.Max(competitivePrice ?? 0, floorPrice);
                }
                else
                {
                    minPrice = 0;
                }

                var roundedSellingPrice = RoundPrice(sellingPrice, settings.Calculator.RoundPriceRatio);
                if (competitivePrice.HasValue)
                {
                    _logger.Information("CompetitivePrice: {CompetitivePrice}", competitivePrice.Value);
                }
                _logger.Information("BuyPrice detected: {BuyPrice}", buyPriceOverride?.ToString() ?? "n/a");
                _logger.Information("FloorPrice applied: {FloorPrice}", floorPrice);

                var step = settings.Calculator.RoundPriceRatio;

                if (sellingPrice <= floorPrice)
                {
                    roundedSellingPrice = RoundPriceCeiling(floorPrice, step);
                    if (Math.Abs((decimal)roundedSellingPrice - floorPrice) < 0.0001m)
                    {
                        roundedSellingPrice += step;
                    }
                }
                else if (roundedSellingPrice < floorPrice)
                {
                    roundedSellingPrice = RoundPriceCeiling(floorPrice, step);
                }
                else if (Math.Abs(sellingPrice - floorPrice) < 0.0001m)
                {
                    roundedSellingPrice = RoundPriceCeiling(floorPrice, step);
                    if (Math.Abs((decimal)roundedSellingPrice - floorPrice) < 0.0001m)
                    {
                        roundedSellingPrice += step;
                    }
                }

                _logger.Information("FinalPrice chosen: {FinalPrice}", roundedSellingPrice);

                model = new EnginePriceModel
                {
                    IsNoCompetitor = isNoCompetitor,
                    PurchasePrice = minPrice,
                    SellingPrice = roundedSellingPrice,
                    FloorPrice = floorPrice,
                    Link = link,
                    MainPrice = mainPrice,
                    Shop = shop,
                    ProductId = productId
                };
            }
            return model;
        }

        private static bool IsSupplierShop(Shop shop) => _supplierShops.Contains(shop);

        private long RoundPrice(decimal price, long nearest)
        {
            //return (long)(Math.Round(price / nearest) * nearest);
            return (long)(Math.Floor(price / nearest) * nearest);
        }

        private long RoundPriceCeiling(decimal price, long nearest)
        {
            return (long)(Math.Ceiling(price / nearest) * nearest);
        }
    }
}
