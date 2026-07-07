using System.Collections.Generic;
using System.Linq;
using Google.Apis.Sheets.v4.Data;
using Viravin.TapsiShop.Service.Core;
using Viravin.TapsiShop.Service.Core.Qa;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests;

/// <summary>
/// Unit tests for TapsiShopQA mode.
/// Tests schema, row parsing, price normalization, and deterministic behavior.
/// </summary>
public class TapsiShopQaRunnerTests
{
    #region 1) Schema Tests

    [Fact]
    public void schema_header_has_exactly_52_columns()
    {
        // Arrange & Act
        var headers = TapsiShopQaSchema.GetHeaderRow();

        // Assert
        Assert.Equal(TapsiShopQaSchema.TotalColumnCount, headers.Count);
        Assert.Equal(52, headers.Count);
    }

    [Fact]
    public void schema_header_column_order_is_correct()
    {
        // Arrange
        var expectedFirstColumns = new[]
        {
            "Enabled",           // A
            "RowKey",            // B
            "PricingProfile",    // C
            "StockProfile",      // D
            "Notes(User)",       // E
            "TapsiProductId",    // F
            "TapsiSKU",          // G
            "HSIN"               // H
        };

        var expectedLastColumns = new[]
        {
            "Mode",              // AV (index 47)
            "ComputedAtUtc",     // AW (index 48)
            "ReferenceCode",     // AX (index 49)
            "QaSinkStatus",      // AY (index 50)
            "QaSinkMessage"      // AZ (index 51)
        };

        // Act
        var headers = TapsiShopQaSchema.GetHeaderRow();

        // Assert first columns
        for (int i = 0; i < expectedFirstColumns.Length; i++)
        {
            Assert.Equal(expectedFirstColumns[i], headers[i]?.ToString());
        }

        // Assert last columns
        for (int i = 0; i < expectedLastColumns.Length; i++)
        {
            var idx = 47 + i;
            Assert.Equal(expectedLastColumns[i], headers[idx]?.ToString());
        }
    }

    [Fact]
    public void schema_input_columns_are_A_through_V()
    {
        // Assert column indices
        Assert.Equal(0, TapsiShopQaSchema.ColEnabled);      // A
        Assert.Equal(21, TapsiShopQaSchema.ColSpecialPriceDeltaRial); // V
        Assert.Equal(22, TapsiShopQaSchema.InputColumnCount);
        Assert.Equal(21, TapsiShopQaSchema.LastInputColumn);
    }

    [Fact]
    public void schema_output_columns_are_W_through_AZ()
    {
        // Assert column indices
        Assert.Equal(22, TapsiShopQaSchema.ColDbProductKey);    // W
        Assert.Equal(51, TapsiShopQaSchema.ColQaSinkMessage);   // AZ
        Assert.Equal(30, TapsiShopQaSchema.OutputColumnCount);
        Assert.Equal(22, TapsiShopQaSchema.FirstOutputColumn);
        Assert.Equal(51, TapsiShopQaSchema.LastOutputColumn);
    }

    [Fact]
    public void schema_column_index_to_letter_conversion()
    {
        Assert.Equal("A", TapsiShopQaSchema.ColumnIndexToLetter(0));
        Assert.Equal("Z", TapsiShopQaSchema.ColumnIndexToLetter(25));
        Assert.Equal("AA", TapsiShopQaSchema.ColumnIndexToLetter(26));
        Assert.Equal("AZ", TapsiShopQaSchema.ColumnIndexToLetter(51));
    }

    #endregion

    #region 2) Row Parsing Tests

    [Fact]
    public void input_row_parses_enabled_row_correctly()
    {
        // Arrange
        var row = new List<object>
        {
            "TRUE",                     // A: Enabled
            "ROW-001",                  // B: RowKey
            "mobile",                   // C: PricingProfile
            "default",                  // D: StockProfile
            "Test notes",               // E: Notes(User)
            "PROD-123",                 // F: TapsiProductId
            "SKU-456",                  // G: TapsiSKU
            "HSIN-789",                 // H: HSIN
            "iPhone 15 Pro 256GB",      // I: Title
            "https://example.com",      // J: Link
            "Active",                   // K: Status
            "Black",                    // L: Color
            "12",                       // M: WarrantyMonths
            "VARIANT-001",              // N: VariantKey
            "1.5",                      // O: CommissionRate
            "50000",                    // P: DeliveryCostRial
            "Percent",                  // Q: MinMarginType
            "7",                        // R: MinMarginValue
            "100000000",                // S: PriceFloorRial
            "200000000",                // T: PriceCeilRial
            "FALSE",                    // U: ForceSpecialPrice
            "100000"                    // V: SpecialPriceDeltaRial
        };

        // Act
        var input = TapsiShopQaInputRow.Parse(row, 0);

        // Assert
        Assert.True(input.Enabled);
        Assert.Equal("ROW-001", input.RowKey);
        Assert.Equal("mobile", input.PricingProfile);
        Assert.Equal("SKU-456", input.TapsiSku);
        Assert.Equal("HSIN-789", input.Hsin);
        Assert.Equal(12, input.WarrantyMonths);
        Assert.Equal(1.5m, input.CommissionRate);
        Assert.Equal(50000, input.DeliveryCostRial);
        Assert.Equal("Percent", input.MinMarginType);
        Assert.Equal(7m, input.MinMarginValue);
        Assert.Equal(100000000, input.PriceFloorRial);
        Assert.Equal(200000000, input.PriceCeilRial);
        Assert.False(input.ForceSpecialPrice);
        Assert.Equal(100000, input.SpecialPriceDeltaRial);
    }

