namespace Viravin.TapsiShop.Service.Options
{
    public class TapsiWebhookOptions
    {
        public bool Enabled { get; set; } = false;

        public string ListenPrefix { get; set; } = "http://+:5090/tapsi/webhook/";

        public string AuthorizationToken { get; set; } = string.Empty;

        public int RequestIdTtlMinutes { get; set; } = 1440;

        public int MaxBodyBytes { get; set; } = 262_144;
    }
}
