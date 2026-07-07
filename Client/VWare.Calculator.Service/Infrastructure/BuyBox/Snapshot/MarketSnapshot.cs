namespace VWare.Calculator.Service.Infrastructure.BuyBox.Snapshot;

/// <summary>
/// Represents a point-in-time snapshot of all offers for a product variant.
/// </summary>
public record MarketSnapshot
{
    /// <summary>
    /// The product key that identifies this snapshot.
    /// </summary>
    public required ProductKey Key { get; init; }

    /// <summary>
    /// All offers parsed from the snapshot.
    /// </summary>
    public required List<BuyBoxOffer> Offers { get; init; }

    /// <summary>
    /// When this snapshot was captured.
    /// </summary>
    public required DateTimeOffset CapturedAt { get; init; }

    /// <summary>
    /// The declared BuyBox winner offer ID from the raw API response (if present).
    /// This is the official buybox winner per SnappShop, not our computed winner.
    /// </summary>
    public string? DeclaredBuyBoxOfferId { get; init; }

    /// <summary>
    /// Number of offers in the snapshot.
    /// </summary>
    public int OffersCount => Offers.Count;

    /// <summary>
    /// The derived BuyBox winner based on our selection algorithm.
    /// This is computed separately and does NOT override DeclaredBuyBoxOfferId.
    /// </summary>
    public BuyBoxOffer? DerivedWinner => Offers
        .Where(o => o.InStock)
        .OrderBy(o => o.EffectivePrice)
        .ThenByDescending(o => o.ShippingPriority)
        .ThenByDescending(o => o.VendorRatePriority)
        .ThenBy(o => o.VendorName)
        .FirstOrDefault();

    /// <summary>
    /// The BuyBox price from the derived winner.
    /// </summary>
    public decimal? BuyBoxPrice => DerivedWinner?.EffectivePrice;

    /// <summary>
    /// Number of in-stock offers.
    /// </summary>
    public int InStockCount => Offers.Count(o => o.InStock);

    /// <summary>
    /// Number of out-of-stock offers.
    /// </summary>
    public int OutOfStockCount => Offers.Count(o => !o.InStock);

    /// <summary>
    /// Creates an empty snapshot for a given product key.
    /// </summary>
    public static MarketSnapshot Empty(ProductKey key) => new()
    {
        Key = key,
        Offers = new List<BuyBoxOffer>(),
        CapturedAt = DateTimeOffset.UtcNow
    };

    /// <summary>
    /// Creates an empty snapshot with a specific capture time.
    /// </summary>
    public static MarketSnapshot Empty(ProductKey key, DateTimeOffset capturedAt) => new()
    {
        Key = key,
        Offers = new List<BuyBoxOffer>(),
        CapturedAt = capturedAt
    };
}
