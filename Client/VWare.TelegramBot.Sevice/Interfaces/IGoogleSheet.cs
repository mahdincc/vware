namespace VWare.TelegramBot.Service.Interfaces
{
    public interface IGoogleSheet
    {
        public Task<bool> CreateNewGoogleSheetAsync(string sheetTitle, string sheetSpreadId);
        public Task<List<List<object>>?> GetGoogleSheetDataAsync(string sheetTitle, string sheetRange, string sheetSpreadId);
        public Task<bool> WriteGoogleSheetDataAsync(string sheetTitle, string sheetRange, string sheetSpreadId, IList<IList<object>> values);
        public Task<bool> WriteBatchGoogleSheetDataAsync(string sheetTitle, string sheetRange, string sheetSpreadId, IList<IList<object>> values);
        public Task<string> ReadCellAsync(string sheetTitle, string sheetRange, string sheetSpreadId);
        public Task<bool> UpdateCellAsync(string newValue, string sheetTitle, string sheetRange, string sheetSpreadId);
    }
}
