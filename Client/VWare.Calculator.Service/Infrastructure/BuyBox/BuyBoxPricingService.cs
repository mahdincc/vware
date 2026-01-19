using Microsoft.Extensions.Configuration;

namespace VWare.Calculator.Service.Infrastructure.BuyBox;

/// <summary>
/// High-level service for Buy Box pricing that integrates with application configuration.
/// Provides the complete Buy Box workflow: parse API response, select winner, calculate pricing.
/// </summary>
public class BuyBoxPricingService
{
    private readonly BuyBoxConfiguration _config;
    private readonly BuyBoxSelector _selector;

    public BuyBoxPricingService(IConfiguration configuration)
    {
        _config = LoadConfiguration(configuration);
        _selector = new BuyBoxSelector(_config);
    }

    public BuyBoxPricingService(BuyBoxConfiguration config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _selector = new BuyBoxSelector(_config);
    }

    /// <summary>
    /// Processes a SnappShop API response and determines Buy Box winner for each variant.
    /// </summary>
    /// <param name="apiResponseJson">Raw JSON response from SnappShop products/v2 endpoint.</param>
    /// <param name="purchaseCosts">Dictionary of variant ID to purchase cost.</param>
    /// <returns>Dictionary of variant ID to Buy Box selection result.</returns>
    public Dictionary<string, BuyBoxSelectionResult> ProcessApiResponse(
        string apiResponseJson,
        Dictionary<string, decimal>? purchaseCosts = null)
    {
        var results = new Dictionary<string, BuyBoxSelectionResult>();

        // Parse all offers from API response
        var offers = BuyBoxApiParser.ParseApiResponse(
            apiResponseJson,
            _config.VWareVendorId,
            _config.VWareVendorNames);

        if (!offers.Any())
        {
            return results;
        }

        // Group offers by variation ID
        var byVariation = offers.GroupBy(o => o.VariationId ?? "unknown");

        foreach (var group in byVariation)
        {
            var variantOffers = group.ToList();
            decimal? purchaseCost = null;

            if (purchaseCosts != null && purchaseCosts.TryGetValue(group.Key, out var cost))
            {
                purchaseCost = cost;
            }

            var result = _selector.Select(variantOffers, null, purchaseCost);
            results[group.Key] = result;
        }

        return results;
    }

    /// <summary>
    /// Processes offers for a specific color variant.
    /// </summary>
    /// <param name="apiResponseJson">Raw JSON response.</param>
    /// <param name="colorName">Color name to filter by.</param>
    /// <param name="purchaseCost">Purchase cost for profit calculation.</param>
    /// <returns>Buy Box selection result for the specified color.</returns>
    public BuyBoxSelectionResult ProcessForColor(
        string apiResponseJson,
        string colorName,
        decimal? purchaseCost = null)
    {
        var offers = BuyBoxApiParser.ParseByColor(
            apiResponseJson,
            colorName,
            _config.VWareVendorId,
            _config.VWareVendorNames);

        return _selector.Select(offers, null, purchaseCost);
    }

    /// <summary>
    /// Processes offers with specific filter criteria.
    /// </summary>
    /// <param name="apiResponseJson">Raw JSON response.</param>
    /// <param name="filter">Filter criteria for attribute matching.</param>
    /// <param name="purchaseCost">Purchase cost for profit calculation.</param>
    /// <returns>Buy Box selection result.</returns>
    public BuyBoxSelectionResult ProcessWithFilter(
        string apiResponseJson,
        BuyBoxFilter filter,
        decimal? purchaseCost = null)
    {
        var offers = BuyBoxApiParser.ParseApiResponse(
            apiResponseJson,
            _config.VWareVendorId,
            _config.VWareVendorNames);

        return _selector.Select(offers, filter, purchaseCost);
    }

