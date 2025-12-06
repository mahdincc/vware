namespace Crawler.Models.Zitro
{
    public class ZitroSheetOptions
    {
        public string SpreadsheetId { get; set; } = string.Empty;

        public string SheetName { get; set; } = "Zitro.Products";

        public string ColumnRange { get; set; } = "!A2:AU";

        public int StartRowIndex { get; set; } = 2;

        public string CredentialsPath { get; set; } = string.Empty;
    }
}
