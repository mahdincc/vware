namespace Viravin.TapsiShop.Service.Options
{
    public class RobotSheetSyncOptions
    {
        public string SpreadsheetId { get; set; } = string.Empty;

        public string SheetName { get; set; } = "Robot - Data Model";

        public string DataRange { get; set; } = "Robot - Data Model!A2:S";

        public int StartRowIndex { get; set; } = 2;

        public int NameColumnIndex { get; set; } = 4;

        public int CategoryColumnIndex { get; set; } = 5;

        public int BrandColumnIndex { get; set; } = 6;

        public int ColorColumnIndex { get; set; } = 14;

        public int WarrantyColumnIndex { get; set; } = 15;

        public int PartNumberColumnIndex { get; set; }

        public string MatchStrategy { get; set; } = "Fuzzy";

        public double MatchThreshold { get; set; } = 0.65;

        public string TapsiSheetName { get; set; } = "Tpasi.Shop";

        public string TapsiDataRange { get; set; } = "Tpasi.Shop!A2:L";

        public int TapsiStartRowIndex { get; set; } = 2;

        public int TapsiHsinColumnIndex { get; set; } = 1;

        public int TapsiCurrentSkuColumnIndex { get; set; } = 2;

        public int TapsiNewSkuColumnIndex { get; set; } = 3;

        public int TapsiProductIdColumnIndex { get; set; } = 4;

        public int TapsiNameColumnIndex { get; set; } = 5;

        public int HsinColumnIndex { get; set; } = 17;

        public int TapsiIdColumnIndex { get; set; } = 18;

        public int TapsiSkuColumnIndex { get; set; } = 19;
    }
}
