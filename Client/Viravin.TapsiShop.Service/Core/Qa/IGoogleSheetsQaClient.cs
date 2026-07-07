using Google.Apis.Sheets.v4.Data;

namespace Viravin.TapsiShop.Service.Core.Qa;

/// <summary>
/// Abstraction for Google Sheets operations in TapsiShopQA mode.
/// Enables unit testing without actual Google API calls.
/// </summary>
public interface IGoogleSheetsQaClient
{
    /// <summary>
    /// Reads values from a range in the spreadsheet.
    /// </summary>
    Task<IList<IList<object>>?> ReadRangeAsync(string range, CancellationToken ct = default);

    /// <summary>
    /// Writes values to a range in the spreadsheet.
    /// </summary>
    Task WriteRangeAsync(string range, IList<IList<object>> values, CancellationToken ct = default);

    /// <summary>
    /// Batch updates multiple ranges in the spreadsheet.
    /// </summary>
    Task BatchUpdateAsync(IList<ValueRange> updates, CancellationToken ct = default);

    /// <summary>
    /// Gets the spreadsheet ID.
    /// </summary>
    string SpreadsheetId { get; }

    /// <summary>
    /// Gets the sheet name.
    /// </summary>
    string SheetName { get; }
}

/// <summary>
/// Real implementation using Google Sheets API.
/// </summary>
public sealed class GoogleSheetsQaClient : IGoogleSheetsQaClient, IDisposable
{
    private readonly Google.Apis.Sheets.v4.SheetsService _service;
    private bool _disposed;

    public string SpreadsheetId { get; }
    public string SheetName { get; }

    public GoogleSheetsQaClient(
        Google.Apis.Sheets.v4.SheetsService service,
        string spreadsheetId,
        string sheetName)
    {
        _service = service;
        SpreadsheetId = spreadsheetId;
        SheetName = sheetName;
    }

    public async Task<IList<IList<object>>?> ReadRangeAsync(string range, CancellationToken ct = default)
    {
        var request = _service.Spreadsheets.Values.Get(SpreadsheetId, range);
        var response = await request.ExecuteAsync(ct);
        return response.Values;
    }

    public async Task WriteRangeAsync(string range, IList<IList<object>> values, CancellationToken ct = default)
    {
        var valueRange = new ValueRange
        {
            Values = values
        };

        var request = _service.Spreadsheets.Values.Update(valueRange, SpreadsheetId, range);
        request.ValueInputOption = Google.Apis.Sheets.v4.SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
        await request.ExecuteAsync(ct);
    }

    public async Task BatchUpdateAsync(IList<ValueRange> updates, CancellationToken ct = default)
    {
        var batchRequest = new BatchUpdateValuesRequest
        {
            ValueInputOption = "USER_ENTERED",
            Data = updates
        };

        var request = _service.Spreadsheets.Values.BatchUpdate(batchRequest, SpreadsheetId);
        await request.ExecuteAsync(ct);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _service?.Dispose();
    }
}

/// <summary>
/// Mock implementation for unit testing.
/// </summary>
public sealed class MockGoogleSheetsQaClient : IGoogleSheetsQaClient
{
    private readonly Dictionary<string, IList<IList<object>>> _data = new();
    private readonly List<(string Range, IList<IList<object>> Values)> _writes = new();
    private readonly List<IList<ValueRange>> _batchUpdates = new();

    public string SpreadsheetId { get; set; } = "test-spreadsheet";
    public string SheetName { get; set; } = "TapsiShopQA";

    /// <summary>
    /// Sets up mock data for a range.
    /// </summary>
    public void SetupRange(string range, IList<IList<object>> values)
    {
        _data[range] = values;
    }

    /// <summary>
    /// Gets all captured write operations.
    /// </summary>
    public IReadOnlyList<(string Range, IList<IList<object>> Values)> CapturedWrites => _writes;

    /// <summary>
    /// Gets all captured batch updates.
    /// </summary>
    public IReadOnlyList<IList<ValueRange>> CapturedBatchUpdates => _batchUpdates;

    public Task<IList<IList<object>>?> ReadRangeAsync(string range, CancellationToken ct = default)
    {
        _data.TryGetValue(range, out var result);
        return Task.FromResult(result);
    }

    public Task WriteRangeAsync(string range, IList<IList<object>> values, CancellationToken ct = default)
    {
        _writes.Add((range, values));
        _data[range] = values;
        return Task.CompletedTask;
    }

    public Task BatchUpdateAsync(IList<ValueRange> updates, CancellationToken ct = default)
    {
        _batchUpdates.Add(updates);

        foreach (var update in updates)
        {
            if (update.Range != null && update.Values != null)
            {
                _data[update.Range] = update.Values;
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Clears all captured data.
    /// </summary>
    public void Reset()
    {
        _data.Clear();
        _writes.Clear();
        _batchUpdates.Clear();
    }
}
