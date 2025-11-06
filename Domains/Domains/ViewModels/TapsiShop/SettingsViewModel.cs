using Domains.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Domains.ViewModels.TapsiShop
{
    public class SettingsViewModel
    {
        public required string RepetitionPerDay { get; set; }
        public required string GoogleSpreadSheetID { get; set; }
        public required string SheetName { get; set; }
        public required string SheetColumnRange { get; set; }
        public required string TapsiShopAuthorization { get; set; }
        public required int TapsiShopStock { get; set; }
        public required int StartIndexOnGoogleSheet { get; set; }
        public required int SnappshopLinkColumn { get; set; }
        public required int StatusColumn { get; set; }
        public required int SnappshopColorColumn { get; set; }
        public required int TapsiShopHsinColumn { get; set; }
        public required string TapsiShopSpecialPriceRate { get; set; }
        public required int TapsiShopSkuColumn { get; set; }
        public required int CustomProductCount { get; set; }
        public required int TapsiShopGetMethodPageCount { get; set; }
        public required decimal TaskDelay { get; set; }
        public required bool ShowChrome { get; set; }
        public required PriceBalanceType PriceBalanceType { get; set; }
        public required int PriceBalancePercentage { get; set; }
        public required int BatchSizeForRunTasks { get; set; }
        public required string ViravinNameInSnappShop { get; set; }
    }
}
