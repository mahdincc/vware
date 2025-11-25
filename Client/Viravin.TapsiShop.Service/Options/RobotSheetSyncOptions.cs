namespace Viravin.TapsiShop.Service.Options
{
    public class RobotSheetSyncOptions
    {
        public string SpreadsheetId { get; set; } = string.Empty;

        public string SheetName { get; set; } = "Robot - Data Model";

        public string DataRange { get; set; } = "Robot - Data Model!A2:S";

        public int StartRowIndex { get; set; } = 2;

        public int MatchSkuColumnIndex { get; set; } = 5;

        public int HsinColumnIndex { get; set; } = 17;

        public int TapsiIdColumnIndex { get; set; } = 18;

        public int TapsiSkuColumnIndex { get; set; } = 19;
    }
}
