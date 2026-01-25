namespace VWare.Calculator.Service.Infrastructure.BuyBox.Logging;

/// <summary>
/// Structured log model for BuyBox decisions.
/// Enables production auditing and debugging.
/// </summary>
public record BuyBoxDecisionLog
{
    /// <summary>
    /// The product ID.
    /// </summary>
    public required string ProductId { get; init; }

    /// <summary>
    /// The canonical variant key (productId|normalizedColor).
    /// </summary>
    public required string VariantKey { get; init; }

    /// <summary>
    /// VWare's purchase cost for this product.
    /// </summary>
    public decimal? Cost { get; init; }

    /// <summary>
    /// Minimum price to maintain profit margin.
    /// </summary>
    public decimal? MinPrice { get; init; }

    /// <summary>
    /// Current BuyBox price from winner.
    /// </summary>
    public decimal? BuyBoxPrice { get; init; }

    /// <summary>
    /// Recommended price for VWare.
    /// </summary>
    public decimal? RecommendedPrice { get; init; }

    /// <summary>
    /// Decision status/reason.
    /// </summary>
    public required string Status { get; init; }

    /// <summary>
    /// Additional reason codes for the decision.
    /// </summary>
    public required List<string> ReasonCodes { get; init; }

    /// <summary>
    /// Number of competitors in the market.
    /// </summary>
    public int CompetitorCount { get; init; }

    /// <summary>
    /// When this snapshot was captured.
    /// </summary>
    public required DateTimeOffset CapturedAt { get; init; }

    /// <summary>
    /// Creates a log entry from a BuyBox selection result.
    /// </summary>
    /// <param name="productId">Product ID.</param>
    /// <param name="variantKey">Variant key.</param>
    /// <param name="purchaseCost">Purchase cost if available.</param>
    /// <param name="result">The selection result.</param>
    /// <param name="capturedAt">When captured.</param>
    /// <returns>A log entry.</returns>
    public static BuyBoxDecisionLog FromResult(
        string productId,
        string variantKey,
        decimal? purchaseCost,
        BuyBoxSelectionResult result,
        DateTimeOffset capturedAt)
    {
        return new BuyBoxDecisionLog
        {
            ProductId = productId ?? "unknown",
            VariantKey = variantKey ?? "unknown",
            Cost = purchaseCost,
            MinPrice = result.MinProfitPrice,
            BuyBoxPrice = result.WinningPrice,
            RecommendedPrice = result.RecommendedPrice,
            Status = result.Reason.ToString(),
            ReasonCodes = BuildReasonCodes(result),
            CompetitorCount = result.FilteredOffersCount,
            CapturedAt = capturedAt
        };
    }

    /// <summary>
    /// Builds a list of reason codes based on the result.
    /// </summary>
    private static List<string> BuildReasonCodes(BuyBoxSelectionResult result)
    {
        var codes = new List<string> { result.Reason.ToString() };

        if (result.CanWinBuyBox)
        {
            codes.Add("CAN_WIN");
        }

        if (!result.CanWinBuyBox && result.Success)
        {
            codes.Add("CANNOT_WIN_PROFITABLY");
        }

        if (result.VWareOffer != null)
        {
            codes.Add("VWARE_IN_MARKET");
        }

        if (result.Winner?.IsVWare == true)
        {
            codes.Add("VWARE_IS_WINNER");
        }

        if (result.Reason == BuyBoxSelectionReason.MinProfitViolation)
        {
            codes.Add("MIN_PROFIT_VIOLATION");
        }

        if (result.Reason == BuyBoxSelectionReason.NoOffers ||
            result.Reason == BuyBoxSelectionReason.NoMatchingOffers)
        {
            codes.Add("NO_COMPETITION");
        }

        return codes;
    }

    /// <summary>
    /// Converts to a dictionary for structured logging.
    /// </summary>
    public Dictionary<string, object?> ToDictionary()
    {
        return new Dictionary<string, object?>
        {
            ["productId"] = ProductId,
            ["variantKey"] = VariantKey,
            ["cost"] = Cost,
            ["minPrice"] = MinPrice,
            ["buyBoxPrice"] = BuyBoxPrice,
            ["recommendedPrice"] = RecommendedPrice,
            ["status"] = Status,
            ["reasonCodes"] = ReasonCodes,
            ["competitorCount"] = CompetitorCount,
            ["capturedAt"] = CapturedAt
        };
    }
}
