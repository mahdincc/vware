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

            string range = $"{_settings.SheetName}!A2:M";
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
                string? editLink = GetCellValue(row, 11);   // L column (12th, zero-based 11)
                string? publicLink = GetCellValue(row, 12); // M column (13th, zero-based 12)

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

            string range = $"{_settings.SheetName}!M{rowId}";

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

        private static string? GetCellValue(IList<object> row, int index)
        {
            if (row.Count <= index)
            {
                return null;
            }

            var value = row[index]?.ToString();
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
    }
}
