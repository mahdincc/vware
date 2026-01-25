namespace VWare.Calculator.Service.Infrastructure.BuyBox.Snapshot;

/// <summary>
/// Production snapshot provider skeleton.
/// Currently accepts raw JSON via method injection (no network calls by default).
/// Later will be wired to HTTP/crawler.
/// </summary>
public class RealSnapshotProvider : IMarketSnapshotProvider
{
    private readonly BuyBoxConfiguration _config;
    private readonly Dictionary<string, string> _rawJsonCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Creates a RealSnapshotProvider with the given configuration.
    /// </summary>
    /// <param name="config">BuyBox configuration.</param>
    public RealSnapshotProvider(BuyBoxConfiguration config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>
    /// Injects raw JSON for a product (for transition period before HTTP wiring).
    /// </summary>
    /// <param name="snappShopProductId">The product ID to associate the JSON with.</param>
    /// <param name="rawJson">The raw JSON response.</param>
    public void InjectRawJson(string snappShopProductId, string rawJson)
    {
        if (string.IsNullOrWhiteSpace(snappShopProductId))
            throw new ArgumentNullException(nameof(snappShopProductId));

        _rawJsonCache[snappShopProductId] = rawJson ?? string.Empty;
    }

    /// <summary>
    /// Clears all injected JSON from the cache.
    /// </summary>
    public void ClearCache()
    {
        _rawJsonCache.Clear();
    }

    /// <summary>
    /// Retrieves a snapshot from injected JSON or returns empty if not found.
    /// </summary>
    public Task<MarketSnapshot> GetSnapshotAsync(ProductKey key, CancellationToken ct = default)
    {
        if (!_rawJsonCache.TryGetValue(key.SnappShopProductId, out var json))
        {
            return Task.FromResult(MarketSnapshot.Empty(key));
        }

        var snapshot = SnapshotParser.Parse(json, key, _config);
        return Task.FromResult(snapshot);
    }

    /// <summary>
    /// Parses raw JSON directly without caching.
    /// Useful for one-off parsing operations.
    /// </summary>
    /// <param name="rawJson">Raw JSON to parse.</param>
    /// <param name="key">Product key.</param>
    /// <returns>Parsed snapshot.</returns>
    public MarketSnapshot ParseRawJson(string rawJson, ProductKey key)
    {
        return SnapshotParser.Parse(rawJson, key, _config);
    }

    /// <summary>
    /// Parses raw JSON with explicit capture time.
    /// </summary>
    /// <param name="rawJson">Raw JSON to parse.</param>
    /// <param name="key">Product key.</param>
    /// <param name="capturedAt">Capture timestamp.</param>
    /// <returns>Parsed snapshot.</returns>
    public MarketSnapshot ParseRawJson(string rawJson, ProductKey key, DateTimeOffset capturedAt)
    {
        return SnapshotParser.Parse(rawJson, key, _config, capturedAt);
    }
}
