namespace Domains.Models.Calculator;

public record SnappShopPricingResult(
    long ProductNumber,
    decimal RecommendedPrice,
    bool ShouldUpdate,
    string Reason,
    decimal DeltaPercent
);
