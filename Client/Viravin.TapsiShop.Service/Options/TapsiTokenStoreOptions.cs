namespace Viravin.TapsiShop.Service.Options
{
    public class TapsiTokenStoreOptions
    {
        public bool Enabled { get; set; } = true;

        public string FilePath { get; set; } = "Cache\\tapsi-token.json";
    }
}