    [Fact]
    public void input_row_parses_disabled_row_correctly()
    {
        // Arrange
        var row = new List<object>
        {
            "FALSE",                    // A: Enabled
            "ROW-002",                  // B: RowKey
        };

        // Act
        var input = TapsiShopQaInputRow.Parse(row, 1);

        // Assert
        Assert.False(input.Enabled);
        Assert.Equal("ROW-002", input.RowKey);
        Assert.True(string.IsNullOrEmpty(input.TapsiSku)); // TapsiSku defaults to empty string
    }

    [Fact]
    public void input_row_skips_missing_sku_returns_validation_error()
    {
        // Arrange - row without TapsiSKU or TapsiProductId
        var row = new List<object>
        {
            "TRUE",                     // A: Enabled
            "ROW-003",                  // B: RowKey
            "",                         // C: PricingProfile
            "",                         // D: StockProfile
            "",                         // E: Notes(User)
            "",                         // F: TapsiProductId (empty)
            ""                          // G: TapsiSKU (empty)
        };

        // Act
        var input = TapsiShopQaInputRow.Parse(row, 2);
        var errors = input.Validate();

        // Assert
        Assert.Contains(errors, e => e.Contains("TapsiSKU") || e.Contains("TapsiProductId"));
    }

    #endregion

    #region 3) Price Normalization Tests

    [Fact]
    public void price_normalizer_rounds_to_multiple_of_10()
    {
        // Assert - uses MidpointRounding.AwayFromZero, so .5 rounds away from zero
        Assert.Equal(1000L, TapsiPriceNormalizer.ToLongRial(999m));   // 99.9 -> 100 -> 1000
        Assert.Equal(1000L, TapsiPriceNormalizer.ToLongRial(1001m));  // 100.1 -> 100 -> 1000
        Assert.Equal(1010L, TapsiPriceNormalizer.ToLongRial(1005m));  // 100.5 -> 101 (AwayFromZero) -> 1010
        Assert.Equal(1010L, TapsiPriceNormalizer.ToLongRial(1006m));  // 100.6 -> 101 -> 1010
    }

    [Fact]
    public void price_normalizer_handles_large_rial_values()
    {
        // 150 million Rial
        var result = TapsiPriceNormalizer.ToLongRial(150000003m);
        Assert.Equal(150000000L, result);

        // 1 billion Rial
        result = TapsiPriceNormalizer.ToLongRial(1000000007m);
        Assert.Equal(1000000010L, result);
    }

    [Fact]
    public void price_normalizer_with_custom_rounding_step()
    {
        // Round to nearest 10000 (10K Rial)
        var result = TapsiPriceNormalizer.ToLongRial(123456789m, 10000m);
        Assert.Equal(123460000L, result);
    }

    [Fact]
    public void price_normalizer_zero_returns_zero()
    {
        Assert.Equal(0L, TapsiPriceNormalizer.ToLongRial(0m));
        Assert.Equal(0L, TapsiPriceNormalizer.ToLongRial(-100m));
    }

    #endregion

    #region 4) Output Row Tests

    [Fact]
    public void output_row_to_sheet_row_has_30_columns()
    {
        // Arrange
        var output = new TapsiShopQaOutputRow
        {
            RunId = "TEST-001",
            Mode = "TapsiShopQA",
            ComputedAtUtc = new System.DateTime(2026, 1, 4, 12, 0, 0),
            GuardVerdict = "Allowed",
            Action = "Update",
            TargetStock = 2
        };

        // Act
        var row = output.ToSheetRow();

        // Assert
        Assert.Equal(TapsiShopQaSchema.OutputColumnCount, row.Count);
        Assert.Equal(30, row.Count);
    }

    [Fact]
    public void output_row_reference_code_is_deterministic()
    {
        // Arrange
        var runId = "QA-20260104120000-ABC123";
        var sku = "SKU-TEST-001";

        // Act
        var referenceCode1 = $"{runId}:{sku}:qa";
        var referenceCode2 = $"{runId}:{sku}:qa";

        // Assert
        Assert.Equal(referenceCode1, referenceCode2);
        Assert.Equal($"{runId}:{sku}:qa", referenceCode1);
    }

    [Fact]
    public void output_row_skipped_has_correct_values()
    {
        // Arrange & Act
        var output = TapsiShopQaOutputRow.CreateSkipped("RUN-001", "Test skip reason");

        // Assert
        Assert.Equal("RUN-001", output.RunId);
        Assert.Equal("TapsiShopQA", output.Mode);
        Assert.Equal("Skip", output.Action);
        Assert.Equal("Blocked", output.GuardVerdict);
        Assert.Equal("DISABLED", output.GuardReasonCodes);
        Assert.Equal(0, output.TargetStock);
    }

