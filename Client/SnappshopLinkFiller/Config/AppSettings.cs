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
            GoogleServiceAccountJsonPath = @"D:\Games\V Ware\codex\VWare\Client\VWare.SnappShop.Service\credentials\vware-gsheet-integration-2a92b1ad3771.json";
            SpreadsheetId = "1OJ6XRXNfNTYoh7uU9Wsfo56x9SP0y_SzCDS5ABWdev0"; // V Ware sheet
            SheetName = "Robot - Data Model";
            SnappshopBaseUrl = "https://apix.snappshop.ir";
            SnappshopAutomationBaseUrl = "https://apix.snappshop.ir/automation/v1";
            SnappshopToken = "eyJ0eXAiOiJKV1QiLCJhbGciOiJSUzI1NiJ9.eyJhdWQiOiIxMDQiLCJqdGkiOiI0NTM2MmFiZGExMjkzN2I1NWI2ODAxZjI3NjM5NGJhNzFkMDljZDBlMTY4ODQwYmNmMDM0ZWE1YzMwNjFhNzdjNzM2M2Y3NzMzMWZiMjg3MCIsImlhdCI6MTc2MjQ0MTQ5MC41Nzk0ODcsIm5iZiI6MTc2MjQ0MTQ5MC41Nzk0ODksImV4cCI6MTc5Mzk3NzQ5MC41NzA2MDIsInN1YiI6IjU1NyIsInNjb3BlcyI6W119.P4EBprz22dTG8yV8AenAEyULs6wocMIjXV8__t7Ah1KWyMlskpRkDh2lXsYPd2VyaU-lk02ycd48QTDf9xc5Y9yBjnQKRd6BD5ljceHdbE1Q4ILmfCEPZ7TQk8EPpJuhkg-4oOx3-5QUy-SGGUYv6vpf5Q9osMcFwTtYhCjTV8BS6hVKPJP0COFqoh6rHAnO8S_SRegkIJlxudZP66oegcce3q6PcNLN_K39lUGprPlQNS2BOAW5PmunCeDF9IMLOaY3ZxvNrwoNT0khSFIxE5sWLrNDzM2kyW-N0f4WU9fQSIqkdCJrr1o_rBtRBrivVLbgpsgwQF29g0pvPzILqmN9HAMlrws1bH2Dx8PTH7s-llLTAubsysfau8_X8BwECrZlDKsqqgcjM-ejHpi-wuFqr7NwOy-uT3XAnb4DD2_ovMW0ijali8hG44O4Z5nH3FSkWVmgdDmoxEr3LPrYC18L4ly1UOtOiMIHmQRubfy-knvOEuP9hlwlPkTHBDXioiuVPARVuroDgjlDBGBPPa5GpywlLtKSsfnyLVvyAO-NL70Evu_XLBULp7X_ruTOC7Re5919RS-pvZ2WhYjN2R2LgObiIHhe8p8o8st2Q0HAcPAg5JtNlUBhojnLTzidjNNqkDo0jeEU9wj8zA0Skoz-te0R88RQAQDZzqfxl3E";
            SnappshopVendorId = "q7eWZN";
            SnappshopShopCode = SnappshopVendorId;
            SnappshopUserAgent = "SNV_q7eWZN52fp6tqZ3wVD";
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
