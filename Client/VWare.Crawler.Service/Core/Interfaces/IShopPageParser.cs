using Domains.Enums;

namespace VWare.Crawler.Service.Interfaces
{
    public interface IShopPageParser : IPageParser
    {
        Shop Shop { get; }
    }
}
