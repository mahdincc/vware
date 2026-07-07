namespace VWare.Calculator.Service.Infrastructure.BuyBox;

/// <summary>
/// Reason codes for Buy Box selection decisions.
/// </summary>
public enum BuyBoxSelectionReason
{
    /// <summary>
    /// Successfully selected Buy Box winner.
    /// </summary>
    Success = 0,

    /// <summary>
    /// No offers available for comparison.
    /// </summary>
    NoOffers = 1,

    /// <summary>
    /// No offers match the filter criteria.
    /// </summary>
    NoMatchingOffers = 2,

    /// <summary>
    /// VWare already owns the Buy Box.
    /// </summary>
    VWareAlreadyWinner = 3,

    /// <summary>
    /// Cannot win Buy Box - price would violate minimum profit margin.
    /// </summary>
    MinProfitViolation = 4,

    /// <summary>
    /// Multiple offers with same price - selected by secondary criteria.
    /// </summary>
    TieBreaker = 5,

    /// <summary>
    /// No competitors with matching variant attributes.
    /// </summary>
    NoMatchingVariants = 6
}

/// <summary>
/// Result of Buy Box selection including winner, pricing recommendation, and reasoning.
/// </summary>
public class BuyBoxSelectionResult
{
    /// <summary>
    /// Whether a Buy Box winner was successfully determined.
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Reason code for the selection decision.
    /// </summary>
    public BuyBoxSelectionReason Reason { get; set; }

    /// <summary>
    /// Human-readable reason message.
    /// </summary>
    public string ReasonMessage { get; set; } = string.Empty;

    /// <summary>
    /// The Buy Box winning offer (lowest price that meets criteria).
    /// </summary>
    public BuyBoxOffer? Winner { get; set; }

    /// <summary>
    /// The winning price (effective price of the winner).
    /// </summary>
    public decimal? WinningPrice { get; set; }

    /// <summary>
    /// Recommended price for VWare to win/maintain Buy Box.
    /// </summary>
    public decimal? RecommendedPrice { get; set; }

    /// <summary>
    /// Whether VWare can win the Buy Box at recommended price while maintaining margin.
    /// </summary>
    public bool CanWinBuyBox { get; set; }

    /// <summary>
    /// Minimum price VWare needs to maintain the configured profit margin.
    /// </summary>
    public decimal? MinProfitPrice { get; set; }

    /// <summary>
    /// The price delta needed to win Buy Box (negative = need to lower price).
    /// </summary>
    public decimal? PriceDelta { get; set; }

    /// <summary>
    /// VWare's current offer in the competition (if any).
    /// </summary>
    public BuyBoxOffer? VWareOffer { get; set; }

    /// <summary>
    /// All offers that matched the filter criteria.
    /// </summary>
    public List<BuyBoxOffer> MatchingOffers { get; set; } = new();

    /// <summary>
    /// Total number of offers before filtering.
    /// </summary>
    public int TotalOffersCount { get; set; }

    /// <summary>
    /// Number of offers after filtering.
    /// </summary>
    public int FilteredOffersCount { get; set; }

    /// <summary>
    /// Creates a successful result with a winner.
    /// </summary>
    public static BuyBoxSelectionResult CreateSuccess(
        BuyBoxOffer winner,
        decimal? recommendedPrice,
        decimal? minProfitPrice,
        bool canWin,
        List<BuyBoxOffer> matchingOffers,
        BuyBoxOffer? vwareOffer = null)
    {
        return new BuyBoxSelectionResult
        {
            Success = true,
            Reason = BuyBoxSelectionReason.Success,
            ReasonMessage = "Buy Box winner determined successfully.",
            Winner = winner,
            WinningPrice = winner.EffectivePrice,
            RecommendedPrice = recommendedPrice,
            MinProfitPrice = minProfitPrice,
            CanWinBuyBox = canWin,
            PriceDelta = vwareOffer != null && recommendedPrice.HasValue
                ? recommendedPrice.Value - vwareOffer.EffectivePrice
                : null,
            VWareOffer = vwareOffer,
            MatchingOffers = matchingOffers,
            TotalOffersCount = matchingOffers.Count,
            FilteredOffersCount = matchingOffers.Count
        };
    }

    /// <summary>
    /// Creates a result indicating VWare already owns Buy Box.
    /// </summary>
    public static BuyBoxSelectionResult CreateVWareWinner(
        BuyBoxOffer vwareOffer,
        List<BuyBoxOffer> matchingOffers)
    {
        return new BuyBoxSelectionResult
        {
            Success = true,
            Reason = BuyBoxSelectionReason.VWareAlreadyWinner,
            ReasonMessage = "VWare already owns the Buy Box.",
            Winner = vwareOffer,
            WinningPrice = vwareOffer.EffectivePrice,
            RecommendedPrice = vwareOffer.EffectivePrice,
            CanWinBuyBox = true,
            VWareOffer = vwareOffer,
            MatchingOffers = matchingOffers,
            TotalOffersCount = matchingOffers.Count,
            FilteredOffersCount = matchingOffers.Count
        };
    }

    /// <summary>
    /// Creates a failure result with the given reason.
    /// </summary>
    public static BuyBoxSelectionResult CreateFailure(
        BuyBoxSelectionReason reason,
        string message,
        int totalCount = 0,
        int filteredCount = 0)
    {
        return new BuyBoxSelectionResult
        {
            Success = false,
            Reason = reason,
            ReasonMessage = message,
            TotalOffersCount = totalCount,
            FilteredOffersCount = filteredCount
        };
    }

    /// <summary>
    /// Creates a result indicating minimum profit violation.
    /// </summary>
    public static BuyBoxSelectionResult CreateMinProfitViolation(
        BuyBoxOffer winner,
        decimal minProfitPrice,
        decimal requiredPrice,
        List<BuyBoxOffer> matchingOffers,
        BuyBoxOffer? vwareOffer = null)
    {
        return new BuyBoxSelectionResult
        {
            Success = true,
            Reason = BuyBoxSelectionReason.MinProfitViolation,
            ReasonMessage = $"Cannot win Buy Box - required price {requiredPrice:N0} is below minimum profit price {minProfitPrice:N0}.",
            Winner = winner,
            WinningPrice = winner.EffectivePrice,
            RecommendedPrice = minProfitPrice, // Recommend minimum profit price instead
            MinProfitPrice = minProfitPrice,
            CanWinBuyBox = false,
            PriceDelta = vwareOffer != null ? minProfitPrice - vwareOffer.EffectivePrice : null,
            VWareOffer = vwareOffer,
            MatchingOffers = matchingOffers,
            TotalOffersCount = matchingOffers.Count,
            FilteredOffersCount = matchingOffers.Count
        };
    }
}
