using Crawler.Core;
using Domains.Enums;
using Domains.Models.Calculator;
using Domains.ViewModels;
using GiliX.Common;
using Microsoft.Extensions.Options;
using Serilog;
using Viravin.Calculator.Base;
using Viravin.Calculator.Cache;

namespace Viravin.Calculator.Infrastructure
{
    public class Price : BaseClass
    {
        #region Fields and Variables
        private static readonly ILogger _logger = Log.ForContext<Price>();
        private readonly SettingsModel _settings;
        private readonly CacheService _cache;
        //private readonly CacheManager _cache;
        #endregion

        #region Constructor
        public Price(IOptions<SettingsModel> settings, CacheService cache)
        {
            _settings = settings.Value;
            _cache = cache;
        }
        #endregion

        #region Methods

        public async Task<PriceModel?> GetShopPriceAsync(ShopCreator shopCreator, Shop shop, string mainColor, string link, string color)
        {
            if (link.IsNullOrEmpty() || link == "-" || link == "_")
            {
                //return new PriceModel { shop = shop };
                return null;
            }
            if (color.IsNullOrEmpty() || color == "-" || color == "_")
            {
                color = mainColor;
            }
            if (color.IsNullOrEmpty() || color == "-" || color == "_")
            {
                return null;
            }
            link = link.UrlCorrection();

            List<ProductShopViewModel> productList = null;
            if (_cache.Get<List<ProductShopViewModel>>(link) != null)
            {
                productList = _cache.Get<List<ProductShopViewModel>>(link);
            }
            else
            {
                productList = await shopCreator.GetDataAsync(link);

                _cache.Set<List<ProductShopViewModel>>(link, productList, DateTimeOffset.UtcNow.AddHours(2));
            }

            var product = productList.FirstOrDefault(x => x.Color.Contains(color) && x.IsInBox);
            if (product == null)
            {
                //return new PriceModel { shop = shop };
                return null;
            }
            bool isViravin = product.Seller.Trim() == _settings.ViravinNameInSnappShop;
            bool isNoCompetitor = (isViravin && productList.Count == 1);

            PriceModel priceModel = new PriceModel
            {
                shop = shop,
                ProductColor = product.Color,
                ProductName = product.Name,
                ProductSeller = product.Seller,
                ProductWarranty = product.Warranty ?? "",
                ProductDeliveryType = product.DeliveryType,
                IsViravin = isViravin,
                IsNoCompetitor = isNoCompetitor,
                ProductPrice = product.PriceWithDiscount > 0 ? product.PriceWithDiscount : product.Price,
                BuyPrice = product.PriceWithDiscount > 0 ? product.PriceWithDiscount : product.Price,
                PriceWithDiscount = product.PriceWithDiscount > 0 ? product.PriceWithDiscount : (decimal?)null,
                ProductLink = product.Link,
                IsInBox = product.IsInBox,
                CanGetBox = product.IsInBox
            };

            return priceModel;
        }

        public async Task GetAllShopDataAsync(ShopCreator shopCreator, string link)
        {
            link = link.UrlCorrection();
            if (_cache.Get<List<ProductShopViewModel>>(link) == null)
            {
                List<ProductShopViewModel> productList = await shopCreator.GetDataAsync(link);
                //Console.WriteLine($"{link}: {productList.Count()}");
                //if(productList.Count() == 0)
                //{
                //    _logger.Information($"{link}");
                //}
                _cache.Set<List<ProductShopViewModel>>(link, productList, DateTimeOffset.UtcNow.AddHours(2));
            }
        }

