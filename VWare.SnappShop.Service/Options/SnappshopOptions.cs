namespace VWare.SnappShop.Service.Options
{
    // Strongly-typed options for Snappshop integration.
    // NOTE: Do NOT commit real tokens. Use environment variables or dotnet user-secrets
    // to set Snappshop:Token in development.
    public class SnappshopOptions
    {
        public string BaseUrl { get; set; } = "https://apix.snappshop.ir/automation/v1";
        // Keep empty by default so secrets are not committed.
        public string Token { get; set; } = "";
        public string UserAgent { get; set; } = "";
        public string ShopCode { get; set; } = "";
    }
}
