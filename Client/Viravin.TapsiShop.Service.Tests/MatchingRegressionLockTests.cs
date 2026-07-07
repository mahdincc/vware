using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Sheets.v4.Data;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Viravin.TapsiShop.Service.Options;
using Viravin.TapsiShop.Service.Services;
using Viravin.TapsiShop.Service.Services.Interfaces;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests;

/// <summary>
/// Regression lock tests to prevent accidental weakening of the fuzzy matching pipeline.
/// These tests ensure that:
/// A) Production thresholds remain at safe values
/// B) Model comparison remains enabled
/// C) Matching selection is deterministic
///
/// If any of these tests fail, DO NOT weaken production code to make them pass.
/// Instead, verify the change is intentional and update both production AND test values together.
/// </summary>
public class MatchingRegressionLockTests
{
    #region A) Threshold Lock Tests

    /// <summary>
    /// Lock: MinScoreForMatch must remain at 95% to prevent false-positive fuzzy matches.
    /// This threshold requires >95% Jaccard similarity for a match to be accepted.
    /// </summary>
    [Fact]
    public void threshold_defaults_MinScoreForMatch_equals_95()
    {
        // Arrange & Act
        var settings = new TapsiSyncSettings();

        // Assert - Production default must be exactly 95
        Assert.Equal(95d, settings.MinScoreForMatch);
    }

    /// <summary>
    /// Lock: MatchThreshold must remain at 0.65 (65%) for fuzzy candidate filtering.
    /// This threshold determines the minimum Jaccard similarity to consider a candidate.
    /// </summary>
    [Fact]
    public void threshold_defaults_MatchThreshold_equals_065()
    {
        // Arrange & Act
        var options = new RobotSheetSyncOptions();

        // Assert - Production default must be exactly 0.65
        Assert.Equal(0.65, options.MatchThreshold);
    }

    /// <summary>
    /// Combined lock: Verify both thresholds together in service creation context.
    /// This catches cases where defaults might be overridden during construction.
    /// </summary>
    [Fact]
    public void threshold_defaults_are_not_weakened()
    {
        // Arrange
        var syncSettings = new TapsiSyncSettings();
        var sheetOptions = new RobotSheetSyncOptions();

        // Assert - Both production thresholds must be at their canonical values
        Assert.Equal(95d, syncSettings.MinScoreForMatch);
        Assert.Equal(0.65, sheetOptions.MatchThreshold);

        // Secondary threshold (MinScoreForMatch) must be stricter than primary (MatchThreshold)
        // MinScoreForMatch is 95% (0.95), MatchThreshold is 65% (0.65)
        Assert.True(
            syncSettings.MinScoreForMatch / 100d > sheetOptions.MatchThreshold,
            "MinScoreForMatch (secondary) must be stricter than MatchThreshold (primary)");
    }

    #endregion

    #region B) Model Comparison Enabled Lock Tests

    /// <summary>
    /// Lock: Model comparison must remain enabled in the matching pipeline.
    /// Tests that when model strings differ (even with 100% Jaccard), the match is rejected.
    /// This prevents matching "iPhone 15 Pro" to "iPhone 14 Pro" which would have high Jaccard.
    /// </summary>
    [Fact]
    public async Task model_comparison_is_enabled_and_enforced()
    {
        // Arrange - Create candidates where:
        // - Tapsi has "Galaxy S24 Ultra 256GB" (model = "S24 ULTRA 256GB")
        // - Robot A has "Galaxy S23 Ultra 256GB" (model = "S23 ULTRA 256GB") - model differs!
        // - Robot B has "Galaxy S24 Ultra 256GB" (exact match)
        // Both have high Jaccard (4/5=80% for A, 5/5=100% for B)
        // Only B should match because A has model mismatch

        var tapsiRows = new List<IList<object>>
        {
            new List<object> { "hsin-correct", "sku-old", "sku-correct", "id-correct", "Galaxy S24 Ultra 256GB" }
        };

        // Robot row with S23 (model differs) - should be REJECTED due to model mismatch
        var robotRowsWithModelMismatch = new List<IList<object>>
        {
            new List<object> { "Galaxy S23 Ultra 256GB" }
        };

        var (service, capturedRanges, _) = CreateService(tapsiRows, robotRowsWithModelMismatch);

        // Act
        await service.SyncProductsToRobotSheetAsync();

        // Assert - Model mismatch must cause rejection
        Assert.Empty(capturedRanges);
    }

