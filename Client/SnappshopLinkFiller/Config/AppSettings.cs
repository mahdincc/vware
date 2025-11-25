namespace SnappshopLinkFiller.Config
{
    public class AppSettings
    {
        public string GoogleServiceAccountJsonPath { get; set; }
        public string SpreadsheetId { get; set; }
        public string SheetName { get; set; }
        public string SnappshopBaseUrl { get; set; }
        public string SnappshopToken { get; set; }
        public string? SnappshopVendorId { get; set; }
        public string? SnappshopShopCode { get; set; }

        public AppSettings()
        {
            // TODO: replace with real config later
            GoogleServiceAccountJsonPath = @"D:\Path\To\service-account.json";
            SpreadsheetId = "1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0"; // V Ware sheet
            SheetName = "robot - data model";
            SnappshopBaseUrl = "https://apix.snappshop.ir";
            SnappshopToken = "YOUR_SNAPPSHOP_TOKEN";
            SnappshopVendorId = "YOUR_VENDOR_ID_OR_SHOP_CODE";
            SnappshopShopCode = SnappshopVendorId;
        }
    }
}
