namespace Viravin.TapsiShop.Service.Options
{
    public class TapsiShopOptions
    {
        public string BaseUrl { get; set; } = "https://vendorgw.tapsi.shop";

        public string Token { get; set; } = string.Empty;

        public int PageSize { get; set; } = 100;
    }
}
