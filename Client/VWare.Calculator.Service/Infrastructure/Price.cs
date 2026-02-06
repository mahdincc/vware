using Crawler.Core;
using Domains.Enums;
using Domains.Models.Calculator;
using Domains.ViewModels;
using GiliX.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;
using System.Linq;
using System.Text.RegularExpressions;
using VWare.Calculator.Service.Base;
using VWare.Calculator.Service.Cache;
using VWare.Calculator.Service.Configuration;

using ShopEnum = Domains.Enums.Shop;

namespace VWare.Calculator.Service.Infrastructure;

public class Price : BaseClass
{
    #region Fields and Variables
    private static readonly Serilog.ILogger _logger = Log.ForContext<Price>();

    /// <summary>
    /// TEMPORARY HOTFIX: Set to true to disable color alias matching.
    /// When disabled, only exact/substring matches are allowed for supplier variant selection.
    /// Set to false to re-enable alias matching.
    /// </summary>
    internal const bool DisableColorAlias = true;

    private static readonly HashSet<ShopEnum> _supplierShops = Enum.GetValues<ShopEnum>()
        .Where(s => s != ShopEnum.SnappShop)
        .ToHashSet();
    private static readonly HashSet<ShopEnum> _offlineManualShops = new()
    {
        ShopEnum.OfflinePurchased,
        ShopEnum.OfflineInput1,
        ShopEnum.OfflineInput2
    };
    private static readonly Regex WarrantyMonthsRegex = new(@"\d+", RegexOptions.Compiled);
    private SettingsModel _settings => _settingsMonitor.CurrentValue;
    private readonly IOptionsMonitor<SettingsModel> _settingsMonitor;
    private readonly IOptionsMonitor<CalculatorFeatureFlags> _featureFlagsMonitor;
    private CalculatorFeatureFlags _featureFlags => _featureFlagsMonitor.CurrentValue;
    private readonly CacheService _cache;
    private readonly DbService _dbService;
    private readonly SupplierOfferReader _offerReader;
    #endregion

    #region Constructor
    public Price(
        IOptionsMonitor<SettingsModel> settingsMonitor,
        IOptionsMonitor<CalculatorFeatureFlags> featureFlagsMonitor,
        CacheService cache,
        DbService dbService,
        SupplierOfferReader offerReader)
    {
        _settingsMonitor = settingsMonitor;
        _featureFlagsMonitor = featureFlagsMonitor;
        _cache = cache;
        _dbService = dbService;
        _offerReader = offerReader;
    }
    #endregion

    #region Methods

    public async Task<PriceModel?> GetShopPriceAsync(ShopCreator shopCreator, ShopEnum shop, string mainColor, string link, string color, string? warrantyText, int? warrantyMonthsRequested)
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

        var normalizedColor = color.Trim();

        if (_settings.TrustSheetColorMapping)
        {
            _logger.Debug("{Method}: {Shop}: Using exact color match (TrustSheetColorMapping=true). Color='{Color}'", GetThis(), shop, normalizedColor);
        }

        var candidates = productList
            .Where(x => !string.IsNullOrWhiteSpace(x.Color) &&
                        MatchesColorWithSettings(x.Color, normalizedColor) &&
                        x.IsInBox &&
                        GetProductPriceValue(x).HasValue)
            .ToList();

        if (!candidates.Any())
        {
            //return new PriceModel { shop = shop };
            var availableColors = productList
                .Where(p => !string.IsNullOrWhiteSpace(p.Color))
                .Select(p => p.Color!)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var availableColorsText = availableColors.Any()
                ? string.Join(", ", availableColors)
                : "none";

            var matchMode = _settings.TrustSheetColorMapping ? "exact" : "substring";
            _logger.Warning("{Method}: {Shop}: No variants found for color '{Color}' on {Link}. MatchMode={MatchMode}. Available colors: {AvailableColors}.", GetThis(), shop, normalizedColor, link, matchMode, availableColorsText);
            return null;
        }

        if (warrantyMonthsRequested.HasValue)
        {
            var matches = candidates
                .Where(p => ExtractWarrantyMonths(p.Warranty) == warrantyMonthsRequested.Value)
                .ToList();

            if (!matches.Any())
            {
                var availableMonths = candidates
                    .Select(p => ExtractWarrantyMonths(p.Warranty))
                    .Where(m => m.HasValue)
                    .Select(m => m!.Value)
                    .Distinct()
                    .OrderBy(m => m)
                    .ToList();

                var availableMonthsText = availableMonths.Any()
                    ? string.Join(", ", availableMonths)
                    : "none";

                _logger.Warning("{Method}: {Shop}: No variants found for warranty '{WarrantyText}' (months={WarrantyMonths}) on {Link}. Available warranties: {Available}.",
                    GetThis(), shop, warrantyText ?? string.Empty, warrantyMonthsRequested.Value, link, availableMonthsText);
                return null;
            }

            candidates = matches;
        }

        var selected = candidates
            .OrderBy(p => GetProductPriceValue(p)!.Value)
            .FirstOrDefault();

        if (selected == null)
        {
            return null;
        }

        var purchasePrice = GetProductPriceValue(selected)!.Value;
        if (purchasePrice <= 0)
        {
            return null;
        }

        bool isViravin = selected.Seller.Trim() == _settings.ViravinNameInSnappShop;
        bool isNoCompetitor = (isViravin && productList.Count == 1);