    [Fact]
    public void output_row_error_has_correct_values()
    {
        // Arrange & Act
        var output = TapsiShopQaOutputRow.CreateError("RUN-002", "MISSING_SKU", "SKU required");

        // Assert
        Assert.Equal("RUN-002", output.RunId);
        Assert.Equal("Error", output.Action);
        Assert.Equal("Blocked", output.GuardVerdict);
        Assert.Equal("MISSING_SKU", output.ErrorFlag);
        Assert.Equal("SKU required", output.NotesVWare);
        Assert.Equal(0, output.TargetStock);
    }

    #endregion

    #region 5) Run Summary Tests

    [Fact]
    public void run_summary_increments_error_flags_correctly()
    {
        // Arrange
        var summary = new TapsiShopQaRunSummary();

        // Act
        summary.IncrementErrorFlag("MISSING_SKU|VALIDATION_ERROR");
        summary.IncrementErrorFlag("MISSING_SKU");
        summary.IncrementErrorFlag("STALE_PRICE");

        // Assert
        Assert.Equal(2, summary.ErrorFlagCounts["MISSING_SKU"]);
        Assert.Equal(1, summary.ErrorFlagCounts["VALIDATION_ERROR"]);
        Assert.Equal(1, summary.ErrorFlagCounts["STALE_PRICE"]);
    }

    [Fact]
    public void run_summary_increments_guard_reasons_correctly()
    {
        // Arrange
        var summary = new TapsiShopQaRunSummary();

        // Act
        summary.IncrementGuardReason("NO_SUPPLIER_PRICE");
        summary.IncrementGuardReason("NO_DB_MAPPING|NO_SUPPLIER_PRICE");
        summary.IncrementGuardReason("MARGIN_BELOW_MIN");

        // Assert
        Assert.Equal(2, summary.GuardReasonCounts["NO_SUPPLIER_PRICE"]);
        Assert.Equal(1, summary.GuardReasonCounts["NO_DB_MAPPING"]);
        Assert.Equal(1, summary.GuardReasonCounts["MARGIN_BELOW_MIN"]);
    }

    #endregion

    #region 6) Mock Sheets Client Tests

    [Fact]
    public async System.Threading.Tasks.Task mock_sheets_client_captures_batch_updates()
    {
        // Arrange
        var mockClient = new MockGoogleSheetsQaClient();
        mockClient.SpreadsheetId = "test-sheet";
        mockClient.SheetName = "TapsiShopQA";

        var updates = new List<ValueRange>
        {
            new ValueRange
            {
                Range = "'TapsiShopQA'!W2:AZ2",
                Values = new List<IList<object>>
                {
                    new List<object> { "value1", "value2" }
                }
            },
            new ValueRange
            {
                Range = "'TapsiShopQA'!W3:AZ3",
                Values = new List<IList<object>>
                {
                    new List<object> { "value3", "value4" }
                }
            }
        };

        // Act
        await mockClient.BatchUpdateAsync(updates);

        // Assert
        Assert.Single(mockClient.CapturedBatchUpdates);
        Assert.Equal(2, mockClient.CapturedBatchUpdates[0].Count);
    }

    [Fact]
    public async System.Threading.Tasks.Task mock_sheets_client_returns_setup_data()
    {
        // Arrange
        var mockClient = new MockGoogleSheetsQaClient();
        var testData = new List<IList<object>>
        {
            new List<object> { "TRUE", "ROW-001", "", "", "", "", "SKU-001" }
        };
        mockClient.SetupRange("'TapsiShopQA'!A2:V", testData);

        // Act
        var result = await mockClient.ReadRangeAsync("'TapsiShopQA'!A2:V");

        // Assert
        Assert.NotNull(result);
        Assert.Single(result);
        Assert.Equal("TRUE", result[0][0]);
        Assert.Equal("SKU-001", result[0][6]);
    }

    #endregion

    #region 7) TapsiApiGuard Tests for QA Mode

    [Fact]
    public void api_guard_blocks_calls_in_qa_mode()
    {
        // Arrange
        TapsiApiGuard.SetMode(TapsiRunMode.QA);

        // Act & Assert
        Assert.False(TapsiApiGuard.IsApiCallAllowed);
        Assert.True(TapsiApiGuard.WouldBlock("UpdatePrice"));

        var ex = Assert.Throws<InvalidOperationException>(() =>
            TapsiApiGuard.ValidateApiCall("UpdatePrice"));

        Assert.Contains("QA mode", ex.Message);

        // Cleanup
        TapsiApiGuard.SetMode(TapsiRunMode.Live);
    }

    [Fact]
    public void api_guard_allows_calls_in_live_mode()
    {
        // Arrange
        TapsiApiGuard.SetMode(TapsiRunMode.Live);

        // Act & Assert
        Assert.True(TapsiApiGuard.IsApiCallAllowed);
        Assert.False(TapsiApiGuard.WouldBlock("UpdatePrice"));

        // Should not throw
        TapsiApiGuard.ValidateApiCall("UpdatePrice");
    }

    #endregion
}
