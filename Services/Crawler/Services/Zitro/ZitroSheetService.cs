using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Crawler.Models.Zitro;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using Serilog;

namespace Crawler.Services.Zitro
{
    public class ZitroSheetService
    {
        private readonly SheetsService _sheetsService;
        private readonly ZitroSheetOptions _options;
        private readonly ILogger _logger = Log.ForContext<ZitroSheetService>();

        public ZitroSheetService(ZitroSheetOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));

            var credential = GoogleCredential
                .FromFile(_options.CredentialsPath)
                .CreateScoped(SheetsService.Scope.Spreadsheets);

            _sheetsService = new SheetsService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = "VWare Zitro Products"
            });
        }

        public async Task UpsertAsync(
            IReadOnlyCollection<ZitroProductRow> rows,
            CancellationToken cancellationToken = default,
            Func<ZitroProductRow, bool>? shouldAppendRow = null,
            IList<IList<object>>? existingSheetValues = null,
            IReadOnlyList<int>? existingRowIndexes = null)
        {
            if (rows == null || rows.Count == 0) throw new ArgumentNullException(nameof(rows));

            var first = rows.First();
            if (string.IsNullOrWhiteSpace(first.ZitroProductId))
            {
                throw new ArgumentException("Zitro Product Id is required for upsert.", nameof(rows));
            }

            if (rows.Any(r => !string.Equals(r.ZitroProductId, first.ZitroProductId, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ArgumentException("All rows must share the same Zitro Product Id for upsert.", nameof(rows));
            }

            var values = existingSheetValues ?? await GetSheetValuesAsync(cancellationToken);

            var productId = first.ZitroProductId!.Trim();
            var existingIndexes = existingRowIndexes != null
                ? existingRowIndexes.ToList()
                : FindRowIndexesByProductId(values, productId);

            var rowsList = rows.ToList();
            var updateCount = Math.Min(existingIndexes.Count, rowsList.Count);
            var appendPredicate = shouldAppendRow ?? (_ => true);

            for (var i = 0; i < updateCount; i++)
            {
                var row = rowsList[i];
                row.PreserveManualFields(values[existingIndexes[i]]);

                var sheetRow = _options.StartRowIndex + existingIndexes[i];
                await UpdateRowAsync(sheetRow, row, cancellationToken);
                _logger.Information("Updated Zitro product row. ProductId={ProductId}, SheetRow={SheetRow}", productId, sheetRow);
            }

            for (var i = updateCount; i < rowsList.Count; i++)
            {
                var row = rowsList[i];
                if (!appendPredicate(row))
                {
                    continue;
                }

                await AppendRowAsync(row, cancellationToken);
                _logger.Information("Appended new Zitro product row. ProductId={ProductId}", productId);
            }
        }

        public async Task<ZitroProductSheetSnapshot> GetProductSnapshotAsync(string productId, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(productId))
            {
                return new ZitroProductSheetSnapshot(new List<IList<object>>(), Array.Empty<int>(), false);
            }

            var values = await GetSheetValuesAsync(cancellationToken);
            var indexes = FindRowIndexesByProductId(values, productId);
            return new ZitroProductSheetSnapshot(values, indexes.AsReadOnly(), indexes.Count > 0);
        }

        private async Task UpdateRowAsync(int sheetRow, ZitroProductRow row, CancellationToken cancellationToken)
        {
            var valueRange = new ValueRange
            {
                Values = new List<IList<object>> { row.ToRowValues() }
            };

            var range = $"{_options.SheetName}!A{sheetRow}:AU{sheetRow}";
            var updateRequest = _sheetsService.Spreadsheets.Values.Update(valueRange, _options.SpreadsheetId, range);
            updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;
            await updateRequest.ExecuteAsync(cancellationToken);
        }

        private async Task AppendRowAsync(ZitroProductRow row, CancellationToken cancellationToken)
        {
            var valueRange = new ValueRange
            {
                Values = new List<IList<object>> { row.ToRowValues() }
            };

            var range = $"{_options.SheetName}!A:AU";
            var appendRequest = _sheetsService.Spreadsheets.Values.Append(valueRange, _options.SpreadsheetId, range);
            appendRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.AppendRequest.ValueInputOptionEnum.USERENTERED;
            await appendRequest.ExecuteAsync(cancellationToken);
        }

        private async Task<IList<IList<object>>> GetSheetValuesAsync(CancellationToken cancellationToken)
        {
            var range = $"{_options.SheetName}{_options.ColumnRange}";
            var request = _sheetsService.Spreadsheets.Values.Get(_options.SpreadsheetId, range);
            var response = await request.ExecuteAsync(cancellationToken);
            return response.Values ?? new List<IList<object>>();
        }

        private static List<int> FindRowIndexesByProductId(IList<IList<object>> rows, string productId)
        {
            var indexes = new List<int>();

            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row.Count > 1)
                {
                    var value = row[1]?.ToString();
                    if (!string.IsNullOrWhiteSpace(value) && string.Equals(value.Trim(), productId, StringComparison.OrdinalIgnoreCase))
                    {
                        indexes.Add(i);
                    }
                }
            }

            return indexes;
        }
    }
}