        public async Task<Dictionary<Shop, PriceModel?>?> GetPriceListFromCacheAsync(List<object> data)
        {
            Dictionary<Shop, PriceModel?>? allProce = new Dictionary<Shop, PriceModel?>();
            try
            {
                string mainColor = data[_settings.GoogleSheet.ColumnIndex.SnappShopColor].ToString().Trim();
                foreach (var shop in Enum.GetValues<Shop>())
                {
                    string link = "";
                    string color = "";

                    if (ShopMappings(_settings).TryGetValue(shop, out var mapping))
                    {
                        ShopCreator? shopCreator = mapping.shopCreator;
                        if (shopCreator == null || !shopCreator.IsActive)
                        {
                            allProce.Add(shop, null);
                            continue;
                        }
                        link = data[mapping.linkIndex].ToString().Trim();
                        color = data[mapping.colorIndex].ToString().Trim();
                    }

                    if (link.IsNullOrEmpty() || link == "-" || link == "_")
                    {
                        //allProce.Add(shop, new PriceModel { shop = shop });
                        allProce.Add(shop, null);
                        continue;
                    }
                    if (color.IsNullOrEmpty() || color == "-" || color == "_")
                    {
                        color = mainColor;
                    }
                    if (color.IsNullOrEmpty() || color == "-" || color == "_")
                    {
                        //allProce.Add(shop, new PriceModel { shop = shop });
                        allProce.Add(shop, null);
                        continue;
                    }

                    link = link.UrlCorrection();

                    List<ProductShopViewModel> productList = _cache.Get<List<ProductShopViewModel>>(link);
                    if (productList != null && productList.Count > 0)
                    {
                        var product = productList.FirstOrDefault(x => x.Color.Contains(color) && x.IsInBox);
                        if (product == null)
                        {
                            //allProce.Add(shop, new PriceModel { shop = shop });
                            allProce.Add(shop, null);
                            continue;
                        }
                        bool isViravin = product.Seller.Trim() == _settings.ViravinNameInSnappShop;
                        bool isNoCompetitor = (isViravin && productList.Count == 1);

                        PriceModel priceModel = new PriceModel
                        {
                            shop = shop,
                            ProductColor = product.Color,
                            ProductName = product.Name,
                            ProductSeller = product.Seller,
                            ProductWarranty = product.Warranty ?? "",
                            ProductDeliveryType = product.DeliveryType,
                            IsViravin = isViravin,
                            IsNoCompetitor = isNoCompetitor,
                            ProductPrice = product.PriceWithDiscount > 0 ? product.PriceWithDiscount : product.Price,
                            BuyPrice = product.PriceWithDiscount > 0 ? product.PriceWithDiscount : product.Price,
                            PriceWithDiscount = product.PriceWithDiscount > 0 ? product.PriceWithDiscount : (decimal?)null,
                            ProductLink = product.Link,
                            IsInBox = product.IsInBox,
                            CanGetBox = product.IsInBox
                        };
                        allProce.Add(shop, priceModel);
                    }
                    else
                    {
                        //allProce.Add(shop, new PriceModel { shop = shop });
                        allProce.Add(shop, null);
                    }
                }
            }
            catch (Exception ex) 
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
            }

            return allProce;
        }

        public long GetLowestPrice(List<ProductShopViewModel> priceList)
        {
            long minPrice = long.MaxValue;
            foreach (var product in priceList)
            {
                long price = product.PriceWithDiscount > 0 ? product.PriceWithDiscount : product.Price;
                if (minPrice > price)
                {
                    minPrice = price;
                }
            }
            if (minPrice > 0 & minPrice != long.MaxValue)
            {
                return minPrice;
            }
            else
            {
                return 0;
            }
        }

        public ProductShopViewModel? GetLowestPriceWithLink(List<ProductShopViewModel> priceList)
        {
            ProductShopViewModel? result = null;

            long minPrice = long.MaxValue;
            foreach (var product in priceList)
            {
                long price = product.PriceWithDiscount > 0 ? product.PriceWithDiscount : product.Price;
                if (minPrice > price)
                {
                    minPrice = price;
                    result = product;
                }
            }
            if (minPrice > 0 & minPrice != long.MaxValue)
            {
                return result;
            }
            else
            {
                return null;
            }
        }
        #endregion
    }
}
