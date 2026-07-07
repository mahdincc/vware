using System.Text.Json;
using Domains;
using Domains.Helpers;
using Domains.Models.Calculator;

namespace VWare.Calculator.Service.Infrastructure;

/// <summary>
/// Calculates Win pricing modes for SnappShop offers.
/// Win modes determine the optimal price to win the BuyBox or beat competitors.
/// </summary>
public static class WinCalculator
{
    /// <summary>
    /// Result of Win calculation for a snapshot.
    /// </summary>
    public record WinResult
    {
        public bool? WinBuyBox { get; init; }
        public string? WinBuyBoxReason { get; init; }

        public bool? WinAdi { get; init; }
        public string? WinAdiReason { get; init; }

        public bool? WinbSarfe { get; init; }
        public string? WinbSarfeReason { get; init; }

        public bool? WinExpress { get; init; }
        public string? WinExpressReason { get; init; }

        public decimal? RecommendedPrice { get; init; }
        public string? PricingMethod { get; init; }
    }

    /// <summary>
    /// BuyBox undercut amount in Toman.
    /// </summary>
    public const decimal BuyBoxUndercutAmount = 5000m;

    /// <summary>
    /// Calculates all Win modes for a snapshot based on competitor data and minimum profit.
    /// </summary>
    /// <param name="snapshot">The snapshot to calculate for.</param>
    /// <param name="minProfitPrice">Minimum allowed price to ensure profit.</param>
    /// <returns>Win calculation results.</returns>
    public static WinResult Calculate(SnappShopOfferSnapshot snapshot, decimal? minProfitPrice)
    {
        var competitors = ParseCompetitors(snapshot.CompetitorsJson);
        if (competitors == null || !competitors.Any())
        {
            return new WinResult
            {
                WinBuyBox = null,
                WinBuyBoxReason = "NoCompetitors",
                WinAdi = null,
                WinAdiReason = "NoCompetitors",
                WinbSarfe = null,
                WinbSarfeReason = "NoCompetitors",
                WinExpress = null,
                WinExpressReason = "NoCompetitors"
            };
        }

        var buyBoxResult = BuyBoxDeriver.Derive(competitors);
        var vwareOffer = BuyBoxDeriver.FindVWareOffer(competitors);
        var currentVWarePrice = vwareOffer != null ? BuyBoxDeriver.GetEffectivePrice(vwareOffer) : (decimal?)null;

        // Calculate Win for each mode
        var winBuyBoxResult = CalculateWinBuyBox(buyBoxResult, currentVWarePrice, minProfitPrice);
        var winAdiResult = CalculateWinByDeliveryType(competitors, DeliveryTypeNormalizer.Standard, currentVWarePrice, minProfitPrice);
        var winbSarfeResult = CalculateWinByDeliveryType(competitors, DeliveryTypeNormalizer.Economical, currentVWarePrice, minProfitPrice);
        var winExpressResult = CalculateWinByDeliveryType(competitors, DeliveryTypeNormalizer.Express, currentVWarePrice, minProfitPrice);

        // Determine recommended price (priority: WinBuyBox > WinAdi > WinbSarfe > WinExpress)
        decimal? recommendedPrice = null;
        string? pricingMethod = null;

        if (winBuyBoxResult.CanWin == true && winBuyBoxResult.TargetPrice.HasValue)
        {
            recommendedPrice = winBuyBoxResult.TargetPrice;
            pricingMethod = "WinBuyBox";
        }
        else if (winAdiResult.CanWin == true && winAdiResult.TargetPrice.HasValue)
        {
            recommendedPrice = winAdiResult.TargetPrice;
            pricingMethod = "WinAdi";
        }
        else if (winbSarfeResult.CanWin == true && winbSarfeResult.TargetPrice.HasValue)
        {
            recommendedPrice = winbSarfeResult.TargetPrice;
            pricingMethod = "WinbSarfe";
        }
        else if (winExpressResult.CanWin == true && winExpressResult.TargetPrice.HasValue)
        {
            recommendedPrice = winExpressResult.TargetPrice;
            pricingMethod = "WinExpress";
        }
        else if (minProfitPrice.HasValue)
        {
            recommendedPrice = minProfitPrice;
            pricingMethod = "MinProfit";
        }

        return new WinResult
        {
            WinBuyBox = winBuyBoxResult.CanWin,
            WinBuyBoxReason = winBuyBoxResult.Reason,
            WinAdi = winAdiResult.CanWin,
            WinAdiReason = winAdiResult.Reason,
            WinbSarfe = winbSarfeResult.CanWin,
            WinbSarfeReason = winbSarfeResult.Reason,
            WinExpress = winExpressResult.CanWin,
            WinExpressReason = winExpressResult.Reason,
            RecommendedPrice = recommendedPrice,
            PricingMethod = pricingMethod
        };
    }

