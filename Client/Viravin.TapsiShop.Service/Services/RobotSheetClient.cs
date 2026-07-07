using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Viravin.TapsiShop.Service.Helper;
using Viravin.TapsiShop.Service.Options;
using Viravin.TapsiShop.Service.Services.Interfaces;

namespace Viravin.TapsiShop.Service.Services
{
    public class RobotSheetClient : IRobotSheetClient
    {
        private readonly SheetsService _sheetsService;
        private readonly RobotSheetSyncOptions _options;
        private readonly ILogger<RobotSheetClient> _logger;

        public RobotSheetClient(GoogleSheetsHelper helper, IOptions<RobotSheetSyncOptions> options, ILogger<RobotSheetClient> logger)
        {
            _sheetsService = helper?.Service ?? throw new ArgumentNullException(nameof(helper));
            _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<IList<IList<object>>> GetRowsAsync(string range, CancellationToken cancellationToken = default)
        {
            var request = _sheetsService.Spreadsheets.Values.Get(_options.SpreadsheetId, range);
            var response = await request.ExecuteAsync(cancellationToken);
            return response.Values ?? new List<IList<object>>();
        }

        public async Task UpdateCellsAsync(string spreadsheetId, IEnumerable<ValueRange> ranges, string valueInputOption = "RAW", CancellationToken cancellationToken = default)
        {
            var data = new List<ValueRange>(ranges);
            if (data.Count == 0)
            {
                _logger.LogInformation("No sheet updates to send.");
                return;
            }

            var batchUpdate = new BatchUpdateValuesRequest
            {
                Data = data,
                ValueInputOption = valueInputOption
            };

            var request = _sheetsService.Spreadsheets.Values.BatchUpdate(batchUpdate, spreadsheetId);
            await request.ExecuteAsync(cancellationToken);
            _logger.LogInformation("Sent {Count} range updates to spreadsheet {SpreadsheetId}.", data.Count, spreadsheetId);
        }
    }
}
