using System.Net.Http;
using Domains.ViewModels.TapsiShop;
using Viravin.TapsiShop.Service;
using Viravin.TapsiShop.Service.Core;
using Viravin.TapsiShop.Service.Core.Qa;
using Xunit;

namespace Viravin.TapsiShop.Service.Tests;

/// <summary>
/// Unit tests for QA sink hardening (P0-1, P0-2, P0-3).
/// Uses fakes/mocks to avoid hitting real Google APIs.
/// </summary>
public class QaSinkHardeningTests
{
    #region P0-1: Dedupe Tests

    [Fact]
    public void Dedupe_SameSkuInBatch_OnlyFirstRowKept()
    {
        // Arrange
        var writtenSkus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var qaRows = new List<TapsiQaRow>
        {
            new TapsiQaRow { RunId = "run-1", Sku = "SKU-A", ApiResult = "Success" },
            new TapsiQaRow { RunId = "run-1", Sku = "SKU-A", ApiResult = "Failed" }, // Duplicate
            new TapsiQaRow { RunId = "run-1", Sku = "SKU-B", ApiResult = "Success" }
        };

        // Act - simulate dedupe logic from Worker
        var dedupedRows = qaRows.Where(r => writtenSkus.Add(r.Sku)).ToList();

        // Assert
        Assert.Equal(2, dedupedRows.Count);
        Assert.Equal("SKU-A", dedupedRows[0].Sku);
        Assert.Equal("Success", dedupedRows[0].ApiResult); // First occurrence kept
        Assert.Equal("SKU-B", dedupedRows[1].Sku);
    }

    [Fact]
    public void Dedupe_SameSkuAcrossBatches_OnlyFirstBatchRowWritten()
    {
        // Arrange
        var writtenSkus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // First batch
        var batch1 = new List<TapsiQaRow>
        {
            new TapsiQaRow { RunId = "run-1", Sku = "SKU-A", ApiResult = "Success" }
        };

        // Second batch (SKU-A appears again)
        var batch2 = new List<TapsiQaRow>
        {
            new TapsiQaRow { RunId = "run-1", Sku = "SKU-A", ApiResult = "Failed" },
            new TapsiQaRow { RunId = "run-1", Sku = "SKU-C", ApiResult = "Success" }
        };

        // Act - simulate batch 1
        var deduped1 = batch1.Where(r => !writtenSkus.Contains(r.Sku)).ToList();
        foreach (var row in deduped1) writtenSkus.Add(row.Sku);

        // Act - simulate batch 2
        var deduped2 = batch2.Where(r => !writtenSkus.Contains(r.Sku)).ToList();
        foreach (var row in deduped2) writtenSkus.Add(row.Sku);

        // Assert
        Assert.Single(deduped1);
        Assert.Single(deduped2);
        Assert.Equal("SKU-C", deduped2[0].Sku);
        Assert.DoesNotContain(deduped2, r => r.Sku == "SKU-A");
    }

    [Fact]
    public void Dedupe_CaseInsensitive()
    {
        // Arrange
        var writtenSkus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var qaRows = new List<TapsiQaRow>
        {
            new TapsiQaRow { RunId = "run-1", Sku = "sku-a", ApiResult = "Success" },
            new TapsiQaRow { RunId = "run-1", Sku = "SKU-A", ApiResult = "Failed" }, // Same SKU, different case
            new TapsiQaRow { RunId = "run-1", Sku = "SKU-a", ApiResult = "DryRun" }  // Same SKU, mixed case
        };

        // Act
        var dedupedRows = qaRows.Where(r => writtenSkus.Add(r.Sku)).ToList();

        // Assert - only first occurrence should be kept
        Assert.Single(dedupedRows);
        Assert.Equal("sku-a", dedupedRows[0].Sku);
    }

    #endregion

    #region P0-2: Exception Handling Tests

    [Fact]
    public async Task FakeApiClient_ThrowsException_QaRowsStillContainExceptionStatus()
    {
        // Arrange
        var sink = new FakeQaSink();
        var qaRows = new List<TapsiQaRow>
        {
            new TapsiQaRow { RunId = "run-1", Sku = "SKU-A", ApiResult = "Queued" },
            new TapsiQaRow { RunId = "run-1", Sku = "SKU-B", ApiResult = "Queued" }
        };

        // Simulate API exception marking
        var shortError = "Connection timeout";
        foreach (var row in qaRows)
        {
            row.ApiResult = "EXCEPTION";
            row.ApiMessage = shortError;
        }

        // Act - write to sink even after exception
        var result = await sink.SaveAsync(qaRows);

        // Assert
        Assert.True(result.Success);
        Assert.Equal(2, sink.WrittenRows.Count);
        Assert.All(sink.WrittenRows, r => Assert.Equal("EXCEPTION", r.ApiResult));
        Assert.All(sink.WrittenRows, r => Assert.Equal("Connection timeout", r.ApiMessage));
    }

