using VWare.SnappShop.Client;

namespace SnappshopLinkFiller.Config
{
    public class AppSettings
    {
        public string GoogleServiceAccountJsonPath { get; set; }
        public string SpreadsheetId { get; set; }
        public string SheetName { get; set; }
        public string SnappshopBaseUrl { get; set; }
        public string SnappshopAutomationBaseUrl { get; set; }
        public string SnappshopToken { get; set; }
        public string? SnappshopVendorId { get; set; }
        public string? SnappshopShopCode { get; set; }
        public string? SnappshopUserAgent { get; set; }
        public SnappShopAuthMode AuthMode { get; set; } = SnappShopAuthMode.TokenThenOtp;
        public string? SnappshopOtpPhoneNumber { get; set; }
        public string? SnappshopNameInSnappShop { get; set; }
        public bool EnablePanelToSheetSync { get; set; } = true;
        public bool PanelToSheetDryRun { get; set; } = false;
        public int MaxItemsToSync { get; set; } = 0; // 0 = no limit
        public bool EnableSyncLogSheet { get; set; } = false;
        public bool EnableNewItemsSheet { get; set; } = false;
        public string SyncLogSheetName { get; set; } = "SnappshopLinkFiller - SyncLog";
        public string NewItemsSheetName { get; set; } = "SnappshopLinkFiller - NewItems";

        public AppSettings()
        {
            // TODO: replace with real config later
            GoogleServiceAccountJsonPath = @"D:\Games\V_Ware\codex\VWare\Client\VWare.SnappShop.Service\credentials\vware-gsheet-integration-2a92b1ad3771.json";
            SpreadsheetId = "1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0"; // V Ware sheet
            SheetName = "Robot - Data Model";
            SnappshopBaseUrl = "https://apix.snappshop.ir";
            SnappshopAutomationBaseUrl = "https://apix.snappshop.ir/automation/v1";
            SnappshopToken = "REPLACE_WITH_ENV_TOKEN";
            SnappshopVendorId = "q7eWZN";
            SnappshopShopCode = SnappshopVendorId;
            SnappshopUserAgent = "REPLACE_WITH_UNIQUE_CODE";
            SnappshopOtpPhoneNumber = null;
            EnablePanelToSheetSync = true;
            PanelToSheetDryRun = false;
            MaxItemsToSync = 0; // Limit for testing - set to 0 for no limit
            EnableSyncLogSheet = false;
            EnableNewItemsSheet = false;
            SyncLogSheetName = "SnappshopLinkFiller - SyncLog";
            NewItemsSheetName = "SnappshopLinkFiller - NewItems";
            SnappshopNameInSnappShop = "کوییک سل";
        }
    }
}
