using Google.Apis.Sheets.v4;
using Microsoft.Extensions.Logging;
using static Google.Apis.Sheets.v4.SpreadsheetsResource.ValuesResource;

namespace VWare.Crawler.Service.Infrastructure
{
    public sealed class GoogleSheetClient
    {
        private readonly SheetsService _service;
        private readonly ILogger<GoogleSheetClient> _logger;

        public GoogleSheetClient(GoogleSheetsHelper helper, ILogger<GoogleSheetClient> logger)
        {
            _service = helper.Service;
            _logger = logger;
        }

        public async Task<List<List<object>>?> GetSheetDataAsync(string sheetTitle, string sheetRange, string spreadId)
        {
            var start = DateTime.UtcNow;
            try
            {
                var range = NormalizeRange(sheetTitle, sheetRange);
                var request = _service.Spreadsheets.Values.Get(spreadId, range);
                request.ValueRenderOption = GetRequest.ValueRenderOptionEnum.UNFORMATTEDVALUE;
                request.DateTimeRenderOption = GetRequest.DateTimeRenderOptionEnum.FORMATTEDSTRING;
                request.MajorDimension = GetRequest.MajorDimensionEnum.DIMENSIONUNSPECIFIED;

                var response = await request.ExecuteAsync();
                var values = response.Values;
                if (values == null || values.Count == 0)
                {
                    return new List<List<object>>();
                }

                var maxColumns = values.Max(row => row.Count);
                return values.Select(row =>
                {
                    var filled = row.ToList();
                    while (filled.Count < maxColumns)
                    {
                        filled.Add(string.Empty);
                    }
                    return filled;
                }).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to read Google Sheet {Sheet} from {SpreadId}.", sheetTitle, spreadId);
                return null;
            }
            finally
            {
                var duration = DateTime.UtcNow - start;
                _logger.LogInformation("Google Sheet read completed in {DurationMs} ms.", (int)duration.TotalMilliseconds);
            }
        }

        internal static string NormalizeRange(string sheetTitle, string sheetRange)
        {
            if (string.IsNullOrWhiteSpace(sheetRange))
            {
                return sheetTitle;
            }

            if (sheetRange.Contains('!'))
            {
                return sheetRange;
            }

            var trimmedRange = sheetRange.Trim();
            return $"{sheetTitle}!{trimmedRange}";
        }
    }
}