    private record WinModeResult(bool? CanWin, string Reason, decimal? TargetPrice);

    private static WinModeResult CalculateWinBuyBox(
        BuyBoxDeriver.BuyBoxResult buyBox,
        decimal? currentVWarePrice,
        decimal? minProfitPrice)
    {
        if (!buyBox.Price.HasValue)
        {
            return new WinModeResult(null, "NoBuyBox", null);
        }

        // Check if VWare already owns BuyBox
        if (buyBox.Winner?.IsVWare == true)
        {
            return new WinModeResult(true, "AlreadyOwns", currentVWarePrice);
        }

        // Calculate undercut price
        var targetPrice = buyBox.Price.Value - BuyBoxUndercutAmount;

        if (targetPrice <= 0)
        {
            return new WinModeResult(false, "PriceTooLow", null);
        }

        if (minProfitPrice.HasValue && targetPrice < minProfitPrice.Value)
        {
            return new WinModeResult(false, "MinProfitViolation", null);
        }

        // Check if VWare's current price would already win
        if (currentVWarePrice.HasValue && currentVWarePrice.Value <= targetPrice)
        {
            return new WinModeResult(true, "CurrentPriceWins", currentVWarePrice);
        }

        return new WinModeResult(true, "CanUndercut", targetPrice);
    }

    private static WinModeResult CalculateWinByDeliveryType(
        List<CompetitorOffer> competitors,
        string deliveryType,
        decimal? currentVWarePrice,
        decimal? minProfitPrice)
    {
        // Filter competitors by delivery type
        var typeCompetitors = competitors
            .Where(c => c.InStock &&
                        string.Equals(c.DeliveryType, deliveryType, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (!typeCompetitors.Any())
        {
            return new WinModeResult(null, "NoCompetitorsInType", null);
        }

        // Find VWare's offer in this delivery type
        var vwareInType = typeCompetitors.FirstOrDefault(c => c.IsVWare);

        // Find lowest price (excluding VWare)
        var lowestOther = typeCompetitors
            .Where(c => !c.IsVWare)
            .OrderBy(c => BuyBoxDeriver.GetEffectivePrice(c))
            .FirstOrDefault();

        if (lowestOther == null)
        {
            // VWare is the only seller in this type
            if (vwareInType != null)
            {
                return new WinModeResult(true, "OnlySeller", BuyBoxDeriver.GetEffectivePrice(vwareInType));
            }
            return new WinModeResult(null, "NotInType", null);
        }

        var lowestOtherPrice = BuyBoxDeriver.GetEffectivePrice(lowestOther);

        // Check if VWare already has the lowest price
        if (vwareInType != null)
        {
            var vwarePrice = BuyBoxDeriver.GetEffectivePrice(vwareInType);
            if (vwarePrice <= lowestOtherPrice)
            {
                return new WinModeResult(true, "AlreadyLowest", vwarePrice);
            }
        }

        // Calculate target price to beat lowest
        var targetPrice = lowestOtherPrice - 1m; // 1 Toman undercut

        if (targetPrice <= 0)
        {
            return new WinModeResult(false, "PriceTooLow", null);
        }

        if (minProfitPrice.HasValue && targetPrice < minProfitPrice.Value)
        {
            return new WinModeResult(false, "MinProfitViolation", null);
        }

        return new WinModeResult(true, "CanBeatLowest", targetPrice);
    }

    /// <summary>
    /// Parses CompetitorsJson from a snapshot.
    /// </summary>
    public static List<CompetitorOffer>? ParseCompetitors(string? competitorsJson)
    {
        if (string.IsNullOrWhiteSpace(competitorsJson))
            return null;

        try
        {
            return JsonSerializer.Deserialize<List<CompetitorOffer>>(competitorsJson);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Updates a snapshot with Win calculation results.
    /// </summary>
    public static void ApplyWinResult(SnappShopOfferSnapshot snapshot, WinResult result)
    {
        snapshot.WinBuyBox = result.WinBuyBox;
        snapshot.WinBuyBoxReason = result.WinBuyBoxReason;
        snapshot.WinAdi = result.WinAdi;
        snapshot.WinAdiReason = result.WinAdiReason;
        snapshot.WinbSarfe = result.WinbSarfe;
        snapshot.WinbSarfeReason = result.WinbSarfeReason;
        snapshot.WinExpress = result.WinExpress;
        snapshot.WinExpressReason = result.WinExpressReason;

        if (result.RecommendedPrice.HasValue)
        {
            snapshot.CalculatedPrice = result.RecommendedPrice;
            snapshot.PricingMethodUsed = result.PricingMethod;
        }
    }
}
