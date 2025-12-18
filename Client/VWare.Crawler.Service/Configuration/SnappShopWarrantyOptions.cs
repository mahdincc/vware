namespace VWare.Crawler.Service.Configuration
{
    public sealed class SnappShopWarrantyOptions
    {
        public bool ValidateWithApi { get; set; }

        public bool AllowApiFallbackWhenSheetMissing { get; set; }
    }
}
