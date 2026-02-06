using System;

namespace VWare.Calculator.Service.Infrastructure.BuyBox;

/// <summary>
/// Shared pricing formula helpers used by BuyBoxSelector, BuyBoxPricingService,
/// and SnappShopPricingEngine to ensure consistent calculations across the pipeline.
/// </summary>
public static class PricingFormula
{
    /// <summary>
    /// Calculates the minimum selling price that preserves the required profit margin
    /// after commission, infrastructure fees, and delivery cost.
    /// Formula: (PurchaseCost * (1 + margin%) + DeliveryCost) / (1 - totalFeeRate)
    /// </summary>
    public static decimal CalculateMinProfitPrice(
        decimal purchaseCost,
        decimal marginPercent,
        decimal commissionRate,
        decimal infraFeeRate,
        decimal deliveryCost,
        decimal roundPriceUnit)
    {
        if (purchaseCost <= 0) return 0;

        var marginMultiplier = 1m + (marginPercent / 100m);
        var totalFeeRate = (commissionRate + infraFeeRate) / 100m;

        if (totalFeeRate >= 1m) return decimal.MaxValue;

        var baseWithMargin = purchaseCost * marginMultiplier;
        var withDelivery = baseWithMargin + deliveryCost;
        var minPrice = withDelivery / (1m - totalFeeRate);

        return RoundPrice(minPrice, roundPriceUnit);
    }

    /// <summary>
    /// Rounds a price down to the nearest multiple of <paramref name="roundUnit"/>.
    /// Uses Math.Floor for consistency with Engine.cs and BuyBoxSelector.
    /// </summary>
    public static decimal RoundPrice(decimal price, decimal roundUnit)
    {
        if (roundUnit <= 0) return price;

        var ratio = price / roundUnit;
        var roundedRatio = Math.Floor(ratio);
        return roundedRatio * roundUnit;
    }
}
