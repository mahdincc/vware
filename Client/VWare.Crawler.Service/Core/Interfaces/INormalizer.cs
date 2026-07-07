using Domains.ViewModels;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Interfaces
{
    public interface INormalizer
    {
        NormalizedOffer Normalize(CrawlParseResult parseResult, ProductShopViewModel product);
    }
}
