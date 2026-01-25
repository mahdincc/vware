namespace VWare.Calculator.Service.Infrastructure.BuyBox.Snapshot;

/// <summary>
/// Abstraction for fetching market snapshots (offers) for a given product variant.
/// Implementations can be fake (for tests) or real (for production).
/// </summary>
public interface IMarketSnapshotProvider
{
    /// <summary>
    /// Retrieves a market snapshot for the specified product key.
    /// </summary>
    /// <param name="key">The product key identifying the variant.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A snapshot containing all offers for the product variant.</returns>
    Task<MarketSnapshot> GetSnapshotAsync(ProductKey key, CancellationToken ct = default);
}
