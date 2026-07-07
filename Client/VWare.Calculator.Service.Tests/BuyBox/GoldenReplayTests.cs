using System.Text.Json;
using System.Text.Json.Serialization;
using FluentAssertions;
using VWare.Calculator.Service.Infrastructure.BuyBox;
using VWare.Calculator.Service.Infrastructure.BuyBox.Snapshot;
using Xunit;

namespace VWare.Calculator.Service.Tests.BuyBox;

/// <summary>
/// Golden Master E2E tests that replay recorded inputs and verify exact outputs.
/// Uses the REAL BuyBoxSelector.Select method.
///
/// To update goldens when algorithm changes are intentional:
///   Windows: set UpdateGoldens=true and run tests
///   Linux/Mac: UpdateGoldens=true dotnet test --filter GoldenReplayTests
/// </summary>
public class GoldenReplayTests
{
    private readonly string _goldensPath;
    private readonly string _fixturesPath;
    private readonly BuyBoxConfiguration _config;
    private readonly BuyBoxSelector _selector;
    private readonly bool _updateGoldens;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public GoldenReplayTests()
    {
        // Use AppContext.BaseDirectory for xUnit compatibility
        _goldensPath = Path.Combine(AppContext.BaseDirectory, "Golden");
        _fixturesPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "SnappshopSnapshots");
        _config = BuyBoxTestFixtures.DefaultConfig;
        _selector = new BuyBoxSelector(_config);

