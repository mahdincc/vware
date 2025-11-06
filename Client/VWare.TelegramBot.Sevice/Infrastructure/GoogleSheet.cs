using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using static Google.Apis.Sheets.v4.SpreadsheetsResource.ValuesResource;
using VWare.TelegramBot.Service.Base;
using VWare.TelegramBot.Service.Interfaces;
using Serilog;
using VWare.TelegramBot.Service.Helper;
using System;

namespace VWare.TelegramBot.Service.Infrastructure;

public class GoogleSheet : BaseClass, IGoogleSheet
{
    #region Fields and Variables
    private static readonly Serilog.ILogger _logger = Log.ForContext<GoogleSheet>();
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

        try
        {
            //var range = $"{_settings.GoogleSheet.Name}{_settings.GoogleSheet.ColumnRange}";
            var range = $"{sheetTitle}{sheetRange}";
            var request = _googleSheetsService.Spreadsheets.Values.Get(sheetSpreadId, range); //_settings.GoogleSheet.SpreadId
            request.ValueRenderOption = GetRequest.ValueRenderOptionEnum.UNFORMATTEDVALUE;
            request.DateTimeRenderOption = GetRequest.DateTimeRenderOptionEnum.FORMATTEDSTRING;
            request.MajorDimension = GetRequest.MajorDimensionEnum.DIMENSIONUNSPECIFIED;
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
            _logger.Error($"{GetThis()}: {GetAllErrorMessages(ex)}");
        }
        finally
        {
            DateTime EndDate = DateTime.Now;
            var taskDuration = EndDate - StartDate;
            _logger.Warning($"Reading Data from GoogleSheet (Duration: {taskDuration})");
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
            _logger.Error($"{GetThis()}: {GetAllErrorMessages(ex)}");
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
            updateRequest.ValueInputOption = UpdateRequest.ValueInputOptionEnum.RAW;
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

    public async Task<string> ReadCellAsync(string sheetTitle, string sheetRange, string sheetSpreadId)
    {
        try
        {
            var range = $"{sheetTitle}{sheetRange}";
            var request = _googleSheetsService.Spreadsheets.Values.Get(sheetSpreadId, range);
            var response = await request.ExecuteAsync();
            return (response.Values != null && response.Values.Count > 0) ?
                    response!.Values[0][0]!.ToString()! :
                    string.Empty;
        }
        catch (Exception ex)
        {
            _logger.Error($"{GetThis()}: {GetAllErrorMessages(ex)}");
        }
        return string.Empty;
    }

    public async Task<bool> UpdateCellAsync(string newValue, string sheetTitle, string sheetRange, string sheetSpreadId)
    {
        bool result = false;
        try
        {
            var range = $"{sheetTitle}{sheetRange}";
            var valueRange = new ValueRange { Values = new[] { new[] { newValue.ToUpper() } } };
            var updateRequest = _googleSheetsService.Spreadsheets.Values.Update(valueRange, sheetSpreadId, range);
            //updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.RAW;
            updateRequest.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;

            await updateRequest.ExecuteAsync();
            result = true;
        }
        catch (Exception ex)
        {
            result = false;
            _logger.Error($"{GetThis()}: {GetAllErrorMessages(ex)}");
        }
        return result;
    }
    #endregion
}
