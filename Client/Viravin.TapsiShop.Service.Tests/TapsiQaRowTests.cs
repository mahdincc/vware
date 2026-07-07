using Viravin.TapsiShop.Service.Core.Qa;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests;

/// <summary>
/// Unit tests for TapsiQaRow.
/// </summary>
public class TapsiQaRowTests
{
    [Fact]
    public void CreateSkipped_SetsCorrectProperties()
    {
        // Arrange
        var runId = "run-001";
        var sku = "SKU-123";
        var hsin = "HSIN-456";
        var skipReason = "No supplier price";
        var errorFlag = "NO_SUPPLIER";

        // Act
        var row = TapsiQaRow.CreateSkipped(runId, sku, hsin, skipReason, errorFlag);

        // Assert
        Assert.Equal(runId, row.RunId);
        Assert.Equal(sku, row.Sku);
        Assert.Equal(hsin, row.Hsin);
        Assert.False(row.IsSuccess);
        Assert.Equal(skipReason, row.SkipReason);
        Assert.Equal(errorFlag, row.ErrorFlag);
        Assert.Equal("Skipped", row.ApiResult);
        Assert.Equal("Blocked", row.GuardVerdict);
        Assert.Equal(skipReason, row.GuardReason);
    }

    [Fact]
    public void CreateSuccess_SetsCorrectProperties()
    {
        // Arrange
        var runId = "run-002";
        var sku = "SKU-789";
        var hsin = "HSIN-ABC";
        var supplierName = "Mobile140";
        var supplierPriceToman = 1000000m;
        var supplierPriceRial = 10000000m;
        var crawledAt = new DateTime(2024, 1, 15, 10, 30, 0, DateTimeKind.Utc);
        var targetOriginal = 12000000L;
        var targetSpecial = 11500000L;
        var targetStock = 5;
        var categoryKey = "mobile";
        var achievedMargin = 7.5m;
        var referenceCode = "ref-001";

        // Act
        var row = TapsiQaRow.CreateSuccess(
            runId, sku, hsin, supplierName, supplierPriceToman, supplierPriceRial,
            crawledAt, targetOriginal, targetSpecial, targetStock, categoryKey,
            achievedMargin, referenceCode);

        // Assert
        Assert.Equal(runId, row.RunId);
        Assert.Equal(sku, row.Sku);
        Assert.Equal(hsin, row.Hsin);
        Assert.Equal(supplierName, row.SupplierName);
        Assert.Equal(supplierPriceToman, row.SupplierPriceToman);
        Assert.Equal(supplierPriceRial, row.SupplierPriceRial);
        Assert.Equal(crawledAt, row.CrawledAt);
        Assert.Equal(targetOriginal, row.TargetOriginalPriceRial);
        Assert.Equal(targetSpecial, row.TargetSpecialPriceRial);
        Assert.Equal(targetStock, row.TargetStock);
        Assert.Equal(categoryKey, row.CategoryKey);
        Assert.Equal(achievedMargin, row.AchievedMarginPercent);
        Assert.Equal(referenceCode, row.ReferenceCode);
        Assert.True(row.IsSuccess);
        Assert.Equal("Allowed", row.GuardVerdict);
    }

    [Fact]
    public void FormatCrawledAt_ReturnsCorrectFormat()
    {
        // Arrange
        var row = new TapsiQaRow
        {
            CrawledAt = new DateTime(2024, 1, 15, 14, 30, 45, DateTimeKind.Utc)
        };

        // Act
        var formatted = row.FormatCrawledAt();

        // Assert
        Assert.Equal("2024-01-15 14:30:45", formatted);
    }

    [Fact]
    public void FormatCrawledAt_NullDate_ReturnsEmptyString()
    {
        // Arrange
        var row = new TapsiQaRow { CrawledAt = null };

        // Act
        var formatted = row.FormatCrawledAt();

        // Assert
        Assert.Equal(string.Empty, formatted);
    }

    [Fact]
    public void FormatTimestampUtc_ReturnsCorrectFormat()
    {
        // Arrange
        var row = new TapsiQaRow
        {
            TimestampUtc = new DateTimeOffset(2024, 1, 15, 14, 30, 45, TimeSpan.Zero)
        };

        // Act
        var formatted = row.FormatTimestampUtc();

        // Assert
        Assert.Equal("2024-01-15 14:30:45", formatted);
    }

    [Fact]
    public void DefaultValues_AreCorrect()
    {
        // Arrange & Act
        var row = new TapsiQaRow();

        // Assert
        Assert.Equal(string.Empty, row.RunId);
        Assert.Equal(string.Empty, row.Sku);
        Assert.Null(row.Hsin);
        Assert.Null(row.SupplierName);
        Assert.Null(row.SupplierPriceToman);
        Assert.Equal(0m, row.SupplierPriceRial);
        Assert.Null(row.CrawledAt);
        Assert.Equal(0L, row.TargetOriginalPriceRial);
        Assert.Equal(0L, row.TargetSpecialPriceRial);
        Assert.Equal(0, row.TargetStock);
        Assert.Equal("Allowed", row.GuardVerdict);
        Assert.Null(row.GuardReason);
        Assert.Equal(0, row.DiffDetected);
        Assert.Null(row.RemoteOriginalPriceRial);
        Assert.Null(row.RemoteSpecialPriceRial);
        Assert.Null(row.RemoteStock);
        Assert.Null(row.ReferenceCode);
        Assert.Equal(string.Empty, row.ApiResult);
        Assert.Null(row.ApiMessage);
        Assert.Equal(0, row.RetryCount);
        Assert.Equal(0, row.TokenRefreshed);
        Assert.Null(row.CategoryKey);
        Assert.Null(row.AchievedMarginPercent);
        Assert.Equal(string.Empty, row.ErrorFlag);
        Assert.False(row.IsSuccess);
        Assert.Null(row.SkipReason);
    }
}
