using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using SnappshopLinkFiller.Config;
using SnappshopLinkFiller.Models;

namespace SnappshopLinkFiller.Services
{
    public class GoogleSheetService : IGoogleSheetService
    {
        private readonly AppSettings _settings;
        private readonly SheetsService _sheetsService;

        public GoogleSheetService(AppSettings settings)
        {
            _settings = settings;

            var credential = GoogleCredential
                .FromFile(_settings.GoogleServiceAccountJsonPath)
                .CreateScoped(SheetsService.Scope.Spreadsheets);

            _sheetsService = new SheetsService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = "SnappshopLinkFiller"
            });
        }

        public async Task<List<RowModel>> GetRowsNeedingSnappshopLinkAsync()
        {
            var result = new List<RowModel>();

            string range = $"{_settings.SheetName}!A2:L";
            var request = _sheetsService.Spreadsheets.Values.Get(_settings.SpreadsheetId, range);
            ValueRange response = await request.ExecuteAsync();
            IList<IList<object>>? values = response.Values;

            if (values == null || values.Count == 0)
            {
                return result;
            }

            int rowNumber = 2; // because we start from A2

            foreach (var row in values)
            {
                string? editLink = GetCellValue(row, 8);   // I column = 9-Snappshop Edit Link (zero-based 8)
                string? publicLink = GetCellValue(row, 9); // J column = 10-Snappshop Link (zero-based 9)

                bool hasEditLink = !string.IsNullOrWhiteSpace(editLink);
                bool hasPublicLink = !string.IsNullOrWhiteSpace(publicLink);

                if (hasEditLink && !hasPublicLink)
                {
                    result.Add(new RowModel
                    {
                        RowId = rowNumber.ToString(),
                        SnappshopEditLink = editLink,
                        SnappshopPublicLink = publicLink
                    });
                }

                rowNumber++;
            }

            return result;
        }

        public async Task UpdateSnappshopLinkAsync(string rowId, string productLink)
        {
            if (string.IsNullOrWhiteSpace(rowId))
            {
                throw new ArgumentException("RowId is required", nameof(rowId));
            }

            string range = $"{_settings.SheetName}!J{rowId}"; // J column = 10-Snappshop Link

            var valueRange = new ValueRange
            {
                Values = new List<IList<object>>
                {
                    new List<object> { productLink }
                }
            };

            var updateRequest = _sheetsService.Spreadsheets.Values.Update(valueRange, _settings.SpreadsheetId, range);
            updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.RAW;

            await updateRequest.ExecuteAsync();
        }

        public async Task<HashSet<string>> GetExistingSnappshopIdsAsync()
        {
            var result = new HashSet<string>(StringComparer.Ordinal);

            string range = $"{_settings.SheetName}!F2:F";
            var request = _sheetsService.Spreadsheets.Values.Get(_settings.SpreadsheetId, range);
            ValueRange response = await request.ExecuteAsync();
            IList<IList<object>>? values = response.Values;

            if (values == null || values.Count == 0)
            {
                return result;
            }

            foreach (var row in values)
            {
                if (row.Count == 0)
                {
                    continue;
                }

                var raw = row[0]?.ToString();
                if (string.IsNullOrWhiteSpace(raw))
                {
                    continue;
                }

                result.Add(raw.Trim());
            }

            return result;
        }

        public async Task<int> AppendRowsAsync(IReadOnlyList<NewSnappshopRow> rows)
        {
            if (rows == null || rows.Count == 0)
            {
                return 0;
            }

            var valueRange = new ValueRange
            {
                Values = rows.Select(row => (IList<object>)row.ToSheetRow()).ToList()
            };

            var range = $"{_settings.SheetName}!A:L";
            var appendRequest = _sheetsService.Spreadsheets.Values.Append(valueRange, _settings.SpreadsheetId, range);
            appendRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.AppendRequest.ValueInputOptionEnum.RAW;
            appendRequest.InsertDataOption = SpreadsheetsResource.ValuesResource.AppendRequest.InsertDataOptionEnum.INSERTROWS;

            var response = await appendRequest.ExecuteAsync();
            var updatedRows = response.Updates?.UpdatedRows;
            return updatedRows.HasValue ? (int)updatedRows.Value : rows.Count;
        }

        public async Task AppendRowsToSheetAsync(string sheetName, IList<IList<object>> rows)
        {
            if (string.IsNullOrWhiteSpace(sheetName))
            {
                throw new ArgumentException("Sheet name is required.", nameof(sheetName));
            }

            if (rows == null || rows.Count == 0)
            {
                return;
            }

            await EnsureSheetExistsAsync(sheetName);

            var valueRange = new ValueRange
            {
                Values = rows
            };

            var range = $"{sheetName}!A:Z";
            var appendRequest = _sheetsService.Spreadsheets.Values.Append(valueRange, _settings.SpreadsheetId, range);
            appendRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.AppendRequest.ValueInputOptionEnum.RAW;
            appendRequest.InsertDataOption = SpreadsheetsResource.ValuesResource.AppendRequest.InsertDataOptionEnum.INSERTROWS;

            await appendRequest.ExecuteAsync();
        }

        private static string? GetCellValue(IList<object> row, int index)
        {
            if (row.Count <= index)
            {
                return null;
            }

            var value = row[index]?.ToString();
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }

        private async Task EnsureSheetExistsAsync(string sheetName)
        {
            var spreadsheet = await _sheetsService.Spreadsheets.Get(_settings.SpreadsheetId).ExecuteAsync();
            var exists = spreadsheet.Sheets?.Any(sheet => string.Equals(sheet.Properties?.Title, sheetName, StringComparison.OrdinalIgnoreCase)) == true;
            if (exists)
            {
                return;
            }

            var addSheetRequest = new AddSheetRequest
            {
                Properties = new SheetProperties
                {
                    Title = sheetName
                }
            };

            var batchRequest = new BatchUpdateSpreadsheetRequest
            {
                Requests = new List<Request>
                {
                    new Request { AddSheet = addSheetRequest }
                }
            };

            await _sheetsService.Spreadsheets.BatchUpdate(batchRequest, _settings.SpreadsheetId).ExecuteAsync();
        }
    }
}