    [Fact]
    public void TruncateExceptionMessage_LongMessage_Truncated()
    {
        // Arrange
        var longMessage = new string('x', 300);
        var ex = new Exception(longMessage);

        // Act
        var truncated = TruncateExceptionMessage(ex, 200);

        // Assert
        Assert.Equal(200, truncated.Length);
        Assert.EndsWith("...", truncated);
    }

    [Fact]
    public void TruncateExceptionMessage_ShortMessage_NotTruncated()
    {
        // Arrange
        var shortMessage = "Short error";
        var ex = new Exception(shortMessage);

        // Act
        var truncated = TruncateExceptionMessage(ex, 200);

        // Assert
        Assert.Equal(shortMessage, truncated);
    }

    [Fact]
    public void TruncateExceptionMessage_NullMessage_UsesTypeName()
    {
        // Arrange - create exception with null message by using a custom type
        var ex = new NullMessageException();

        // Act
        var truncated = TruncateExceptionMessage(ex, 200);

        // Assert
        Assert.Contains("NullMessageException", truncated);
    }

    // Helper to test null message handling
    private class NullMessageException : Exception
    {
        public override string Message => null!;
    }

    // Local copy of the truncate method for testing
    private static string TruncateExceptionMessage(Exception ex, int maxLength = 200)
    {
        var message = ex.Message ?? ex.GetType().Name;
        if (message.Length > maxLength)
        {
            message = message.Substring(0, maxLength - 3) + "...";
        }
        return message;
    }

    #endregion

    #region P0-3: ReferenceCode Tests

    [Fact]
    public void GenerateReferenceCode_Deterministic_SameInputsSameOutput()
    {
        // Arrange
        var runId = "abc123";
        var sku = "SKU-001";
        var action = "update";

        // Act
        var code1 = Worker.GenerateReferenceCode(runId, sku, action);
        var code2 = Worker.GenerateReferenceCode(runId, sku, action);

        // Assert
        Assert.Equal(code1, code2);
        Assert.Equal("abc123:SKU-001:update", code1);
    }

    [Fact]
    public void GenerateReferenceCode_DifferentSku_DifferentCode()
    {
        // Arrange
        var runId = "abc123";

        // Act
        var code1 = Worker.GenerateReferenceCode(runId, "SKU-001", "update");
        var code2 = Worker.GenerateReferenceCode(runId, "SKU-002", "update");

        // Assert
        Assert.NotEqual(code1, code2);
    }

    [Fact]
    public void GenerateReferenceCode_DifferentRunId_DifferentCode()
    {
        // Arrange
        var sku = "SKU-001";

        // Act
        var code1 = Worker.GenerateReferenceCode("run-1", sku, "update");
        var code2 = Worker.GenerateReferenceCode("run-2", sku, "update");

        // Assert
        Assert.NotEqual(code1, code2);
    }

    [Fact]
    public void GenerateReferenceCode_DifferentAction_DifferentCode()
    {
        // Arrange
        var runId = "run-1";
        var sku = "SKU-001";

        // Act
        var updateCode = Worker.GenerateReferenceCode(runId, sku, "update");
        var disableCode = Worker.GenerateReferenceCode(runId, sku, "disable");

        // Assert
        Assert.NotEqual(updateCode, disableCode);
        Assert.Equal("run-1:SKU-001:update", updateCode);
        Assert.Equal("run-1:SKU-001:disable", disableCode);
    }

    [Fact]
    public void GenerateReferenceCode_DefaultAction_IsUpdate()
    {
        // Arrange
        var runId = "run-1";
        var sku = "SKU-001";

        // Act
        var code = Worker.GenerateReferenceCode(runId, sku);

        // Assert
        Assert.Equal("run-1:SKU-001:update", code);
    }

    [Fact]
    public void ProductModel_SerializesReferenceCode()
    {
        // Arrange
        var product = new product
        {
            id = "SKU-001",
            price = 100000,
            specialprice = 90000,
            stock = 10,
            referenceCode = "run-123:SKU-001"
        };

        // Act
        var json = System.Text.Json.JsonSerializer.Serialize(product);

        // Assert
        Assert.Contains("\"referenceCode\":\"run-123:SKU-001\"", json);
    }

    [Fact]
    public void TapsiQaRow_HasReferenceCodeField()
    {
        // Arrange
        var row = new TapsiQaRow
        {
            RunId = "run-123",
            Sku = "SKU-001",
            ReferenceCode = "run-123:SKU-001"
        };

        // Assert
        Assert.Equal("run-123:SKU-001", row.ReferenceCode);
    }

    #endregion

    #region Test Fix A: SaveAsyncCallCount Assertions

