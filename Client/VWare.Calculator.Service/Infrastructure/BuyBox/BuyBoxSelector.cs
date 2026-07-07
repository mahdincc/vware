using Domains.Models.Calculator;

namespace VWare.Calculator.Service.Infrastructure.BuyBox;

/// <summary>
/// Core Buy Box selection engine that determines the winner based on:
/// 1. Product Variants: Match on color, warranty, shipping type
/// 2. Price: Lowest effective price (after discounts)
/// 3. Seller Reputation: Rating-based tie-breaking
/// 4. Shipping: Shipping type/speed for tie-breaking
///
/// Also calculates recommended pricing while respecting minimum profit margins.
/// </summary>
public class BuyBoxSelector
{
    private readonly BuyBoxConfiguration _config;

    public BuyBoxSelector(BuyBoxConfiguration config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>
    /// Selects the Buy Box winner from a list of offers based on filter criteria.
    /// </summary>
    /// <param name="offers">All offers for the product variant.</param>
    /// <param name="filter">Filter criteria for attribute matching.</param>
    /// <param name="purchaseCost">VWare's purchase cost (for profit margin calculation).</param>
    /// <returns>Selection result with winner and pricing recommendation.</returns>
    public BuyBoxSelectionResult Select(
        IEnumerable<BuyBoxOffer> offers,
        BuyBoxFilter? filter = null,
        decimal? purchaseCost = null,
        CategoryPricingProfile? categoryProfile = null)
    {
        var offersList = offers?.ToList() ?? new List<BuyBoxOffer>();

        if (!offersList.Any())
        {
            return BuyBoxSelectionResult.CreateFailure(
                BuyBoxSelectionReason.NoOffers,
                "No offers provided for Buy Box selection.");
        }

        // Apply filter criteria
        var matchingOffers = ApplyFilter(offersList, filter);

        if (!matchingOffers.Any())
        {
            return BuyBoxSelectionResult.CreateFailure(
                BuyBoxSelectionReason.NoMatchingOffers,
                "No offers match the specified filter criteria.",
                offersList.Count,
                0);
        }

        // Find VWare's offer
        var vwareOffer = matchingOffers.FirstOrDefault(o => o.IsVWare);

        // Calculate minimum profit price if purchase cost is provided
        decimal? minProfitPrice = purchaseCost.HasValue
            ? CalculateMinProfitPrice(purchaseCost.Value, categoryProfile)
            : null;

        // Sort offers to find Buy Box winner
        // Primary: Lowest effective price
        // Secondary: Better shipping
        // Tertiary: Better seller rating
        var sortedOffers = matchingOffers
            .OrderBy(o => o.EffectivePrice)
            .ThenByDescending(o => o.ShippingPriority)
            .ThenByDescending(o => o.VendorRatePriority)
            .ThenBy(o => o.VendorName) // Final tie-breaker for consistency
            .ToList();

        var winner = sortedOffers.First();

        // Check if VWare already owns Buy Box
        if (winner.IsVWare)
        {
            return BuyBoxSelectionResult.CreateVWareWinner(winner, matchingOffers);
        }

        // Calculate recommended price to win Buy Box
        var recommendedPrice = CalculateRecommendedPrice(winner.EffectivePrice);

        // Check profit margin constraint
        if (minProfitPrice.HasValue && recommendedPrice < minProfitPrice.Value)
        {
            return BuyBoxSelectionResult.CreateMinProfitViolation(
                winner,
                minProfitPrice.Value,
                recommendedPrice,
                matchingOffers,
                vwareOffer);
        }

        return BuyBoxSelectionResult.CreateSuccess(
            winner,
            recommendedPrice,
            minProfitPrice,
            canWin: true,
            matchingOffers,
            vwareOffer);
    }

    /// <summary>
    /// Applies filter criteria to offers.
    /// </summary>
    private List<BuyBoxOffer> ApplyFilter(List<BuyBoxOffer> offers, BuyBoxFilter? filter)
    {
        if (filter == null)
        {
            return offers.Where(o => o.InStock).ToList();
        }

        var filtered = offers.AsEnumerable();

        // Filter by stock
        if (filter.RequireInStock)
        {
            filtered = filtered.Where(o => o.InStock);
        }

        // Filter by color
        if (!string.IsNullOrWhiteSpace(filter.ColorValueId))
        {
            filtered = filtered.Where(o =>
                string.Equals(o.ColorValueId, filter.ColorValueId, StringComparison.OrdinalIgnoreCase));
        }
        else if (!string.IsNullOrWhiteSpace(filter.ColorName))
        {
            var normalizedFilterColor = VariantKeyBuilder.NormalizeColor(filter.ColorName);
            filtered = filtered.Where(o =>
            {
                var normalizedOfferColor = VariantKeyBuilder.NormalizeColor(o.ColorName);
                return string.Equals(normalizedOfferColor, normalizedFilterColor, StringComparison.OrdinalIgnoreCase);
            });
        }

        // Filter by warranty
        if (!string.IsNullOrWhiteSpace(filter.WarrantyId))
        {
            filtered = filtered.Where(o =>
                string.Equals(o.WarrantyId, filter.WarrantyId, StringComparison.OrdinalIgnoreCase));
        }

        if (filter.MinWarrantyMonths.HasValue)
        {
            filtered = filtered.Where(o =>
                o.WarrantyMonths.HasValue && o.WarrantyMonths >= filter.MinWarrantyMonths.Value);
        }

        // Filter by shipping type
        if (!string.IsNullOrWhiteSpace(filter.ShippingType))
        {
            filtered = filter.ShippingType.ToLowerInvariant() switch
            {
                "express" => filtered.Where(o => o.HasExpressShipping),
                "standard" => filtered.Where(o => o.HasStandardShipping),
                "fbm" => filtered.Where(o => o.HasFbmShipping),
                _ => filtered
            };
        }

        if (filter.RequireFbm == true)
        {
            filtered = filtered.Where(o => o.HasFbmShipping);
        }

        // Filter by seller rating
        if (!string.IsNullOrWhiteSpace(filter.MinVendorRate))
        {
            var minRatePriority = GetVendorRatePriority(filter.MinVendorRate);
            filtered = filtered.Where(o => o.VendorRatePriority >= minRatePriority);
        }

        // Exclude VWare if requested
        if (filter.ExcludeVWare)
        {
            filtered = filtered.Where(o => !o.IsVWare);
        }

        return filtered.ToList();
    }

    /// <summary>
    /// Calculates the minimum price to maintain the configured profit margin.
    /// Delegates to PricingFormula for consistent calculation across the pipeline.
    /// </summary>
    private decimal CalculateMinProfitPrice(decimal purchaseCost, CategoryPricingProfile? categoryProfile = null)
    {
        var marginPercent = categoryProfile?.MinMarginPercent ?? _config.MinimumProfitPercentage;
        var commissionRate = categoryProfile?.CommissionRate ?? _config.CommissionRate;
        var infraFeeRate = categoryProfile?.InfrastructureFeeRate ?? _config.InfrastructureFeeRate;

        return PricingFormula.CalculateMinProfitPrice(
            purchaseCost,
            marginPercent,
            commissionRate,
            infraFeeRate,
            _config.DeliveryCost,
            _config.RoundPriceUnit);
    }

    /// <summary>
    /// Calculates the recommended price to win the Buy Box.
    /// </summary>
    private decimal CalculateRecommendedPrice(decimal currentBuyBoxPrice)
    {
        var targetPrice = currentBuyBoxPrice - _config.UndercutAmount;
        return targetPrice > 0 ? RoundPrice(targetPrice) : currentBuyBoxPrice;
    }

    /// <summary>
    /// Rounds price to the configured unit.
    /// </summary>
    private decimal RoundPrice(decimal price)
    {
        return PricingFormula.RoundPrice(price, _config.RoundPriceUnit);
    }

    /// <summary>
    /// Gets the priority value for a vendor rating string.
    /// </summary>
    private static int GetVendorRatePriority(string? vendorRate)
    {
        return vendorRate?.ToLowerInvariant() switch
        {
            "excellent" => 4,
            "very-good" => 3,
            "good" => 2,
            "average" => 1,
            _ => 0
        };
    }
}
