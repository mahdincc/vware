using VWare.SnappShop.Client;

namespace SnappshopLinkFiller.Services
{
    public class SnappshopScraper : ISnappshopScraper
    {
        private readonly ISnappShopClient _client;

        public SnappshopScraper(ISnappShopClient client)
        {
            _client = client;
        }

        public async Task<string?> ExtractProductPublicLinkAsync(string editLink)
        {
            return await _client.GetPublicProductLinkByEditUrlAsync(editLink);
        }
    }
}
