namespace VWare.Calculator.Service.Infrastructure.BuyBox.Snapshot;

/// <summary>
/// Test-friendly snapshot provider that loads fixtures from disk.
/// Used for deterministic testing without network calls.
/// </summary>
public class FakeSnapshotProvider : IMarketSnapshotProvider
{
    private readonly string _fixturesPath;
    private readonly BuyBoxConfiguration _config;

    /// <summary>
    /// Creates a FakeSnapshotProvider that loads fixtures from the specified path.
    /// </summary>
    /// <param name="fixturesPath">Directory containing JSON fixture files.</param>
    /// <param name="config">BuyBox configuration for parsing.</param>
    public FakeSnapshotProvider(string fixturesPath, BuyBoxConfiguration config)
    {
        _fixturesPath = fixturesPath ?? throw new ArgumentNullException(nameof(fixturesPath));
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>
    /// Loads a snapshot from a fixture file named {productId}.json
    /// </summary>
    public async Task<MarketSnapshot> GetSnapshotAsync(ProductKey key, CancellationToken ct = default)
    {
        var fileName = $"{key.SnappShopProductId}.json";
        var filePath = Path.Combine(_fixturesPath, fileName);

        if (!File.Exists(filePath))
        {
            return MarketSnapshot.Empty(key);
        }

        var json = await File.ReadAllTextAsync(filePath, ct);
        return SnapshotParser.Parse(json, key, _config);
    }

    /// <summary>
    /// Loads a snapshot from a specific fixture file.
    /// </summary>
    /// <param name="fixtureName">Name of the fixture file (with or without .json extension).</param>
    /// <param name="key">Product key for the snapshot.</param>
    /// <param name="ct">Cancellation token.</param>
    public async Task<MarketSnapshot> GetSnapshotFromFixtureAsync(
        string fixtureName,
        ProductKey key,
        CancellationToken ct = default)
    {
        var fileName = fixtureName.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
            ? fixtureName
            : $"{fixtureName}.json";

        var filePath = Path.Combine(_fixturesPath, fileName);

        if (!File.Exists(filePath))
        {
            return MarketSnapshot.Empty(key);
        }

        var json = await File.ReadAllTextAsync(filePath, ct);
        return SnapshotParser.Parse(json, key, _config);
    }
}