        PriceModel priceModel = new PriceModel
        {
            shop = shop,
            ProductColor = selected.Color,
            ProductName = selected.Name,
            ProductSeller = selected.Seller,
            ProductWarranty = selected.Warranty ?? "",
            ProductDeliveryType = selected.DeliveryType,
            IsViravin = isViravin,
            IsNoCompetitor = isNoCompetitor,
            ProductPrice = purchasePrice,
            BuyPrice = purchasePrice,
            PriceWithDiscount = selected.PriceWithDiscount > 0 ? selected.PriceWithDiscount : (decimal?)null,
            ProductLink = selected.Link,
            IsInBox = selected.IsInBox,
            CanGetBox = selected.IsInBox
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
            _cache.Set<List<ProductShopViewModel>>(link, productList, DateTimeOffset.UtcNow.AddHours(2));
        }
    }

    public async Task<Dictionary<ShopEnum, PriceModel?>?> GetPriceListFromCacheAsync(List<object> data)
    {
        // TODO: Manual offline buy prices are applied in Core as buyPriceOverride only; persist as a synthetic ManualOffline supplier row or a dedicated column once the DB schema supports it.

        if (data == null)
        {
            _logger.Warning("{Method}: data row was null in cache mode. Skipping.", GetThis());
            return null;
        }

        var result = new Dictionary<ShopEnum, PriceModel?>();

        try
        {
            // رنگ اصلی SnappShop از شیت
            var mainColorCell = data.ElementAtOrDefault(_settings.GoogleSheet.ColumnIndex.SnappShopColor);
            var mainColor = mainColorCell?.ToString()?.Trim();
            var snappWarrantyCell = data.ElementAtOrDefault(_settings.GoogleSheet.ColumnIndex.SnappShopWarranty);
            var snappWarrantyText = snappWarrantyCell?.ToString()?.Trim();
            var warrantyMonthsRequested = ExtractWarrantyMonths(snappWarrantyText);

            if (string.IsNullOrWhiteSpace(mainColor))
            {
                _logger.Warning("{Method}: Missing SnappShop color for row in cache mode. Skipping.", GetThis());
                return null;
            }

            // برای هر شاپ
            foreach (var shop in Enum.GetValues<ShopEnum>().Where(IsSupplierShop))
            {
                PriceModel? priceModel = null;

                if (!ShopMappings(_settings).TryGetValue(shop, out var mapping))
                {
                    // برای این شاپ مپینگ نداریم
                    result[shop] = null;
                    continue;
                }

                var shopCreator = mapping.Creator;
                if (shopCreator == null || !shopCreator.IsActive)
                {
                    result[shop] = null;
                    continue;
                }

                // لینک و رنگ از همان ردیف شیت
                var linkValue = data.ElementAtOrDefault(mapping.LinkColumn)?.ToString();
                var colorValue = data.ElementAtOrDefault(mapping.ColorColumn)?.ToString();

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
                priceModel = await GetShopPriceAsync(shopCreator, shop, mainColor, linkValue, color, snappWarrantyText, warrantyMonthsRequested);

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

    public async Task<Dictionary<ShopEnum, PriceModel?>?> GetPriceListFromDBAsync(List<object> data)
    {
        // Offline manual sheet columns (81/82/83) are persisted as offline suppliers and flow through this standard supplier lookup.

        // دقت: اگر کل ردیف null بود، همون اول ردش کن
        if (data == null)
        {
            _logger.Warning("{Method}: data row was null. Skipping.", GetThis());
            return null;
        }

        var allProce = new Dictionary<ShopEnum, PriceModel?>();
        using var scope = _dbService.CreateDbContext();
        var dbContext = scope.Context;

        try
        {
            // رنگ اصلی SnappShop از شیت – کاملاً ایمن
            var mainColorCell = data.ElementAtOrDefault(_settings.GoogleSheet.ColumnIndex.SnappShopColor);
            var mainColor = mainColorCell?.ToString()?.Trim();
            var snappWarrantyCell = data.ElementAtOrDefault(_settings.GoogleSheet.ColumnIndex.SnappShopWarranty);
            var snappWarrantyText = snappWarrantyCell?.ToString()?.Trim();
            var warrantyMonthsRequested = ExtractWarrantyMonths(snappWarrantyText);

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
            foreach (var shop in Enum.GetValues<ShopEnum>().Where(IsSupplierShop))
            {
                try
                {
                    // پیش‌فرض: این شاپ داده ندارد / یا قابل استفاده نیست
                    allProce[shop] = null;

                    if (shop == ShopEnum.SnappShop)
                    {
                        continue;
                    }

                    if (!ShopMappings(_settings).TryGetValue(shop, out var mapping))
                    {
                        // اصلاً مپینگ برای این شاپ تعریف نشده
                        continue;
                    }

                    var isOfflineManual = IsOfflineManualShop(shop);
                    var shopCreator = mapping.Creator;
                    if (!isOfflineManual && (shopCreator == null || !shopCreator.IsActive))
                    {
                        // شاپ غیرفعال
                        continue;
                    }

                    // ایمنی روی ایندکس‌ها
                    if (mapping.LinkColumn < 0 || mapping.ColorColumn < 0)
                    {
                        _logger.Warning("{Method}: Invalid mapping indexes for {Shop}.", GetThis(), shop);
                        continue;
                    }

                    // سلول لینک و رنگ برای این شاپ
                    var linkCell = data.ElementAtOrDefault(mapping.LinkColumn);
                    var colorCell = data.ElementAtOrDefault(mapping.ColorColumn);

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
                    Domains.Product? product;

                      if (shop == ShopEnum.Zitro)
                      {
                          product = SelectZitroProduct(productList, color, warrantyMonthsRequested, normalizedLink, snappWarrantyText);
                      }
                      else
                      {
                          product = SelectProductVariantWithWarranty(productList, shop, color, warrantyMonthsRequested, normalizedLink, snappWarrantyText);
                      }

                    if (product == null)
                    {
                        // ъенэщ ъыЯла ??зЯ ымз
                        continue;
                    }

                    var sellerName = product.Seller?.Trim() ?? string.Empty;
                    var viravinName = _settings.ViravinNameInSnappShop ?? string.Empty;

                    bool isViravin = !string.IsNullOrEmpty(viravinName) &&
                                     sellerName.Equals(viravinName, StringComparison.Ordinal);

                    bool isNoCompetitor = isViravin && productList.Count == 1;

                    var selectedSupplierPrice = SelectSupplierPrice(product, shop);
                    if (!selectedSupplierPrice.HasValue)
                    {
                        continue;
                    }

                    var purchasePrice = selectedSupplierPrice.Value;
                    if (shop == ShopEnum.GooshiOnline)
                    {
                        _logger.Information("{Method}: {Shop}: Using GooshiOnline supplier price from Products.Price (ignoring PriceWithDiscount). Link={Link}, Price={Price}, PriceWithDiscount={PriceWithDiscount}.",
                            GetThis(), shop, normalizedLink, product.Price, product.PriceWithDiscount);
                    }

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
                        ProductPrice = purchasePrice,
                        BuyPrice = purchasePrice,
                        PriceWithDiscount = product.PriceWithDiscount > 0 ? product.PriceWithDiscount : (decimal?)null,
                        ProductLink = product.Link,
                        ProductId = product.Id,
                        IsInBox = product.IsInBox,
                        CanGetBox = product.IsInBox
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

        return allProce;
    }

    /// <summary>
    /// Read supplier prices from VWareCrawlerDB (SupplierOfferPrices table).
    /// This is the new method that reads from the separate Crawler database.
    /// Only uses prices from suppliers that were crawled in the most recent crawler run session.
    /// </summary>
    public async Task<Dictionary<ShopEnum, PriceModel?>?> GetPriceListFromCrawlerDBAsync(List<object> data)
    {
        if (data == null)
        {
            _logger.Warning("{Method}: data row was null. Skipping.", GetThis());
            return null;
        }

        // Route to new schema when feature flag is enabled
        if (_featureFlags.ReadFromNewSchema)
        {
            return await GetPriceListFromNewSchemaAsync(data);
        }

        var allPrices = new Dictionary<ShopEnum, PriceModel?>();
        using var scope = _dbService.CreateDbContext();
        var dbContext = scope.Context;

        try
        {
            // Get main color from SnappShop column
            var mainColorCell = data.ElementAtOrDefault(_settings.GoogleSheet.ColumnIndex.SnappShopColor);
            var mainColor = mainColorCell?.ToString()?.Trim();
            var snappWarrantyCell = data.ElementAtOrDefault(_settings.GoogleSheet.ColumnIndex.SnappShopWarranty);
            var snappWarrantyText = snappWarrantyCell?.ToString()?.Trim();
            var warrantyMonthsRequested = ExtractWarrantyMonths(snappWarrantyText);

            if (string.IsNullOrWhiteSpace(mainColor))
            {
                _logger.Warning("{Method}: Missing SnappShop color for row. Skipping.", GetThis());
                return null;
            }

            // Get shops from the most recent crawler run session
            var recentCrawlerShops = await GetRecentCrawlerRunShopsAsync(dbContext);
            if (recentCrawlerShops == null || recentCrawlerShops.Count == 0)
            {
                _logger.Warning("{Method}: No recent crawler runs found. Will use all suppliers.", GetThis());
                // Fall back to all suppliers if no recent runs
                recentCrawlerShops = null;
            }
            else
            {
                _logger.Information("{Method}: Recent crawler session includes {Count} shops: {Shops}",
                    GetThis(), recentCrawlerShops.Count, string.Join(", ", recentCrawlerShops));
            }

            // For each supplier shop
            foreach (var shop in Enum.GetValues<ShopEnum>().Where(IsSupplierShop))
            {
                try
                {
                    allPrices[shop] = null;

                    if (shop == ShopEnum.SnappShop)
                    {
                        continue;
                    }

                    // Skip shops that weren't in the most recent crawler run session
                    if (recentCrawlerShops != null && !recentCrawlerShops.Contains(shop))
                    {
                        _logger.Debug("{Method}: Skipping {Shop} - not in recent crawler session.", GetThis(), shop);
                        continue;
                    }

                    if (!ShopMappings(_settings).TryGetValue(shop, out var mapping))
                    {
                        continue;
                    }

                    var isOfflineManual = IsOfflineManualShop(shop);
                    var shopCreator = mapping.Creator;
                    if (!isOfflineManual && (shopCreator == null || !shopCreator.IsActive))
                    {
                        continue;
                    }

                    if (mapping.LinkColumn < 0 || mapping.ColorColumn < 0)
                    {
                        _logger.Warning("{Method}: Invalid mapping indexes for {Shop}.", GetThis(), shop);
                        continue;
                    }

                    var linkCell = data.ElementAtOrDefault(mapping.LinkColumn);
                    var colorCell = data.ElementAtOrDefault(mapping.ColorColumn);

                    var linkValue = linkCell?.ToString();
                    var colorValue = colorCell?.ToString();

                    if (string.IsNullOrWhiteSpace(linkValue))
                    {
                        _logger.Information("{Method}: No link for {Shop}. Row skipped.", GetThis(), shop);
                        continue;
                    }

                    var color = string.IsNullOrWhiteSpace(colorValue)
                        ? mainColor
                        : colorValue.Trim();

                    if (string.IsNullOrWhiteSpace(color))
                    {
                        _logger.Warning("{Method}: No usable color for {Shop}. Row skipped.", GetThis(), shop);
                        continue;
                    }

                    var normalizedLink = linkValue.Trim().UrlCorrection();
                    if (string.IsNullOrWhiteSpace(normalizedLink))
                    {
                        _logger.Warning("{Method}: Normalized link empty for {Shop}. Row skipped.", GetThis(), shop);
                        continue;
                    }

                    // Match Crawler's URL normalization: lowercase for non-Zitro shops
                    if (shop != ShopEnum.Zitro)
                    {
                        normalizedLink = normalizedLink.ToLowerInvariant();
                    }

                    // Query SupplierOfferPrices
                    var supplierName = shop.ToString();
                    var normalizedColor = color.Trim();

                    // Build query for this supplier
                    var query = dbContext.SupplierOfferPrices
                        .AsNoTracking()
                        .Where(x => x.SupplierName == supplierName &&
                                    x.SupplierUrl == normalizedLink &&
                                    x.Status == "OK" &&
                                    x.Price.HasValue &&
                                    x.Price > 0);

                    // Get all matching offers for color matching
                    var offers = await query.ToListAsync(System.Threading.CancellationToken.None);

                    if (offers == null || offers.Count == 0)
                    {
                        continue;
                    }

                    if (_settings.TrustSheetColorMapping)
                    {
                        _logger.Debug("{Method}: {Shop}: Using exact color match (TrustSheetColorMapping=true). Color='{Color}'", GetThis(), shop, normalizedColor);
                    }

                    // Filter by color match
                    var colorMatches = offers
                        .Where(x => !string.IsNullOrWhiteSpace(x.ColorKey) && MatchesColorWithSettings(x.ColorKey, normalizedColor))
                        .ToList();

                    if (colorMatches.Count == 0)
                    {
                        var availableColors = offers
                            .Select(x => x.ColorKey)
                            .Where(c => !string.IsNullOrWhiteSpace(c))
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToList();

                        var availableColorsText = availableColors.Any()
                            ? string.Join(", ", availableColors)
                            : "none";

                        var matchMode = _settings.TrustSheetColorMapping ? "exact" : "substring";
                        _logger.Warning("{Method}: {Shop}: No variants found for color '{Color}' on {Link}. MatchMode={MatchMode}. Available colors: {AvailableColors}.",
                            GetThis(), shop, normalizedColor, normalizedLink, matchMode, availableColorsText);
                        continue;
                    }

                    var filteredOffers = colorMatches;

                    // Apply warranty filter if requested
                    if (warrantyMonthsRequested.HasValue)
                    {
                        var warrantyMatches = filteredOffers
                            .Where(x => x.WarrantyMonths == warrantyMonthsRequested.Value)
                            .ToList();

                        if (warrantyMatches.Count == 0)
                        {
                            var availableMonths = filteredOffers
                                .Select(x => x.WarrantyMonths)
                                .Where(m => m.HasValue)
                                .Select(m => m!.Value)
                                .Distinct()
                                .OrderBy(m => m)
                                .ToList();

                            var availableMonthsText = availableMonths.Any()
                                ? string.Join(", ", availableMonths)
                                : "none";

                            _logger.Warning("{Method}: {Shop}: No variants found for warranty (months={WarrantyMonths}) on {Link}. Available months: {Available}.",
                                GetThis(), shop, warrantyMonthsRequested.Value, normalizedLink, availableMonthsText);
                            continue;
                        }

                        filteredOffers = warrantyMatches;
                    }

                    // Select the lowest price offer
                    var selectedOffer = filteredOffers
                        .OrderBy(x => x.Price!.Value)
                        .FirstOrDefault();

                    if (selectedOffer == null || !selectedOffer.Price.HasValue)
                    {
                        continue;
                    }

                    var purchasePrice = (long)selectedOffer.Price.Value;

                    var priceModel = new PriceModel
                    {
                        shop = shop,
                        ProductColor = selectedOffer.ColorKey,
                        ProductName = string.Empty,
                        ProductSeller = string.Empty,
                        ProductWarranty = selectedOffer.WarrantyMonths.HasValue
                            ? $"{selectedOffer.WarrantyMonths} ماه"
                            : string.Empty,
                        ProductDeliveryType = string.Empty,
                        // CrawlerDB path queries competitor supplier sites, not SnappShop BuyBox.
                        // IsViravin/IsNoCompetitor only apply to SnappShop marketplace data.
                        IsViravin = false,
                        IsNoCompetitor = false,
                        ProductPrice = purchasePrice,
                        BuyPrice = purchasePrice,
                        PriceWithDiscount = null,
                        ProductLink = selectedOffer.SupplierUrl,
                        IsInBox = true,
                        CanGetBox = true,
                        LastCrawledAtUtc = selectedOffer.LastCrawledAtUtc
                    };

                    allPrices[shop] = priceModel;
                    _logger.Debug("{Method}: {Shop}: Found price {Price} for color '{Color}' on {Link}.",
                        GetThis(), shop, purchasePrice, normalizedColor, normalizedLink);
                }
                catch (Exception ex)
                {
                    var msg = ex.Message;
                    if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                        msg += $", Inner: {ex.InnerException.Message}";

                    _logger.Error("{Method}: Error while processing shop {Shop}. {Message}", GetThis(), shop, msg);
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

        return allPrices;
    }

      private static bool IsSupplierShop(ShopEnum shop) => _supplierShops.Contains(shop);
      private static bool IsOfflineManualShop(ShopEnum shop) => _offlineManualShops.Contains(shop);

      private static long? GetProductPriceValue(ProductShopViewModel product)
      {
          if (product.PriceWithDiscount > 0) return product.PriceWithDiscount;
          if (product.Price > 0) return product.Price;
          return null;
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
        if (minPrice > 0 && minPrice != long.MaxValue)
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
        if (minPrice > 0 && minPrice != long.MaxValue)
        {
            return result;
        }
        else
        {
            return null;
        }
    }

      private Domains.Product? SelectZitroProduct(List<Domains.Product> productList, string colorFilter, int? warrantyFilterMonths, string link, string? warrantyText)
      {
          var normalizedColor = colorFilter?.Trim() ?? string.Empty;

          if (_settings.TrustSheetColorMapping)
          {
              _logger.Debug("{Method}: Zitro: Using exact color match (TrustSheetColorMapping=true). Color='{Color}'", GetThis(), normalizedColor);
          }

          var colorMatches = productList
              .Where(p => !string.IsNullOrWhiteSpace(p.Color) && MatchesColorWithSettings(p.Color, normalizedColor))
              .ToList();

          if (colorMatches.Count == 0)
          {
              var availableColors = productList
                  .Select(p => p.Color)
                  .Where(c => !string.IsNullOrWhiteSpace(c))
                  .Distinct(StringComparer.OrdinalIgnoreCase)
                  .ToList();

              var availableColorsText = availableColors.Any()
                  ? string.Join(", ", availableColors)
                  : "none";

              var matchMode = _settings.TrustSheetColorMapping ? "exact" : "substring";
              _logger.Warning("{Method}: Zitro: No variants found for color '{Color}' on {Link}. MatchMode={MatchMode}. Available colors: {AvailableColors}.", GetThis(), normalizedColor, link, matchMode, availableColorsText);
              return null;
          }

          var availableVariants = colorMatches.Where(IsZitroVariantAvailable).ToList();
          if (availableVariants.Count == 0)
          {
              _logger.Warning("{Method}: Zitro: Color '{Color}' exists but no available variants on {Link}.", GetThis(), normalizedColor, link);
              return null;
          }

          var filteredVariants = availableVariants;
          if (warrantyFilterMonths.HasValue)
          {
              var matchingWarranty = availableVariants
                  .Where(p => ExtractWarrantyMonths(p.Warranty) == warrantyFilterMonths.Value && GetProductPurchasePrice(p).HasValue)
                  .ToList();

              if (matchingWarranty.Count == 0)
              {
                  var availableMonths = availableVariants
                      .Select(p => ExtractWarrantyMonths(p.Warranty))
                      .Where(m => m.HasValue)
                      .Select(m => m.Value)
                      .Distinct()
                      .OrderBy(m => m)
                      .ToList();

                  var availableMonthsText = availableMonths.Any()
                      ? string.Join(", ", availableMonths)
                      : "none";

                  _logger.Warning("{Method}: Zitro: Requested warranty {WarrantyMonths} months for color '{Color}' not found on {Link}. Available months: {AvailableMonths}.",
                      GetThis(), warrantyFilterMonths.Value, normalizedColor, link, availableMonthsText);
                  return null;
              }

              filteredVariants = matchingWarranty;
          }

          var selected = filteredVariants
              .OrderBy(p => GetProductPurchasePrice(p)!.Value)
              .First();

          var purchasePrice = GetProductPurchasePrice(selected)!.Value;
          _logger.Information("{Method}: Zitro variant selected. Link={Link}, Color={Color}, WarrantyMonths={WarrantyMonths}, BasePrice={BasePrice}, PurchasePrice={PurchasePrice}.",
              GetThis(), link, normalizedColor, warrantyFilterMonths, selected.Price, purchasePrice);
          return selected;
      }

      private Domains.Product? SelectProductVariantWithWarranty(List<Domains.Product> productList, ShopEnum shop, string colorFilter, int? warrantyFilterMonths, string link, string? warrantyText)
      {
          var normalizedColor = colorFilter?.Trim() ?? string.Empty;

          if (_settings.TrustSheetColorMapping)
          {
              _logger.Debug("{Method}: {Shop}: Using exact color match (TrustSheetColorMapping=true). Color='{Color}'", GetThis(), shop, normalizedColor);
          }

          var colorMatches = productList
              .Where(p => !string.IsNullOrWhiteSpace(p.Color) && MatchesColorWithSettings(p.Color, normalizedColor) && p.IsInBox && GetProductPurchasePrice(p).HasValue)
              .ToList();

          if (colorMatches.Count == 0)
          {
              var availableColors = productList
                  .Select(p => p.Color)
                  .Where(c => !string.IsNullOrWhiteSpace(c))
                  .Distinct(StringComparer.OrdinalIgnoreCase)
                  .ToList();

              var availableColorsText = availableColors.Any()
                  ? string.Join(", ", availableColors)
                  : "none";

              var matchMode = _settings.TrustSheetColorMapping ? "exact" : "substring";
              _logger.Warning("{Method}: {Shop}: No variants found for color '{Color}' on {Link}. MatchMode={MatchMode}. Available colors: {AvailableColors}.",
                  GetThis(), shop, normalizedColor, link, matchMode, availableColorsText);
              return null;
          }

          var filteredVariants = colorMatches;

          if (warrantyFilterMonths.HasValue)
          {
              var matchingWarranty = colorMatches
                  .Where(p => ExtractWarrantyMonths(p.Warranty) == warrantyFilterMonths.Value)
                  .ToList();

              if (matchingWarranty.Count == 0)
              {
                  var availableMonths = colorMatches
                      .Select(p => ExtractWarrantyMonths(p.Warranty))
                      .Where(m => m.HasValue)
                      .Select(m => m.Value)
                      .Distinct()
                      .OrderBy(m => m)
                      .ToList();

                  var availableMonthsText = availableMonths.Any()
                      ? string.Join(", ", availableMonths)
                      : "none";

                  _logger.Warning("{Method}: {Shop}: No variants found for warranty '{WarrantyText}' (months={WarrantyMonths}) on {Link}. Available warranties: {Available}.",
                      GetThis(), shop, warrantyText ?? string.Empty, warrantyFilterMonths.Value, link, availableMonthsText);
                  return null;
              }

              filteredVariants = matchingWarranty;
          }

          var selected = filteredVariants
              .OrderBy(p => GetProductPurchasePrice(p)!.Value)
              .FirstOrDefault();

          return selected;
      }

      /// <summary>
      /// Matches color using substring/alias matching.
      /// </summary>
      internal static bool MatchesColor(string variantColor, string colorFilter)
      {
          if (string.IsNullOrWhiteSpace(variantColor) || string.IsNullOrWhiteSpace(colorFilter))
              return false;

          // Direct match or substring match
          if (variantColor.Contains(colorFilter, StringComparison.OrdinalIgnoreCase))
              return true;

          // HOTFIX: Skip alias matching when disabled
          if (DisableColorAlias)
              return false;

          // Alias match
          if (ColorAliasDictionary.Aliases.TryGetValue(colorFilter, out var aliasList))
          {
              foreach (var alias in aliasList)
              {
                  if (variantColor.Contains(alias, StringComparison.OrdinalIgnoreCase))
                      return true;
              }
          }

          return false;
      }

      /// <summary>
      /// Normalizes Persian/Arabic text to handle common character variations.
      /// This ensures that visually similar characters are treated as equal:
      /// - آ أ إ ا (various Alef forms) → ا
      /// - ي (Arabic Ya) → ی (Persian Ya)
      /// - ك (Arabic Kaf) → ک (Persian Kaf)
      /// - ة (Ta Marbuta) → ه (Heh)
      /// - ؤ → و, ئ → ی
      /// - Zero-width characters (ZWNJ, ZWJ) are removed
      /// </summary>
      private static string NormalizePersianArabic(string text)
      {
          if (string.IsNullOrWhiteSpace(text))
              return text ?? string.Empty;

          var result = new System.Text.StringBuilder(text.Length);
          foreach (var c in text)
          {
              // Skip zero-width and invisible characters entirely (don't add them to result)
              // Must match Crawler's ColorKeyNormalizer to ensure color matching works
              if (c == '\u200C' || c == '\u200D' || c == '\u200B' || c == '\uFEFF' || c == '\u0640')
                  continue;  // ZWNJ, ZWJ, ZWSP, BOM, Tatweel/Kashida - skip these

              var normalized = c switch
              {
                  'آ' => 'ا',  // U+0622 Alef with Madda Above → U+0627 Alef
                  'أ' => 'ا',  // U+0623 Alef with Hamza Above → U+0627 Alef
                  'إ' => 'ا',  // U+0625 Alef with Hamza Below → U+0627 Alef
                  'ٱ' => 'ا',  // U+0671 Alef Wasla → U+0627 Alef
                  'ؤ' => 'و',  // U+0624 Waw with Hamza → U+0648 Waw
                  'ئ' => 'ی',  // U+0626 Ya with Hamza → U+06CC Persian Ya
                  'ي' => 'ی',  // U+064A Arabic Ya → U+06CC Persian Ya
                  'ى' => 'ی',  // U+0649 Alef Maksura → U+06CC Persian Ya
                  'ك' => 'ک',  // U+0643 Arabic Kaf → U+06A9 Persian Kaf
                  'ة' => 'ه',  // U+0629 Ta Marbuta → U+0647 Heh
                  _ => c
              };
              result.Append(normalized);
          }

          // Normalize Unicode form and trim
          return result.ToString().Normalize(System.Text.NormalizationForm.FormC);
      }

      /// <summary>
      /// Performs exact color matching (case-insensitive, trimmed, Unicode normalized).
      /// Used when TrustSheetColorMapping is enabled to trust user's explicit color mapping.
      /// Applies Persian/Arabic normalization to handle character variations like آبی vs ابی.
      /// </summary>
      internal static bool MatchesColorExact(string variantColor, string colorFilter)
      {
          if (string.IsNullOrWhiteSpace(variantColor) || string.IsNullOrWhiteSpace(colorFilter))
              return false;

          var normalizedVariant = NormalizePersianArabic(variantColor.Trim());
          var normalizedFilter = NormalizePersianArabic(colorFilter.Trim());

          return normalizedVariant.Equals(normalizedFilter, StringComparison.OrdinalIgnoreCase);
      }

      /// <summary>
      /// Matches color based on settings: exact match when TrustSheetColorMapping is enabled,
      /// otherwise uses legacy substring/alias matching.
      /// </summary>
      private bool MatchesColorWithSettings(string variantColor, string colorFilter)
      {
          if (_settings.TrustSheetColorMapping)
          {
              return MatchesColorExact(variantColor, colorFilter);
          }
          return MatchesColor(variantColor, colorFilter);
      }

      private static long? GetProductPurchasePrice(Domains.Product product)
      {
          if (product.PriceWithDiscount > 0) return product.PriceWithDiscount;
          if (product.Price > 0) return product.Price;
          return null;
      }

      internal static long? SelectSupplierPrice(Domains.Product product, ShopEnum shop)
      {
          if (product == null)
          {
              return null;
          }

          if (shop == ShopEnum.GooshiOnline)
          {
              return product.Price > 0 ? product.Price : null;
          }

          if (product.PriceWithDiscount > 0)
          {
              return product.PriceWithDiscount;
          }

          if (product.Price > 0)
          {
              return product.Price;
          }

          return null;
      }

      private static bool IsZitroVariantAvailable(Domains.Product product)
      {
          return product.IsInBox && GetProductPurchasePrice(product).HasValue;
      }

    /// <summary>
    /// Extracts warranty months from warranty text (supports Persian and English numerals).
    /// </summary>
    internal static int? ExtractWarrantyMonths(string? warranty)
    {
        if (string.IsNullOrWhiteSpace(warranty))
        {
            return null;
        }

        var normalized = warranty.PersianToEnglish();
        var match = WarrantyMonthsRegex.Match(normalized);
        if (match.Success && int.TryParse(match.Value, out var months) && months > 0)
        {
            return months;
        }

        return null;
    }

    /// <summary>
    /// Read supplier prices from the new SupplierOffers table (Phase 1 schema).
    /// Uses SupplierOfferReader to query offers by Shop enum + Link, then applies
    /// the same color/warranty matching logic as GetPriceListFromCrawlerDBAsync.
    /// Activated when CalculatorFeatureFlags.ReadFromNewSchema is true.
    /// </summary>
    private async Task<Dictionary<ShopEnum, PriceModel?>?> GetPriceListFromNewSchemaAsync(List<object> data)
    {
        var allPrices = new Dictionary<ShopEnum, PriceModel?>();

        try
        {
            var mainColorCell = data.ElementAtOrDefault(_settings.GoogleSheet.ColumnIndex.SnappShopColor);
            var mainColor = mainColorCell?.ToString()?.Trim();
            var snappWarrantyCell = data.ElementAtOrDefault(_settings.GoogleSheet.ColumnIndex.SnappShopWarranty);
            var snappWarrantyText = snappWarrantyCell?.ToString()?.Trim();
            var warrantyMonthsRequested = ExtractWarrantyMonths(snappWarrantyText);

            if (string.IsNullOrWhiteSpace(mainColor))
            {
                _logger.Warning("{Method}: Missing SnappShop color for row. Skipping.", GetThis());
                return null;
            }

            // Get shops from the most recent session in the new schema
            var recentShops = await _offerReader.GetRecentShopsFromNewSchemaAsync();
            if (recentShops == null || recentShops.Count == 0)
            {
                _logger.Warning("{Method}: No recent offers found in SupplierOffers. Will use all suppliers.", GetThis());
                recentShops = null;
            }

            foreach (var shop in Enum.GetValues<ShopEnum>().Where(IsSupplierShop))
            {
                try
                {
                    allPrices[shop] = null;

                    if (shop == ShopEnum.SnappShop)
                        continue;

                    if (recentShops != null && !recentShops.Contains(shop))
                    {
                        _logger.Debug("{Method}: Skipping {Shop} - not in recent session (new schema).", GetThis(), shop);
                        continue;
                    }

                    if (!ShopMappings(_settings).TryGetValue(shop, out var mapping))
                        continue;

                    var isOfflineManual = IsOfflineManualShop(shop);
                    var shopCreator = mapping.Creator;
                    if (!isOfflineManual && (shopCreator == null || !shopCreator.IsActive))
                        continue;

                    if (mapping.LinkColumn < 0 || mapping.ColorColumn < 0)
                    {
                        _logger.Warning("{Method}: Invalid mapping indexes for {Shop}.", GetThis(), shop);
                        continue;
                    }

                    var linkCell = data.ElementAtOrDefault(mapping.LinkColumn);
                    var linkValue = linkCell?.ToString();

                    if (string.IsNullOrWhiteSpace(linkValue))
                    {
                        _logger.Information("{Method}: No link for {Shop}. Row skipped.", GetThis(), shop);
                        continue;
                    }

                    var normalizedLink = linkValue.Trim().UrlCorrection();
                    if (string.IsNullOrWhiteSpace(normalizedLink))
                    {
                        _logger.Warning("{Method}: Normalized link empty for {Shop}. Row skipped.", GetThis(), shop);
                        continue;
                    }

                    // Match Crawler's URL normalization: lowercase for non-Zitro shops
                    if (shop != ShopEnum.Zitro)
                    {
                        normalizedLink = normalizedLink.ToLowerInvariant();
                    }

                    // Query new SupplierOffers table via reader
                    var offers = await _offerReader.GetOffersAsync(shop, normalizedLink);

                    if (offers == null || offers.Count == 0)
                        continue;

                    // Color filtering: use shop-specific color from sheet, fallback to mainColor
                    var colorCell = data.ElementAtOrDefault(mapping.ColorColumn);
                    var colorValue = colorCell?.ToString();
                    var color = string.IsNullOrWhiteSpace(colorValue)
                        ? mainColor
                        : colorValue.Trim();

                    List<SupplierOfferDto> filteredOffers;
                    if (!string.IsNullOrWhiteSpace(color))
                    {
                        // Filter by VariantColorKey (normalized color from VWareProductVariant) or ColorRaw
                        var colorMatches = offers
                            .Where(o =>
                                (!string.IsNullOrWhiteSpace(o.VariantColorKey) && MatchesColorWithSettings(o.VariantColorKey, color)) ||
                                (!string.IsNullOrWhiteSpace(o.ColorRaw) && MatchesColorWithSettings(o.ColorRaw, color)))
                            .ToList();

                        if (colorMatches.Count > 0)
                        {
                            filteredOffers = colorMatches;
                            _logger.Debug("{Method}: {Shop}: Color filter matched {Count} offers for color '{Color}' on {Link} (new schema).",
                                GetThis(), shop, colorMatches.Count, color, normalizedLink);
                        }
                        else
                        {
                            // No color match found - log warning and skip this shop
                            var availableColors = offers
                                .Select(o => o.VariantColorKey ?? o.ColorRaw)
                                .Where(c => !string.IsNullOrWhiteSpace(c))
                                .Distinct(StringComparer.OrdinalIgnoreCase)
                                .ToList();

                            var availableColorsText = availableColors.Any()
                                ? string.Join(", ", availableColors)
                                : "none";

                            _logger.Warning("{Method}: {Shop}: No color match for '{Color}' on {Link} (new schema). Available: {AvailableColors}.",
                                GetThis(), shop, color, normalizedLink, availableColorsText);
                            continue;
                        }
                    }
                    else
                    {
                        filteredOffers = offers;
                    }

                    // Apply warranty filter if requested and warranty data is available.
                    // Skip filter when no offers have warranty info (WarrantyRaw is NULL for all),
                    // as the new schema currently doesn't populate WarrantyRaw.
                    if (warrantyMonthsRequested.HasValue)
                    {
                        var anyHaveWarranty = filteredOffers.Any(o => ExtractWarrantyMonths(o.WarrantyRaw).HasValue);
                        if (anyHaveWarranty)
                        {
                            var warrantyMatches = filteredOffers
                                .Where(o => ExtractWarrantyMonths(o.WarrantyRaw) == warrantyMonthsRequested.Value)
                                .ToList();

                            if (warrantyMatches.Count == 0)
                            {
                                var availableMonths = filteredOffers
                                    .Select(o => ExtractWarrantyMonths(o.WarrantyRaw))
                                    .Where(m => m.HasValue)
                                    .Select(m => m!.Value)
                                    .Distinct()
                                    .OrderBy(m => m)
                                    .ToList();

                                var availableMonthsText = availableMonths.Any()
                                    ? string.Join(", ", availableMonths)
                                    : "none";

                                _logger.Warning("{Method}: {Shop}: No variants found for warranty (months={WarrantyMonths}) on {Link}. Available months: {Available}.",
                                    GetThis(), shop, warrantyMonthsRequested.Value, normalizedLink, availableMonthsText);
                                continue;
                            }

                            filteredOffers = warrantyMatches;
                        }
                        else
                        {
                            _logger.Debug("{Method}: {Shop}: Skipping warranty filter (no warranty data in new schema offers) for {Link}.",
                                GetThis(), shop, normalizedLink);
                        }
                    }

                    // Select the lowest price offer
                    var selectedOffer = filteredOffers
                        .OrderBy(o => SelectOfferPrice(o, shop))
                        .FirstOrDefault();

                    if (selectedOffer == null)
                        continue;

                    var purchasePrice = SelectOfferPrice(selectedOffer, shop);
                    if (purchasePrice <= 0)
                        continue;

                    var priceModel = new PriceModel
                    {
                        shop = shop,
                        ProductColor = selectedOffer.ColorRaw ?? string.Empty,
                        ProductName = string.Empty,
                        ProductSeller = string.Empty,
                        ProductWarranty = selectedOffer.WarrantyRaw ?? string.Empty,
                        ProductDeliveryType = string.Empty,
                        // NewSchema path queries competitor supplier sites, not SnappShop BuyBox.
                        // IsViravin/IsNoCompetitor only apply to SnappShop marketplace data.
                        IsViravin = false,
                        IsNoCompetitor = false,
                        ProductPrice = purchasePrice,
                        BuyPrice = purchasePrice,
                        PriceWithDiscount = selectedOffer.PriceWithDiscount > 0
                            ? selectedOffer.PriceWithDiscount
                            : (decimal?)null,
                        ProductLink = selectedOffer.Link,
                        IsInBox = selectedOffer.IsInBox,
                        CanGetBox = selectedOffer.CanGetBox,
                        LastCrawledAtUtc = selectedOffer.LastCrawledAtUtc
                    };

                    allPrices[shop] = priceModel;
                    _logger.Debug("{Method}: {Shop}: Found price {Price} on {Link} (new schema, no color filter).",
                        GetThis(), shop, purchasePrice, normalizedLink);
                }
                catch (Exception ex)
                {
                    var msg = ex.Message;
                    if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                        msg += $", Inner: {ex.InnerException.Message}";

                    _logger.Error("{Method}: Error while processing shop {Shop} (new schema). {Message}", GetThis(), shop, msg);
                }
            }
        }
        catch (Exception ex)
        {
            var msg = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                msg += $", Inner: {ex.InnerException.Message}";

            _logger.Error("{Method}: {Message}", GetThis(), msg);
        }

        return allPrices;
    }

    /// <summary>
    /// Select the purchase price from a SupplierOfferDto, applying shop-specific logic.
    /// GooshiOnline: always use base Price (ignore discount).
    /// Others: prefer PriceWithDiscount if available.
    /// </summary>
    private static long SelectOfferPrice(SupplierOfferDto offer, ShopEnum shop)
    {
        if (shop == ShopEnum.GooshiOnline)
        {
            return offer.Price > 0 ? (long)offer.Price : 0;
        }

        if (offer.PriceWithDiscount.HasValue && offer.PriceWithDiscount.Value > 0)
        {
            return (long)offer.PriceWithDiscount.Value;
        }

        return offer.Price > 0 ? (long)offer.Price : 0;
    }

    /// <summary>
    /// Gets the list of shops that have prices in the most recent crawler session.
    /// A "session" is defined as all prices crawled within 30 minutes of the latest price timestamp.
    /// This ensures Calculator only uses fresh prices from the most recent crawl.
    /// Note: Uses actual price timestamps from SupplierOfferPrices, not CrawlerRuns status,
    /// because crawler runs may have Failed status but still recorded prices.
    /// </summary>
    private async Task<HashSet<ShopEnum>?> GetRecentCrawlerRunShopsAsync(Application.Persistence.ApplicationDbContext dbContext)
    {
        try
        {
            // Find the most recent price timestamp from SupplierOfferPrices
            var latestPriceTime = await dbContext.SupplierOfferPrices
                .AsNoTracking()
                .MaxAsync(p => (DateTime?)p.LastCrawledAtUtc, System.Threading.CancellationToken.None);

            if (!latestPriceTime.HasValue)
            {
                _logger.Warning("{Method}: No prices found in SupplierOfferPrices table.", GetThis());
                return null;
            }

            // Check if the latest crawl is within 30 minutes of NOW (not relative to itself)
            var ageMinutes = (DateTime.UtcNow - latestPriceTime.Value).TotalMinutes;
            if (ageMinutes > 30)
            {
                _logger.Warning(
                    "{Method}: Prices are STALE. Latest price at {LatestTime:yyyy-MM-dd HH:mm:ss} UTC, " +
                    "age: {Age:F1} minutes (> 30 min threshold).",
                    GetThis(), latestPriceTime.Value, ageMinutes);
                return null;
            }

            // Define the session window (30 minutes before the latest price)
            var sessionWindowStart = latestPriceTime.Value.AddMinutes(-30);

            // Get all distinct supplier names that have prices within this window
            var recentSupplierNames = await dbContext.SupplierOfferPrices
                .AsNoTracking()
                .Where(p => p.LastCrawledAtUtc >= sessionWindowStart)
                .Select(p => p.SupplierName)
                .Distinct()
                .ToListAsync(System.Threading.CancellationToken.None);

            // Map supplier names to ShopEnum values
            var recentShops = new HashSet<ShopEnum>();
            foreach (var supplierName in recentSupplierNames)
            {
                if (!string.IsNullOrEmpty(supplierName) && Enum.TryParse<ShopEnum>(supplierName, ignoreCase: true, out var shop))
                {
                    recentShops.Add(shop);
                }
            }

            _logger.Information("{Method}: Latest price at {LatestTime:yyyy-MM-dd HH:mm:ss} UTC (age: {Age:F1} min). Session window: {WindowStart:yyyy-MM-dd HH:mm:ss} - {WindowEnd:yyyy-MM-dd HH:mm:ss} UTC. Found {Count} suppliers: {Shops}",
                GetThis(),
                latestPriceTime.Value,
                ageMinutes,
                sessionWindowStart,
                latestPriceTime.Value,
                recentShops.Count,
                string.Join(", ", recentShops));

            return recentShops;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "{Method}: Failed to get recent crawler run shops.", GetThis());
            return null;
        }
    }

    #endregion
}
