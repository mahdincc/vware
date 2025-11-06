using Crawler.Core;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using Serilog;
using Viravin.Calculator.Base;
using Viravin.Calculator.Helper;
using Viravin.Calculator.Interfaces;
using static Google.Apis.Sheets.v4.SpreadsheetsResource.ValuesResource;

namespace Viravin.Calculator.Infrastructure
{
    public class GoogleSheet: BaseClass , IGoogleSheet
    {
        #region Fields and Variables
        private static readonly ILogger _logger = Log.ForContext<GoogleSheet>();
        private SheetsService _googleSheetsService;
        #endregion

        #region Constructor
        public GoogleSheet(GoogleSheetsHelper googleSheetsHelper)
        {
            _googleSheetsService = googleSheetsHelper.Service;
        }
        #endregion

        #region Methods
        public async Task<bool> CreateNewGoogleSheetAsync(string sheetTitle, string sheetSpreadId)
        {
            try
            {
                // Create a new sheet request
                var addSheetRequest = new AddSheetRequest
                {
                    Properties = new SheetProperties
                    {
                        Title = sheetTitle
                    }
                };

                var requestBody = new BatchUpdateSpreadsheetRequest
                {
                    Requests = new Request[] { new Request { AddSheet = addSheetRequest } }
                };

                var batchUpdateRequest = _googleSheetsService.Spreadsheets.BatchUpdate(requestBody, sheetSpreadId); //_settings.GoogleSheet.SpreadId
                await batchUpdateRequest.ExecuteAsync();

                return true;
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                return false;
            }
        }

        public async Task<List<List<object>>?> GetGoogleSheetDataAsync(string sheetTitle, string sheetRange, string sheetSpreadId)
        {
            DateTime StartDate = DateTime.Now;
            List<List<object>>? lists = null;

            Console.WriteLine();
            Console.Write($"Read data from ");
            Console.ForegroundColor = ConsoleColor.Blue; Console.Write("G");
            Console.ForegroundColor = ConsoleColor.Red; Console.Write("O");
            Console.ForegroundColor = ConsoleColor.Yellow; Console.Write("O");
            Console.ForegroundColor = ConsoleColor.Blue; Console.Write("G");
            Console.ForegroundColor = ConsoleColor.Green; Console.Write("L");
            Console.ForegroundColor = ConsoleColor.Red; Console.Write("E");
            Console.ForegroundColor = ConsoleColor.White;
            Console.ResetColor();
            Console.Write(" Sheets ...");
            Console.WriteLine();
            Console.WriteLine();

            var progress = new ProgressBar();
            try
            {
                //var range = $"{_settings.GoogleSheet.Name}{_settings.GoogleSheet.ColumnRange}";
                var range = $"{sheetTitle}{sheetRange}";
                var request = _googleSheetsService.Spreadsheets.Values.Get(sheetSpreadId, range); //_settings.GoogleSheet.SpreadId
                request.ValueRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.ValueRenderOptionEnum.UNFORMATTEDVALUE;
                request.DateTimeRenderOption = SpreadsheetsResource.ValuesResource.GetRequest.DateTimeRenderOptionEnum.FORMATTEDSTRING;
                request.MajorDimension = SpreadsheetsResource.ValuesResource.GetRequest.MajorDimensionEnum.DIMENSIONUNSPECIFIED;
                var response = await request.ExecuteAsync();
                IList<IList<object>> values = response.Values;

                if (values != null && values.Count > 0)
                {
                    // Find the maximum number of columns
                    int maxColumns = values.Max(row => row.Count);


                    int index = 0;
                    int totalTasks = maxColumns;

                    // Fill in missing cells
                    lists = values.Select(row =>
                    {
                        var filledRow = row.ToList();
                        while (filledRow.Count < maxColumns)
                        {
                            filledRow.Add(string.Empty);
                            progress.Report((double)((index * 100) / totalTasks) / 100);
                            index++;
                        }
                        return filledRow;
                    }).ToList();

                    //lists = filteredValues.Where(q => !string.IsNullOrEmpty(q[_settings.GoogleSheet.ColumnIndex.SnappShopId].ToString().Trim())).ToList();
                }
            }
            catch (Exception ex)
            {
                lists = null;
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
            }
            finally 
            {
                DateTime EndDate = DateTime.Now;
                var taskDuration = EndDate - StartDate;

                progress.Dispose();
                Console.WriteLine($"[########################################]  100%   (Duration: {taskDuration})");
            }

            return lists;
        }

        public async Task<bool> WriteGoogleSheetDataAsync(string sheetTitle, string sheetRange, string sheetSpreadId, IList<IList<object>> values)
        {
            try
            {
                //var range = $"{sheetTitle}{_settings.GoogleSheet.ColumnRange}";
                var range = $"{sheetTitle}{sheetRange}";
                var valueRange = new ValueRange
                {
                    Values = values
                };

                var appendRequest = _googleSheetsService.Spreadsheets.Values.Append(valueRange, sheetSpreadId, range); //_settings.GoogleSheet.SpreadId
                appendRequest.ValueInputOption = AppendRequest.ValueInputOptionEnum.USERENTERED;
                var response = await appendRequest.ExecuteAsync();
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                return false;
            }
            return true;
        }

        public async Task<bool> WriteBatchGoogleSheetDataAsync(string sheetTitle, string sheetRange, string sheetSpreadId, IList<IList<object>> values)
        {
            try
            {
                var range = $"{sheetTitle}{sheetRange}";
                var valueRange = new ValueRange
                {
                    Values = values
                };
                var updateRequest = _googleSheetsService.Spreadsheets.Values.Update(valueRange, sheetSpreadId, range);
                updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.RAW;
                var updateResponse = await updateRequest.ExecuteAsync();

            }
            catch (Exception ex)
            {
                var msg = ex.Message;
                if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                {
                    msg += $", Inner: {ex.InnerException.Message}";
                }
                _logger.Error($"{GetThis()}: {msg}");
                return false;
            }
            return true;
        }
        #endregion    
    }
}
