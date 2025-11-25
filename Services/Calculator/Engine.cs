using Calculator.Interfaces;
using Domains.Enums;
using Domains.Models.Calculator;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Calculator
{
    public class Engine : IEngine
    {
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
                foreach (KeyValuePair<Shop, PriceModel?> data in priceDataList)
                {
                    if (data.Value != null)
                    {
                        if (data.Key == Shop.SnappShop)
                        {
                            isNoCompetitor = data.Value.IsNoCompetitor;

                            // 
                            if (!settings.Calculator.SnappShop.UseForPricing)
                            {
                                continue;
                            }
                        }
                        if (minPrice > data.Value.ProductPrice)
                        {
                            minPrice = data.Value.ProductPrice;
                            //
                            shop = data.Key;
                            mainPrice = minPrice;
                            link = data.Value.ProductLink;
                            productId = data.Value.ProductId;
                        }
                    }
                }
                decimal sellingPrice = 0;
                decimal floorPrice = 0;
                decimal? competitivePrice = null;
                if (minPrice > 0 & minPrice != long.MaxValue)
                {
                    decimal competitorCost = minPrice;
                    if (extraPrice != null && extraPrice.ChargerPrice != null && extraPrice.ChargerPrice > 0)
                    {
                        competitorCost = competitorCost + (long)extraPrice.ChargerPrice;
                    }

                    decimal floorCost = buyPriceOverride.HasValue && buyPriceOverride.Value > 0
                        ? buyPriceOverride.Value
                        : competitorCost;

                    if (extraPrice != null && extraPrice.ChargerPrice != null && extraPrice.ChargerPrice > 0 && (!buyPriceOverride.HasValue || buyPriceOverride <= 0))
                    {
                        // when no override, floorCost already equals competitorCost; when override exists, assume override already represents our cost base.
                    }
                    else if (extraPrice != null && extraPrice.ChargerPrice != null && extraPrice.ChargerPrice > 0 && buyPriceOverride.HasValue && buyPriceOverride.Value > 0)
                    {
                        floorCost += (long)extraPrice.ChargerPrice;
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
                    Console.WriteLine($"CompetitivePrice: {competitivePrice.Value}");
                }
                Console.WriteLine($"BuyPrice detected: {buyPriceOverride?.ToString() ?? "n/a"}");
                Console.WriteLine($"FloorPrice applied: {floorPrice}");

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

                Console.WriteLine($"FinalPrice chosen: {roundedSellingPrice}");

                model = new EnginePriceModel
                {
                    IsNoCompetitor = isNoCompetitor,
                    PurchasePrice = minPrice,
                    SellingPrice = roundedSellingPrice,
                    Link = link,
                    MainPrice = mainPrice,
                    Shop = shop,
                    ProductId = productId
                };
            }
            return model;
        }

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
