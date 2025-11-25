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
            CategoryPricingProfile? categoryProfile = null)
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
                if (minPrice > 0 & minPrice != long.MaxValue)
                {
                    decimal cost = minPrice;
                    if (extraPrice != null && extraPrice.ChargerPrice != null && extraPrice.ChargerPrice > 0)
                    {
                        cost = cost + (long)extraPrice.ChargerPrice;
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

                    floorPrice = (cost * (1 + (minMarginPercent / 100m)) + settings.Calculator.SnappShop.DeliveryCost) / (1 - totalRate);
                    sellingPrice = (cost * (1 + (chosenMarginPercent / 100m)) + settings.Calculator.SnappShop.DeliveryCost) / (1 - totalRate);

                    if (sellingPrice < floorPrice)
                    {
                        sellingPrice = floorPrice;
                    }
                }
                else
                {
                    minPrice = 0;
                }
                var roundedSellingPrice = RoundPrice(sellingPrice, settings.Calculator.RoundPriceRatio);
                if (roundedSellingPrice < floorPrice)
                {
                    roundedSellingPrice = RoundPriceCeiling(floorPrice, settings.Calculator.RoundPriceRatio);
                }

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
