using Domains.Enums;
using Domains.Models.Calculator;

namespace VWare.Calculator.Service.Infrastructure;

/// <summary>
/// Derives BuyBox winner from a list of competitor offers.
/// Uses multiple strategies with confidence levels.
/// </summary>
public static class BuyBoxDeriver
{
    /// <summary>
    /// Result of BuyBox derivation.
    /// </summary>
    public record BuyBoxResult(
        decimal? Price,
        string? SellerName,
        BuyBoxDerivationMode Mode,
        CompetitorOffer? Winner
    );

    /// <summary>
    /// Derives the BuyBox winner from a list of competitor offers.
    /// Priority: IsInBox flag > SellerRank == 1 > Lowest in-stock price
    /// </summary>
    /// <param name="competitors">List of competitor offers for this variant.</param>
    /// <returns>BuyBox result with winner info and derivation mode.</returns>
    public static BuyBoxResult Derive(IEnumerable<CompetitorOffer>? competitors)
    {
        if (competitors == null || !competitors.Any())
        {
            return new BuyBoxResult(null, null, BuyBoxDerivationMode.Unknown, null);
        }

        var offers = competitors.ToList();

        // Strategy 1: Look for IsInBox flag (highest confidence)
        var inBoxWinner = offers.FirstOrDefault(o => o.IsInBox && o.InStock);
        if (inBoxWinner != null)
        {
            return new BuyBoxResult(
                GetEffectivePrice(inBoxWinner),
                inBoxWinner.SellerName,
                BuyBoxDerivationMode.InBox,
                inBoxWinner
            );
        }

        // Strategy 2: Look for SellerRank == 1 (high confidence)
        var rank1Winner = offers.FirstOrDefault(o => o.SellerRank == 1 && o.InStock);
        if (rank1Winner != null)
        {
            return new BuyBoxResult(
                GetEffectivePrice(rank1Winner),
                rank1Winner.SellerName,
                BuyBoxDerivationMode.Rank1,
                rank1Winner
            );
        }

        // Strategy 3: Fallback to lowest in-stock price (low confidence)
        var lowestPriceWinner = offers
            .Where(o => o.InStock)
            .OrderBy(o => GetEffectivePrice(o))
            .FirstOrDefault();

        if (lowestPriceWinner != null)
        {
            return new BuyBoxResult(
                GetEffectivePrice(lowestPriceWinner),
                lowestPriceWinner.SellerName,
                BuyBoxDerivationMode.FallbackLowest,
                lowestPriceWinner
            );
        }

        // No in-stock offers found
        return new BuyBoxResult(null, null, BuyBoxDerivationMode.Unknown, null);
    }

    /// <summary>
    /// Gets the effective price of an offer (SpecialPrice if available, otherwise Price).
    /// </summary>
    public static decimal GetEffectivePrice(CompetitorOffer offer)
    {
        return offer.SpecialPrice ?? offer.Price;
    }

    /// <summary>
    /// Finds the VWare offer in a list of competitors.
    /// </summary>
    public static CompetitorOffer? FindVWareOffer(IEnumerable<CompetitorOffer>? competitors)
    {
        return competitors?.FirstOrDefault(o => o.IsVWare);
    }

    /// <summary>
    /// Calculates the price needed to win BuyBox (BuyBox price - 5000 Toman).
    /// </summary>
    /// <param name="buyBoxPrice">Current BuyBox price.</param>
    /// <param name="minAllowedPrice">Minimum price allowed (to ensure profit).</param>
    /// <returns>The winning price, or null if not achievable.</returns>
    public static decimal? CalculateWinBuyBoxPrice(decimal? buyBoxPrice, decimal? minAllowedPrice)
    {
        if (!buyBoxPrice.HasValue)
            return null;

        var winPrice = buyBoxPrice.Value - 5000m; // 5000 Toman undercut

        if (minAllowedPrice.HasValue && winPrice < minAllowedPrice.Value)
            return null; // Cannot win without violating minimum profit

        return winPrice > 0 ? winPrice : null;
    }

    /// <summary>
    /// Gets the lowest price for a specific delivery type.
    /// </summary>
    /// <param name="competitors">List of competitor offers.</param>
    /// <param name="deliveryType">Normalized delivery type (Standard, Express, Economical).</param>
    /// <returns>Lowest price for the specified delivery type.</returns>
    public static decimal? GetLowestPriceByDeliveryType(
        IEnumerable<CompetitorOffer>? competitors,
        string deliveryType)
    {
        if (competitors == null || !competitors.Any())
            return null;

        var filtered = competitors
            .Where(o => o.InStock &&
                        string.Equals(o.DeliveryType, deliveryType, StringComparison.OrdinalIgnoreCase));

        if (!filtered.Any())
            return null;

        return filtered.Min(o => GetEffectivePrice(o));
    }

    /// <summary>
    /// Counts competitors with in-stock offers.
    /// </summary>
    public static int CountInStockCompetitors(IEnumerable<CompetitorOffer>? competitors)
    {
        if (competitors == null)
            return 0;

        return competitors.Count(o => o.InStock);
    }

    /// <summary>
    /// Gets competitors grouped by delivery type.
    /// </summary>
    public static Dictionary<string, List<CompetitorOffer>> GroupByDeliveryType(
        IEnumerable<CompetitorOffer>? competitors)
    {
        if (competitors == null)
            return new Dictionary<string, List<CompetitorOffer>>();

        return competitors
            .GroupBy(o => o.DeliveryType ?? "Unknown")
            .ToDictionary(g => g.Key, g => g.ToList());
    }
}
