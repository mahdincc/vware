using Crawler.Core;
using Domains.Enums;
using Domains.Models.Calculator;
using Domains.ViewModels;
using GiliX.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;
using VWare.Calculator.Service.Base;
using VWare.Calculator.Service.Cache;

namespace VWare.Calculator.Service.Infrastructure;

public class Price : BaseClass
{
    #region Fields and Variables
    private static readonly Serilog.ILogger _logger = Log.ForContext<Price>();
    private static readonly HashSet<Shop> _supplierShops = Enum.GetValues<Shop>()
        .Where(s => s != Shop.SnappShop)
        .ToHashSet();
    private SettingsModel _settings => _settingsMonitor.CurrentValue;
    private readonly IOptionsMonitor<SettingsModel> _settingsMonitor;
    private readonly CacheService _cache;
    private readonly DbService _dbService;
    #endregion

    #region Constructor
    public Price(IOptionsMonitor<SettingsModel> settingsMonitor, CacheService cache, DbService dbService)
    {
        _settingsMonitor = settingsMonitor;
        _cache = cache;
        _dbService = dbService;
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

            _cache.Set<List<ProductShopViewModel>>(link, productList, DateTimeOffset.Now.AddHours(2));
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
            //shop = shop,
            ProductColor = product.Color,
            ProductName = product.Name,
            ProductSeller = product.Seller,
            ProductWarranty = product.Warranty ?? "",
            ProductDeliveryType = product.DeliveryType,
            IsViravin = isViravin,
            IsNoCompetitor = isNoCompetitor,
            ProductPrice = product.PriceWithDiscount > 0 ? product.PriceWithDiscount : product.Price,
            BuyPrice = product.PriceWithDiscount > 0 ? product.PriceWithDiscount : product.Price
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
            //    _logger.Warning($"{link}");
            //}
            _cache.Set<List<ProductShopViewModel>>(link, productList, DateTimeOffset.Now.AddHours(2));
        }
    }

    public async Task<Dictionary<Shop, PriceModel?>?> GetPriceListFromCacheAsync(List<object> data)
    {
        await Task.Delay(1);

        if (data == null)
        {
            _logger.Warning("{Method}: data row was null in cache mode. Skipping.", GetThis());
            return null;
        }

        var result = new Dictionary<Shop, PriceModel?>();

        try
        {
            // رنگ اصلی SnappShop از شیت
            var mainColorCell = data.ElementAtOrDefault(_settings.GoogleSheet.ColumnIndex.SnappShopColor);
            var mainColor = mainColorCell?.ToString()?.Trim();

            if (string.IsNullOrWhiteSpace(mainColor))
            {
                _logger.Warning("{Method}: Missing SnappShop color for row in cache mode. Skipping.", GetThis());
                return null;
            }

            // برای هر شاپ
            foreach (var shop in Enum.GetValues<Shop>().Where(IsSupplierShop))
            {
                PriceModel? priceModel = null;

                if (!ShopMappings(_settings).TryGetValue(shop, out var mapping))
                {
                    // برای این شاپ مپینگ نداریم
                    result[shop] = null;
                    continue;
                }

                var shopCreator = mapping.shopCreator;
                if (shopCreator == null || !shopCreator.IsActive)
                {
                    result[shop] = null;
                    continue;
                }

                // لینک و رنگ از همان ردیف شیت
                var linkValue = data.ElementAtOrDefault(mapping.linkIndex)?.ToString();
                var colorValue = data.ElementAtOrDefault(mapping.colorIndex)?.ToString();

                if (string.IsNullOrWhiteSpace(linkValue))
                {
                    _logger.Information("{Method}: No link for {Shop} (cache mode). Row skipped.", GetThis(), shop);
                    result[shop] = null;
                    continue;
                }

                var color = string.IsNullOrWhiteSpace(colorValue)
                    ? mainColor
                    : colorValue.Trim();

                if (string.IsNullOrWhiteSpace(color))
                {
                    _logger.Warning("{Method}: No usable color for {Shop} (cache mode). Row skipped.", GetThis(), shop);
                    result[shop] = null;
                    continue;
                }

                // استفاده از متد موجود که از کش می‌خواند و در صورت نیاز crawl می‌کند
                priceModel = await GetShopPriceAsync(shopCreator, shop, mainColor, linkValue, color);

                result[shop] = priceModel;
            }
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                msg += $", Inner: {ex.InnerException.Message}";

            _logger.Error("{Method}: {Message}", GetThis(), msg);
        }

        return result;
    }

    public async Task<Dictionary<Shop, PriceModel?>?> GetPriceListFromDBAsync(List<object> data)
    {
        await Task.Delay(1);

        // دقت: اگر کل ردیف null بود، همون اول ردش کن
        if (data == null)
        {
            _logger.Warning("{Method}: data row was null. Skipping.", GetThis());
            return null;
        }

        var allProce = new Dictionary<Shop, PriceModel?>();
        var dbContext = _dbService.DbContext();

        try
        {
            // رنگ اصلی SnappShop از شیت – کاملاً ایمن
            var mainColorCell = data.ElementAtOrDefault(_settings.GoogleSheet.ColumnIndex.SnappShopColor);
            var mainColor = mainColorCell?.ToString()?.Trim();

            if (string.IsNullOrWhiteSpace(mainColor))
            {
                _logger.Warning("{Method}: Missing SnappShop color for row. Skipping.", GetThis());
                return null;
            }

            // Active crawler فقط یک‌بار گرفته می‌شود
            var crawler = await dbContext.Crawlers
                .AsNoTracking()
                .FirstOrDefaultAsync(q => q.IsActive, System.Threading.CancellationToken.None);

            if (crawler == null)
            {
                _logger.Error("{Method}: No active crawler found in DB.", GetThis());
                return null;
            }

            // برای هر فروشگاه
            foreach (var shop in Enum.GetValues<Shop>().Where(IsSupplierShop))
            {
                try
                {
                    // پیش‌فرض: این شاپ داده ندارد / یا قابل استفاده نیست
                    allProce[shop] = null;

                    if (shop == Shop.SnappShop)
                    {
                        continue;
                    }

                    if (!ShopMappings(_settings).TryGetValue(shop, out var mapping))
                    {
                        // اصلاً مپینگ برای این شاپ تعریف نشده
                        continue;
                    }

                    var shopCreator = mapping.shopCreator;
                    if (shopCreator == null || !shopCreator.IsActive)
                    {
                        // شاپ غیرفعال
                        continue;
                    }

                    // ایمنی روی ایندکس‌ها
                    if (mapping.linkIndex < 0 || mapping.colorIndex < 0)
                    {
                        _logger.Warning("{Method}: Invalid mapping indexes for {Shop}.", GetThis(), shop);
                        continue;
                    }

                    // سلول لینک و رنگ برای این شاپ
                    var linkCell = data.ElementAtOrDefault(mapping.linkIndex);
                    var colorCell = data.ElementAtOrDefault(mapping.colorIndex);

                    var linkValue = linkCell?.ToString();
                    var colorValue = colorCell?.ToString();

                    // اگر لینک خالیه، بی‌خیال این شاپ شو
                    if (string.IsNullOrWhiteSpace(linkValue))
                    {
                        _logger.Information("{Method}: No link for {Shop}. Row skipped.", GetThis(), shop);
                        continue;
                    }

                    // رنگ شاپ اگر خالی باشد، از mainColor استفاده می‌کنیم
                    var color = string.IsNullOrWhiteSpace(colorValue)
                        ? mainColor
                        : colorValue.Trim();

                    if (string.IsNullOrWhiteSpace(color))
                    {
                        _logger.Warning("{Method}: No usable color for {Shop}. Row skipped.", GetThis(), shop);
                        continue;
                    }

                    // نرمال‌سازی لینک
                    var normalizedLink = linkValue.Trim().UrlCorrection();
                    if (string.IsNullOrWhiteSpace(normalizedLink))
                    {
                        _logger.Warning("{Method}: Normalized link empty for {Shop}. Row skipped.", GetThis(), shop);
                        continue;
                    }

                    // گرفتن محصولات این لینک برای crawler فعلی
                    var productList = await dbContext.Products
                        .Where(q => q.Link == normalizedLink && q.CrawlerId == crawler.Id)
                        .ToListAsync(System.Threading.CancellationToken.None);

                    if (productList == null || productList.Count == 0)
                    {
                        // هیچ محصولی برای این لینک در این crawler نیست
                        continue;
                    }

                    // پیدا کردن محصول مناسب (رنگ + IsInBox)
                    var product = productList.FirstOrDefault(x =>
                        !string.IsNullOrWhiteSpace(x.Color) &&
                        x.Color.Contains(color) &&
                        x.IsInBox);

                    if (product == null)
                    {
                        // محصول مناسب پیدا نشد
                        continue;
                    }

                    var sellerName = product.Seller?.Trim() ?? string.Empty;
                    var viravinName = _settings.ViravinNameInSnappShop ?? string.Empty;

                    bool isViravin = !string.IsNullOrEmpty(viravinName) &&
                                     sellerName.Equals(viravinName, StringComparison.Ordinal);

                    bool isNoCompetitor = isViravin && productList.Count == 1;

                    var priceModel = new PriceModel
                    {
                        shop = shop,
                        ProductColor = product.Color,
                        ProductName = product.Name ?? string.Empty,
                        ProductSeller = sellerName,
                        ProductWarranty = product.Warranty ?? string.Empty,
                        ProductDeliveryType = product.DeliveryType ?? string.Empty,
                        IsViravin = isViravin,
                        IsNoCompetitor = isNoCompetitor,
                        ProductPrice = product.PriceWithDiscount > 0 ? product.PriceWithDiscount : product.Price,
                        ProductLink = product.Link,
                        ProductId = product.Id,
                        BuyPrice = product.PriceWithDiscount > 0 ? product.PriceWithDiscount : product.Price
                    };

                    // این شاپ، قیمت معتبر دارد
                    allProce[shop] = priceModel;
                }
                catch (Exception ex)
                {
                    // catch سطح شاپ – اجازه نمی‌دهیم یک باگ، کل row را منفجر کند
                    var msg = ex.Message;
                    if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                        msg += $", Inner: {ex.InnerException.Message}";

                    _logger.Error("{Method}: Error while processing shop {Shop}. {Message}", GetThis(), shop, msg);
                    // allProce[shop] قبلاً null ست شده، پس همین می‌ماند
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
            _logger.Error("{Method}: {Message}", GetThis(), msg);
        }
        finally
        {
            dbContext.Dispose();
        }

        return allProce;
    }

    private static bool IsSupplierShop(Shop shop) => _supplierShops.Contains(shop);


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