    /// <summary>
    /// Calculates the minimum price needed to maintain the configured profit margin.
    /// </summary>
    /// <param name="purchaseCost">Purchase cost of the product.</param>
    /// <param name="categoryProfile">Optional category-specific profile to override default rates.</param>
    /// <returns>Minimum price with profit margin.</returns>
    public decimal CalculateMinProfitPrice(decimal purchaseCost, CategoryPricingProfile? categoryProfile = null)
    {
        if (purchaseCost <= 0) return 0;

        var marginPercent = categoryProfile?.MinMarginPercent ?? _config.MinimumProfitPercentage;
        var commissionRate = categoryProfile?.CommissionRate ?? _config.CommissionRate;
        var infraFeeRate = categoryProfile?.InfrastructureFeeRate ?? _config.InfrastructureFeeRate;

        var marginMultiplier = 1m + (marginPercent / 100m);
        var totalFeeRate = (commissionRate + infraFeeRate) / 100m;

        if (totalFeeRate >= 1m) return decimal.MaxValue;

        var baseWithMargin = purchaseCost * marginMultiplier;
        var withDelivery = baseWithMargin + _config.DeliveryCost;
        var minPrice = withDelivery / (1m - totalFeeRate);

        return RoundPrice(minPrice);
    }

    /// <summary>
    /// Calculates the recommended price to undercut the current Buy Box.
    /// </summary>
    /// <param name="currentBuyBoxPrice">Current Buy Box winning price.</param>
    /// <param name="minProfitPrice">Minimum profit price constraint.</param>
    /// <returns>Recommended price, or minimum profit price if undercut would violate margin.</returns>
    public decimal CalculateRecommendedPrice(decimal currentBuyBoxPrice, decimal? minProfitPrice = null)
    {
        var targetPrice = currentBuyBoxPrice - _config.UndercutAmount;
        
        if (targetPrice <= 0)
        {
            return minProfitPrice ?? currentBuyBoxPrice;
        }

        var roundedTarget = RoundPrice(targetPrice);

        if (minProfitPrice.HasValue && roundedTarget < minProfitPrice.Value)
        {
            return minProfitPrice.Value;
        }

        return roundedTarget;
    }

    /// <summary>
    /// Gets the current configuration.
    /// </summary>
    public BuyBoxConfiguration Configuration => _config;

    private decimal RoundPrice(decimal price)
    {
        if (_config.RoundPriceUnit <= 0) return price;

        var ratio = price / _config.RoundPriceUnit;
        var roundedRatio = Math.Floor(ratio);
        return roundedRatio * _config.RoundPriceUnit;
    }

    private static BuyBoxConfiguration LoadConfiguration(IConfiguration configuration)
    {
        var config = new BuyBoxConfiguration();

        // Load from Settings:Calculator section
        var calculatorSection = configuration.GetSection("Settings:Calculator");
        if (calculatorSection.Exists())
        {
            config.MinimumProfitPercentage = calculatorSection.GetValue("MinimumProfitPercentage", 7m);
            config.MaximumProfitPercentage = calculatorSection.GetValue("MaximumProfitPercentage", 7m);
            config.RoundPriceUnit = calculatorSection.GetValue("RoundPriceRatio", 1000m);
        }

        // Load SnappShop specific settings
        var snappShopSection = configuration.GetSection("Settings:Calculator:SnappShop");
        if (snappShopSection.Exists())
        {
            config.CommissionRate = snappShopSection.GetValue("Commission", 2.15m);
            config.InfrastructureFeeRate = snappShopSection.GetValue("InfrastructureFeeRate", 0.25m);
            config.DeliveryCost = snappShopSection.GetValue("DeliveryCost", 150000m);
            config.VWareVendorId = snappShopSection.GetValue("ShopCode", "q7eWZN") ?? "q7eWZN";
        }

        // Load VWare name from Settings
        var vwareName = configuration.GetValue<string>("Settings:ViravinNameInSnappShop");
        if (!string.IsNullOrEmpty(vwareName))
        {
            config.VWareVendorNames = new List<string> { vwareName, "quicksell", "vware" };
        }

        return config;
    }
}

/// <summary>
/// Category-specific pricing profile (from appsettings CategoryPricing).
/// </summary>
public class CategoryPricingProfile
{
    public string CategoryKey { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public decimal CommissionRate { get; set; }
    public decimal InfrastructureFeeRate { get; set; }
    public decimal TargetMarginPercent { get; set; }
    public decimal MinMarginPercent { get; set; }
    public decimal MaxMarginPercent { get; set; }
    public decimal ExtraBufferPercent { get; set; }
}
