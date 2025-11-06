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
        public EnginePriceModel? CalculateSnappShopPrice(Dictionary<Shop, PriceModel?>? priceDataList, SettingsModel settings, ExtraPriceModel? extraPrice = null)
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
                if (minPrice > 0 & minPrice != long.MaxValue)
                {
                    if (extraPrice != null && extraPrice.ChargerPrice != null && extraPrice.ChargerPrice > 0)
                    {
                        minPrice = minPrice + (long)extraPrice.ChargerPrice;
                    }

                    decimal profit = settings.Calculator.MinimumProfitPercentage / 100;
                    // Maximum Benefit
                    if (isNoCompetitor)
                    {
                        profit = settings.Calculator.MaximumProfitPercentage / 100;
                    }

                    sellingPrice = ((minPrice + (long)(profit * minPrice) + settings.Calculator.SnappShop.DeliveryCost)) / (1 - (settings.Calculator.SnappShop.Commission / 100));
                }
                else
                {
                    minPrice = 0;
                }
                model = new EnginePriceModel
                {
                    IsNoCompetitor = isNoCompetitor,
                    PurchasePrice = minPrice,
                    SellingPrice = RoundPrice(sellingPrice, settings.Calculator.RoundPriceRatio),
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
    }
}