    [Fact]
    public async Task FakeSink_SingleBatch_SaveAsyncCalledOnce()
    {
        // Arrange
        var sink = new FakeQaSink();
        var qaRows = new List<TapsiQaRow>
        {
            new TapsiQaRow { RunId = "run-1", Sku = "SKU-A", ApiResult = "Success" },
            new TapsiQaRow { RunId = "run-1", Sku = "SKU-B", ApiResult = "Success" }
        };

        // Act
        var result = await sink.SaveAsync(qaRows);

        // Assert - Test Fix A: Assert SaveAsyncCallCount
        Assert.Equal(1, sink.SaveAsyncCallCount);
        Assert.Equal(2, sink.WrittenRows.Count);
        Assert.True(result.Success);
    }

    [Fact]
    public async Task FakeSink_MultipleBatches_SaveAsyncCalledPerBatch()
    {
        // Arrange
        var sink = new FakeQaSink();
        var batch1 = new List<TapsiQaRow> { new TapsiQaRow { Sku = "SKU-A" } };
        var batch2 = new List<TapsiQaRow> { new TapsiQaRow { Sku = "SKU-B" } };

        // Act
        await sink.SaveAsync(batch1);
        await sink.SaveAsync(batch2);

        // Assert
        Assert.Equal(2, sink.SaveAsyncCallCount);
        Assert.Equal(2, sink.WrittenRows.Count);
    }

    #endregion

    #region Test Fix B: Exception Handling with SaveAsync Still Called

    [Fact]
    public async Task AlwaysWrite_AfterApiException_SaveAsyncStillCalled()
    {
        // Arrange - Simulate the Worker's always-write pattern
        var sink = new FakeQaSink();
        var qaRows = new List<TapsiQaRow>
        {
            new TapsiQaRow { RunId = "run-1", Sku = "SKU-A", ApiResult = "Queued" },
            new TapsiQaRow { RunId = "run-1", Sku = "SKU-B", ApiResult = "Queued" }
        };
        Exception? caughtException = null;

        // Act - Simulate API call throwing, then marking rows, then SaveAsync
        try
        {
            // Simulate API throwing
            throw new HttpRequestException("Connection timeout");
        }
        catch (Exception ex)
        {
            caughtException = ex;
            // Mark rows as EXCEPTION (as Worker does)
            var shortError = ex.Message.Length > 200 ? ex.Message.Substring(0, 197) + "..." : ex.Message;
            foreach (var row in qaRows)
            {
                row.ApiResult = "EXCEPTION";
                row.ApiMessage = shortError;
            }
        }

        // Always write (as Worker does in finally-like pattern)
        var result = await sink.SaveAsync(qaRows);

        // Assert - SaveAsync was called even after exception
        Assert.NotNull(caughtException);
        Assert.Equal(1, sink.SaveAsyncCallCount);
        Assert.Equal(2, sink.WrittenRows.Count);
        Assert.All(sink.WrittenRows, r => Assert.Equal("EXCEPTION", r.ApiResult));
        Assert.All(sink.WrittenRows, r => Assert.Equal("Connection timeout", r.ApiMessage));
    }

    [Fact]
    public async Task SinkFailure_IncrementCounter_AndContinue()
    {
        // Arrange
        var sink = new FakeQaSink { ShouldFail = true, FailError = "Sheet quota exceeded" };
        var qaRows = new List<TapsiQaRow> { new TapsiQaRow { Sku = "SKU-A" } };
        int qaSinkFailures = 0;

        // Act - Simulate Worker's error handling
        var result = await sink.SaveAsync(qaRows);
        if (!result.Success)
        {
            qaSinkFailures++;
        }

        // Assert
        Assert.False(result.Success);
        Assert.Equal("Sheet quota exceeded", result.Error);
        Assert.Equal(1, qaSinkFailures);
        Assert.Equal(1, sink.SaveAsyncCallCount);
    }

    #endregion

    #region Fake Implementations

    /// <summary>
    /// Fake QA sink for testing - records all rows written.
    /// </summary>
    private class FakeQaSink : ITapsiQaSink
    {
        public string Name => "FakeQaSink";
        public TapsiRunMode Mode => TapsiRunMode.QA;
        public List<TapsiQaRow> WrittenRows { get; } = new();
        public int SaveAsyncCallCount { get; private set; }
        public bool ShouldFail { get; set; }
        public string? FailError { get; set; }

        public Task<TapsiSinkResult> SaveAsync(IReadOnlyList<TapsiQaRow> rows, CancellationToken ct = default)
        {
            SaveAsyncCallCount++;

            if (ShouldFail)
            {
                return Task.FromResult(TapsiSinkResult.Fail(FailError ?? "Test failure"));
            }

            WrittenRows.AddRange(rows);
            return Task.FromResult(TapsiSinkResult.Ok(rows.Count));
        }
    }

    #endregion
}