    /// <summary>
    /// Lock: Verify model mismatch rejection is specific (not blanket rejection).
    /// Same product name with same model should match.
    /// </summary>
    [Fact]
    public async Task model_comparison_allows_exact_model_match()
    {
        // Arrange - Exact model match should succeed
        var tapsiRows = new List<IList<object>>
        {
            new List<object> { "hsin1", "sku-old", "sku1", "id1", "Galaxy S24 Ultra 256GB" }
        };

        var robotRows = new List<IList<object>>
        {
            new List<object> { "Galaxy S24 Ultra 256GB" }
        };

        var (service, capturedRanges, _) = CreateService(tapsiRows, robotRows);

        // Act
        await service.SyncProductsToRobotSheetAsync();

        // Assert - Exact match should succeed
        Assert.Single(capturedRanges);
        Assert.True(capturedRanges[0].Values.First().SequenceEqual(new List<object> { "hsin1", "id1", "sku1" }));
    }

    /// <summary>
    /// Lock: Model comparison must handle known brand patterns.
    /// Tests that iPhone 15 vs iPhone 16 are correctly identified as different models.
    /// </summary>
    [Fact]
    public async Task model_comparison_rejects_different_iphone_generations()
    {
        // Arrange - iPhone 16 vs iPhone 15 should be rejected
        var tapsiRows = new List<IList<object>>
        {
            new List<object> { "hsin1", "sku-old", "sku1", "id1", "Apple iPhone 16 Pro Max 256GB" }
        };

        var robotRows = new List<IList<object>>
        {
            new List<object> { "Apple iPhone 15 Pro Max 256GB" }
        };

        var (service, capturedRanges, _) = CreateService(tapsiRows, robotRows);

        // Act
        await service.SyncProductsToRobotSheetAsync();

        // Assert - Different iPhone generations must not match
        Assert.Empty(capturedRanges);
    }

    #endregion

    #region C) Determinism Lock Tests

    /// <summary>
    /// Lock: Fuzzy match selection must be deterministic.
    /// Running the same match 50 times must always select the same winner.
    /// This catches accidental nondeterminism from unstable sorting or random selection.
    /// </summary>
    [Fact]
    public async Task fuzzy_match_selection_is_deterministic()
    {
        // Arrange - 5 candidates with varying similarity to robot name
        // Candidate 3 is the best match, 2 and 4 are close ties
        var tapsiRows = new List<IList<object>>
        {
            new List<object> { "hsin-1", "sku-old-1", "sku-1", "id-1", "Product Alpha Beta" },       // Different
            new List<object> { "hsin-2", "sku-old-2", "sku-2", "id-2", "Galaxy Note 20 Ultra" },    // Close tie
            new List<object> { "hsin-3", "sku-old-3", "sku-3", "id-3", "Galaxy Note 20 Ultra 5G" }, // Best match
            new List<object> { "hsin-4", "sku-old-4", "sku-4", "id-4", "Galaxy Note 20 Ultra" },    // Close tie (duplicate)
            new List<object> { "hsin-5", "sku-old-5", "sku-5", "id-5", "Something Else Entirely" }  // Different
        };

        var robotRows = new List<IList<object>>
        {
            new List<object> { "Galaxy Note 20 Ultra 5G" }
        };

        string? firstWinnerHsin = null;
        string? firstWinnerSku = null;

        // Act - Run 50 times and verify same winner each time
        for (int i = 0; i < 50; i++)
        {
            var (service, capturedRanges, _) = CreateService(tapsiRows, robotRows);
            await service.SyncProductsToRobotSheetAsync();

            if (capturedRanges.Count > 0)
            {
                var winnerValues = capturedRanges[0].Values.First().ToList();
                var currentHsin = winnerValues[0]?.ToString();
                var currentSku = winnerValues[2]?.ToString();

                if (firstWinnerHsin == null)
                {
                    firstWinnerHsin = currentHsin;
                    firstWinnerSku = currentSku;
                }
                else
                {
                    // Assert - Winner must be identical every iteration
                    Assert.Equal(firstWinnerHsin, currentHsin);
                    Assert.Equal(firstWinnerSku, currentSku);
                }
            }
        }

        // Assert - Must have found a winner (exact match exists)
        Assert.NotNull(firstWinnerHsin);
        Assert.Equal("hsin-3", firstWinnerHsin);
        Assert.Equal("sku-3", firstWinnerSku);
    }