        // Check for update mode via environment variable
        var updateGoldensEnv = Environment.GetEnvironmentVariable("UpdateGoldens");
        _updateGoldens = string.Equals(updateGoldensEnv, "true", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void replay_all_golden_files()
    {
        // Arrange
        if (!Directory.Exists(_goldensPath))
        {
            Assert.Fail($"Golden directory not found: {_goldensPath}");
            return;
        }

        var goldenFiles = Directory.GetFiles(_goldensPath, "*.json");
        if (goldenFiles.Length == 0)
        {
            Assert.Fail("No golden files found in Golden directory");
            return;
        }

        var failures = new List<string>();
        var updatedCount = 0;

        // Act & Assert
        foreach (var file in goldenFiles)
        {
            try
            {
                var golden = LoadGolden(file);
                var result = ExecuteGoldenTest(golden);

                if (_updateGoldens)
                {
                    UpdateGolden(file, golden, result);
                    updatedCount++;
                }
                else
                {
                    var diff = CompareResults(golden, result);
                    if (diff != null)
                    {
                        failures.Add($"\n=== {golden.TestId} ({Path.GetFileName(file)}) ===\n{diff}");
                    }
                }
            }
            catch (Exception ex)
            {
                failures.Add($"\n=== {Path.GetFileName(file)} ===\nError: {ex.Message}");
            }
        }

        // Assert
        if (_updateGoldens)
        {
            Assert.Fail($"Goldens updated ({updatedCount} files). Review changes in Tests/Golden/*.json before committing.");
        }

        if (failures.Any())
        {
            Assert.Fail($"Golden test failures ({failures.Count}):{string.Join("", failures)}");
        }
    }

    [Theory]
    [InlineData("GOLD-001_standard_win.json")]
    [InlineData("GOLD-002_min_profit_violation.json")]
    [InlineData("GOLD-003_no_offers.json")]
    [InlineData("GOLD-004_color_filtered.json")]
    [InlineData("GOLD-005_vware_already_winner.json")]
    public void replay_individual_golden(string goldenFileName)
    {
        // Arrange
        var filePath = Path.Combine(_goldensPath, goldenFileName);
        if (!File.Exists(filePath))
        {
            Assert.Fail($"Golden file not found: {filePath}");
            return;
        }

        var golden = LoadGolden(filePath);

        // Act
        var result = ExecuteGoldenTest(golden);

        // Assert
        if (_updateGoldens)
        {
            UpdateGolden(filePath, golden, result);
            Assert.Fail($"Golden {golden.TestId} updated. Review changes before committing.");
        }

        var diff = CompareResults(golden, result);
        if (diff != null)
        {
            Assert.Fail($"Golden {golden.TestId} mismatch:\n{diff}");
        }
    }

    private BuyBoxSelectionResult ExecuteGoldenTest(GoldenTestCase golden)
    {
        List<BuyBoxOffer> offers;

        // Load offers either from fixture file or inline offers array
        if (golden.Input.Offers != null && golden.Input.Offers.Any())
        {
            offers = golden.Input.Offers;
        }
        else if (!string.IsNullOrEmpty(golden.Input.SnapshotFixturePath))
        {
            var fixturePath = Path.Combine(_fixturesPath, golden.Input.SnapshotFixturePath);
            if (!File.Exists(fixturePath))
            {
                throw new FileNotFoundException($"Fixture file not found: {fixturePath}");
            }

            var json = File.ReadAllText(fixturePath);
            var key = new ProductKey
            {
                SnappShopProductId = golden.Input.ProductKey.SnappShopProductId,
                ColorName = golden.Input.ProductKey.ColorName,
                VariationId = golden.Input.ProductKey.VariationId
            };
            var snapshot = SnapshotParser.Parse(json, key, _config);
            offers = snapshot.Offers;
        }
        else
        {
            offers = new List<BuyBoxOffer>();
        }

        // Execute the REAL BuyBoxSelector.Select method
        return _selector.Select(offers, null, golden.Input.PurchaseCost);
    }

    private string? CompareResults(GoldenTestCase golden, BuyBoxSelectionResult actual)
    {
        var expected = golden.Expected;
        var diffs = new List<string>();

        // Compare Success
        if (expected.Success != actual.Success)
        {
            diffs.Add($"  Success: expected={expected.Success}, actual={actual.Success}");
        }

        // Compare Reason
        var actualReason = actual.Reason.ToString();
        if (!string.Equals(expected.Reason, actualReason, StringComparison.OrdinalIgnoreCase))
        {
            diffs.Add($"  Reason: expected={expected.Reason}, actual={actualReason}");
        }

        // Compare CanWinBuyBox
        if (expected.CanWinBuyBox != actual.CanWinBuyBox)
        {
            diffs.Add($"  CanWinBuyBox: expected={expected.CanWinBuyBox}, actual={actual.CanWinBuyBox}");
        }

        // Compare RecommendedPrice (if expected is specified)
        if (expected.RecommendedPrice.HasValue && expected.RecommendedPrice != actual.RecommendedPrice)
        {
            diffs.Add($"  RecommendedPrice: expected={expected.RecommendedPrice}, actual={actual.RecommendedPrice}");
        }

        // Compare MinProfitPrice (if expected is specified)
        if (expected.MinProfitPrice.HasValue && expected.MinProfitPrice != actual.MinProfitPrice)
        {
            diffs.Add($"  MinProfitPrice: expected={expected.MinProfitPrice}, actual={actual.MinProfitPrice}");
        }

        // Compare WinnerVendorId
        var actualWinnerVendorId = actual.Winner?.VendorId;
        if (expected.WinnerVendorId != actualWinnerVendorId)
        {
            diffs.Add($"  WinnerVendorId: expected={expected.WinnerVendorId ?? "null"}, actual={actualWinnerVendorId ?? "null"}");
        }

        // Compare WinnerPrice
        if (expected.WinnerPrice.HasValue && expected.WinnerPrice != actual.WinningPrice)
        {
            diffs.Add($"  WinnerPrice: expected={expected.WinnerPrice}, actual={actual.WinningPrice}");
        }

        // Compare FilteredOffersCount
        if (expected.FilteredOffersCount.HasValue && expected.FilteredOffersCount != actual.FilteredOffersCount)
        {
            diffs.Add($"  FilteredOffersCount: expected={expected.FilteredOffersCount}, actual={actual.FilteredOffersCount}");
        }

        return diffs.Any() ? string.Join("\n", diffs) : null;
    }

    private void UpdateGolden(string filePath, GoldenTestCase golden, BuyBoxSelectionResult actual)
    {
        var updated = golden with
        {
            Expected = new GoldenExpected
            {
                Success = actual.Success,
                Reason = actual.Reason.ToString(),
                CanWinBuyBox = actual.CanWinBuyBox,
                RecommendedPrice = actual.RecommendedPrice,
                MinProfitPrice = actual.MinProfitPrice,
                WinnerVendorId = actual.Winner?.VendorId,
                WinnerPrice = actual.WinningPrice,
                FilteredOffersCount = actual.FilteredOffersCount
            }
        };

        var json = JsonSerializer.Serialize(updated, JsonOptions);
        File.WriteAllText(filePath, json);
    }

    private GoldenTestCase LoadGolden(string filePath)
    {
        var json = File.ReadAllText(filePath);
        var golden = JsonSerializer.Deserialize<GoldenTestCase>(json, JsonOptions);
        if (golden == null)
        {
            throw new InvalidOperationException($"Failed to deserialize golden file: {filePath}");
        }
        return golden;
    }

    #region Golden Test Models

    private record GoldenTestCase
    {
        [JsonPropertyName("testId")]
        public string TestId { get; init; } = "";

        [JsonPropertyName("description")]
        public string Description { get; init; } = "";

        [JsonPropertyName("input")]
        public required GoldenInput Input { get; init; }

        [JsonPropertyName("expected")]
        public required GoldenExpected Expected { get; init; }
    }

    private record GoldenInput
    {
        [JsonPropertyName("productKey")]
        public required ProductKeyDto ProductKey { get; init; }

        [JsonPropertyName("purchaseCost")]
        public decimal? PurchaseCost { get; init; }

        [JsonPropertyName("snapshotFixturePath")]
        public string? SnapshotFixturePath { get; init; }

        [JsonPropertyName("offers")]
        public List<BuyBoxOffer>? Offers { get; init; }
    }

    private record ProductKeyDto
    {
        [JsonPropertyName("snappShopProductId")]
        public string SnappShopProductId { get; init; } = "";

        [JsonPropertyName("colorName")]
        public string? ColorName { get; init; }

        [JsonPropertyName("variationId")]
        public string? VariationId { get; init; }
    }

    private record GoldenExpected
    {
        [JsonPropertyName("success")]
        public bool Success { get; init; }

        [JsonPropertyName("reason")]
        public string Reason { get; init; } = "";

        [JsonPropertyName("canWinBuyBox")]
        public bool CanWinBuyBox { get; init; }

        [JsonPropertyName("recommendedPrice")]
        public decimal? RecommendedPrice { get; init; }

        [JsonPropertyName("minProfitPrice")]
        public decimal? MinProfitPrice { get; init; }

        [JsonPropertyName("winnerVendorId")]
        public string? WinnerVendorId { get; init; }

        [JsonPropertyName("winnerPrice")]
        public decimal? WinnerPrice { get; init; }

        [JsonPropertyName("filteredOffersCount")]
        public int? FilteredOffersCount { get; init; }
    }

    #endregion
}

/// <summary>
/// Helper class for creating and managing golden master test files.
/// </summary>
public static class GoldenTestHelper
{
    /// <summary>
    /// Creates a new golden file from a test execution.
    /// Used for initial golden file creation.
    /// </summary>
    public static void CreateGolden(
        string testId,
        string description,
        ProductKey key,
        decimal? purchaseCost,
        string? snapshotFixturePath,
        BuyBoxSelectionResult result,
        string outputPath)
    {
        var golden = new
        {
            testId,
            description,
            input = new
            {
                productKey = new
                {
                    snappShopProductId = key.SnappShopProductId,
                    colorName = key.ColorName,
                    variationId = key.VariationId
                },
                purchaseCost,
                snapshotFixturePath
            },
            expected = new
            {
                success = result.Success,
                reason = result.Reason.ToString(),
                canWinBuyBox = result.CanWinBuyBox,
                recommendedPrice = result.RecommendedPrice,
                minProfitPrice = result.MinProfitPrice,
                winnerVendorId = result.Winner?.VendorId,
                winnerPrice = result.WinningPrice,
                filteredOffersCount = result.FilteredOffersCount
            }
        };

        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        var json = JsonSerializer.Serialize(golden, options);
        File.WriteAllText(outputPath, json);
    }
}
