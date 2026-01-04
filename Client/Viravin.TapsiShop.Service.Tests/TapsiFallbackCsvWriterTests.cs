using Viravin.TapsiShop.Service.Core.Qa;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests;

/// <summary>
/// Unit tests for TapsiFallbackCsvWriter.
/// </summary>
public class TapsiFallbackCsvWriterTests : IDisposable
{
    private readonly string _testDir;

    public TapsiFallbackCsvWriterTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"CsvWriterTests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_testDir))
            {
                Directory.Delete(_testDir, true);
            }
        }
        catch { }
    }

    [Fact]
    public void WriteFallbackCsv_EmptyRows_ReturnsNull()
    {
        // Arrange
        var rows = new List<TapsiQaRow>();
        var runId = "test-run-123";

        // Act
        var result = TapsiFallbackCsvWriter.WriteFallbackCsv(rows, runId, _testDir);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public void WriteFallbackCsv_SingleRow_WritesCsvWithHeader()
    {
        // Arrange
        var rows = new List<TapsiQaRow>
        {
            TapsiQaRow.CreateSuccess(
                runId: "run-123",
                sku: "SKU-001",
                hsin: "HSIN-001",
                supplierName: "TestSupplier",
                supplierPriceToman: 100000m,
                supplierPriceRial: 1000000m,
                crawledAt: new DateTime(2024, 1, 15, 10, 0, 0),
                targetOriginalPrice: 1200000L,
                targetSpecialPrice: 1100000L,
                targetStock: 10,
                categoryKey: "mobile",
                achievedMargin: 7.5m,
                referenceCode: "run-123:SKU-001:update")
        };

        // Act
        var result = TapsiFallbackCsvWriter.WriteFallbackCsv(rows, "run-123", _testDir);

        // Assert
        Assert.NotNull(result);
        Assert.True(File.Exists(result));

        var content = File.ReadAllText(result);
        Assert.Contains("RunId", content); // Header
        Assert.Contains("SKU-001", content); // SKU
        Assert.Contains("TestSupplier", content); // Supplier
        Assert.Contains("run-123:SKU-001:update", content); // ReferenceCode
    }

    [Fact]
    public void WriteFallbackCsv_MultipleRows_WritesAllRows()
    {
        // Arrange
        var rows = new List<TapsiQaRow>
        {
            TapsiQaRow.CreateSuccess("run-1", "SKU-A", "HSIN-A", "Supplier1", 100m, 1000m,
                DateTime.UtcNow, 1200L, 1100L, 5, "cat1", 5.0m, "ref-A"),
            TapsiQaRow.CreateSuccess("run-1", "SKU-B", "HSIN-B", "Supplier2", 200m, 2000m,
                DateTime.UtcNow, 2400L, 2200L, 3, "cat2", 6.0m, "ref-B"),
            TapsiQaRow.CreateSuccess("run-1", "SKU-C", "HSIN-C", "Supplier3", 300m, 3000m,
                DateTime.UtcNow, 3600L, 3300L, 7, "cat3", 7.0m, "ref-C")
        };

        // Act
        var result = TapsiFallbackCsvWriter.WriteFallbackCsv(rows, "run-1", _testDir);

        // Assert
        Assert.NotNull(result);
        var lines = File.ReadAllLines(result);
        Assert.Equal(4, lines.Length); // 1 header + 3 data rows
        Assert.Contains("SKU-A", lines[1]);
        Assert.Contains("SKU-B", lines[2]);
        Assert.Contains("SKU-C", lines[3]);
    }

    [Fact]
    public void WriteFallbackCsv_ValueWithComma_EscapesCorrectly()
    {
        // Arrange
        var rows = new List<TapsiQaRow>
        {
            TapsiQaRow.CreateSuccess("run-1", "SKU,COMMA", "HSIN-1", "Supplier, Inc.", 100m, 1000m,
                DateTime.UtcNow, 1200L, 1100L, 5, "cat1", 5.0m, "ref-1")
        };

        // Act
        var result = TapsiFallbackCsvWriter.WriteFallbackCsv(rows, "run-1", _testDir);

        // Assert
        Assert.NotNull(result);
        var content = File.ReadAllText(result);
        // Values with commas should be quoted
        Assert.Contains("\"SKU,COMMA\"", content);
        Assert.Contains("\"Supplier, Inc.\"", content);
    }

    [Fact]
    public void WriteFallbackCsv_ValueWithQuote_EscapesCorrectly()
    {
        // Arrange
        var rows = new List<TapsiQaRow>
        {
            TapsiQaRow.CreateSuccess("run-1", "SKU\"QUOTE", "HSIN-1", "Supplier", 100m, 1000m,
                DateTime.UtcNow, 1200L, 1100L, 5, "cat1", 5.0m, "ref-1")
        };

        // Act
        var result = TapsiFallbackCsvWriter.WriteFallbackCsv(rows, "run-1", _testDir);

        // Assert
        Assert.NotNull(result);
        var content = File.ReadAllText(result);
        // Quotes should be doubled and value wrapped in quotes
        Assert.Contains("\"SKU\"\"QUOTE\"", content);
    }

    [Fact]
    public void WriteFallbackCsv_SkippedRow_WritesApiResultSkipped()
    {
        // Arrange
        var rows = new List<TapsiQaRow>
        {
            TapsiQaRow.CreateSkipped("run-1", "SKU-SKIP", "HSIN-1", "No supplier found", "NO_SUPPLIER")
        };

        // Act
        var result = TapsiFallbackCsvWriter.WriteFallbackCsv(rows, "run-1", _testDir);

        // Assert
        Assert.NotNull(result);
        var content = File.ReadAllText(result);
        Assert.Contains("Skipped", content);
        Assert.Contains("No supplier found", content);
        Assert.Contains("NO_SUPPLIER", content);
    }

    [Fact]
    public void WriteFallbackCsv_CreatesDirectoryIfNeeded()
    {
        // Arrange
        var nestedDir = Path.Combine(_testDir, "nested", "csv");
        var rows = new List<TapsiQaRow>
        {
            TapsiQaRow.CreateSuccess("run-1", "SKU-1", "HSIN-1", "Supplier", 100m, 1000m,
                DateTime.UtcNow, 1200L, 1100L, 5, "cat1", 5.0m, "ref-1")
        };

        // Act
        var result = TapsiFallbackCsvWriter.WriteFallbackCsv(rows, "run-1", nestedDir);

        // Assert
        Assert.NotNull(result);
        Assert.True(Directory.Exists(nestedDir));
        Assert.True(File.Exists(result));
    }

    [Fact]
    public void WriteFallbackCsv_FileNameContainsRunIdAndTimestamp()
    {
        // Arrange
        var rows = new List<TapsiQaRow>
        {
            TapsiQaRow.CreateSuccess("abcd1234efgh5678", "SKU-1", "HSIN-1", "Supplier", 100m, 1000m,
                DateTime.UtcNow, 1200L, 1100L, 5, "cat1", 5.0m, "ref-1")
        };

        // Act
        var result = TapsiFallbackCsvWriter.WriteFallbackCsv(rows, "abcd1234efgh5678", _testDir);

        // Assert
        Assert.NotNull(result);
        var fileName = Path.GetFileName(result);
        Assert.StartsWith("TapsiShopQA-", fileName);
        Assert.Contains("abcd1234", fileName); // First 8 chars of runId
        Assert.EndsWith(".csv", fileName);
    }

    [Fact]
    public void WriteFallbackCsv_HasUtf8BomForExcel()
    {
        // Arrange
        var rows = new List<TapsiQaRow>
        {
            TapsiQaRow.CreateSuccess("run-1", "SKU-1", "HSIN-1", "Supplier", 100m, 1000m,
                DateTime.UtcNow, 1200L, 1100L, 5, "cat1", 5.0m, "ref-1")
        };

        // Act
        var result = TapsiFallbackCsvWriter.WriteFallbackCsv(rows, "run-1", _testDir);

        // Assert
        Assert.NotNull(result);
        var bytes = File.ReadAllBytes(result);
        // UTF-8 BOM: EF BB BF
        Assert.True(bytes.Length >= 3);
        Assert.Equal(0xEF, bytes[0]);
        Assert.Equal(0xBB, bytes[1]);
        Assert.Equal(0xBF, bytes[2]);
    }

    [Fact]
    public void WriteFallbackCsv_ColumnOrder_MatchesGoogleSheetsSchema()
    {
        // Arrange
        var rows = new List<TapsiQaRow>
        {
            TapsiQaRow.CreateSuccess("run-1", "SKU-1", "HSIN-1", "Supplier", 100m, 1000m,
                DateTime.UtcNow, 1200L, 1100L, 5, "cat1", 5.0m, "ref-1")
        };

        // Act
        var result = TapsiFallbackCsvWriter.WriteFallbackCsv(rows, "run-1", _testDir);

        // Assert
        Assert.NotNull(result);
        var lines = File.ReadAllLines(result);
        var header = lines[0];
        var expectedColumns = new[]
        {
            "RunId", "TimestampUtc", "TimestampLocal", "SKU", "HSIN", "SupplierName",
            "SupplierPriceToman", "SupplierPriceRial", "CrawledAt", "TargetOriginalPrice",
            "TargetSpecialPrice", "TargetStock", "GuardVerdict", "GuardReason",
            "DiffDetected", "RemoteOriginalPrice", "RemoteSpecialPrice", "RemoteStock",
            "ReferenceCode", "ApiResult", "ApiMessage", "RetryCount", "TokenRefreshed",
            "CategoryKey", "AchievedMarginPercent", "ErrorFlag"
        };

        foreach (var col in expectedColumns)
        {
            Assert.Contains(col, header);
        }

        // Verify order by checking column positions
        for (int i = 1; i < expectedColumns.Length; i++)
        {
            Assert.True(
                header.IndexOf(expectedColumns[i - 1]) < header.IndexOf(expectedColumns[i]),
                $"Column {expectedColumns[i - 1]} should come before {expectedColumns[i]}");
        }
    }
}