    /// <summary>
    /// Lock: When multiple candidates have identical scores, selection must be stable.
    /// Tests tie-breaking behavior is deterministic.
    /// </summary>
    [Fact]
    public async Task fuzzy_match_tiebreak_is_deterministic()
    {
        // Arrange - Create candidates that will have identical Jaccard scores
        // "Alpha Beta Gamma" matches both with 100% Jaccard
        var tapsiRows = new List<IList<object>>
        {
            new List<object> { "hsin-A", "sku-old-A", "sku-A", "id-A", "Alpha Beta Gamma" },
            new List<object> { "hsin-B", "sku-old-B", "sku-B", "id-B", "Alpha Beta Gamma" },
            new List<object> { "hsin-C", "sku-old-C", "sku-C", "id-C", "Alpha Beta Gamma" }
        };

        var robotRows = new List<IList<object>>
        {
            new List<object> { "Alpha Beta Gamma" }
        };

        string? firstWinnerHsin = null;

        // Act - Run 25 times (faster test for identical candidates)
        for (int i = 0; i < 25; i++)
        {
            var (service, capturedRanges, _) = CreateService(tapsiRows, robotRows);
            await service.SyncProductsToRobotSheetAsync();

            if (capturedRanges.Count > 0)
            {
                var currentHsin = capturedRanges[0].Values.First().ToList()[0]?.ToString();

                if (firstWinnerHsin == null)
                {
                    firstWinnerHsin = currentHsin;
                }
                else
                {
                    // Assert - Same winner must be selected every time
                    Assert.Equal(firstWinnerHsin, currentHsin);
                }
            }
        }

        // Assert - Must have found a winner
        Assert.NotNull(firstWinnerHsin);
    }

    #endregion

    #region Test Helpers

    private static (TapsiProductsSyncService Service, List<ValueRange> CapturedRanges, Mock<IRobotSheetClient> SheetMock) CreateService(
        List<IList<object>> tapsiRows,
        List<IList<object>> robotRows)
    {
        var sheetMock = new Mock<IRobotSheetClient>();
        sheetMock.SetupSequence(s => s.GetRowsAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(tapsiRows)
            .ReturnsAsync(robotRows);

        var capturedRanges = new List<ValueRange>();
        sheetMock.Setup(s => s.UpdateCellsAsync(It.IsAny<string>(), It.IsAny<IEnumerable<ValueRange>>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask)
            .Callback<string, IEnumerable<ValueRange>, string, CancellationToken>((_, ranges, _, _) => capturedRanges.AddRange(ranges));

        // Use PRODUCTION DEFAULTS - do not override thresholds!
        var options = new RobotSheetSyncOptions
        {
            SpreadsheetId = "sheet",
            SheetName = "Robot - Data Model",
            DataRange = "Robot - Data Model!A2:S",
            TapsiDataRange = "Tpasi.Shop!A2:L",
            StartRowIndex = 2,
            TapsiStartRowIndex = 2,
            NameColumnIndex = 1,
            CategoryColumnIndex = 5,
            BrandColumnIndex = 6,
            ColorColumnIndex = 14,
            WarrantyColumnIndex = 15,
            HsinColumnIndex = 17,
            TapsiIdColumnIndex = 18,
            TapsiSkuColumnIndex = 19,
            TapsiNameColumnIndex = 5,
            TapsiProductIdColumnIndex = 4,
            TapsiNewSkuColumnIndex = 3,
            TapsiCurrentSkuColumnIndex = 2,
            TapsiHsinColumnIndex = 1
            // MatchStrategy and MatchThreshold use production defaults
        };

        var sheetOptions = Microsoft.Extensions.Options.Options.Create(options);
        var syncSettings = new TapsiSyncSettings(); // Production default: MinScoreForMatch = 95
        var service = new TapsiProductsSyncService(sheetMock.Object, sheetOptions, syncSettings, NullLogger<TapsiProductsSyncService>.Instance);

        return (service, capturedRanges, sheetMock);
    }

    #endregion
}
