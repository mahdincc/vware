using System.Collections.Generic;
using Domains.ViewModels;

namespace VWare.Crawler.Service.Domain
{
    public sealed class CrawlParseResult
    {
        public required CrawlFetchResult FetchResult { get; init; }

        public IReadOnlyList<ProductShopViewModel> Products { get; init; } = new List<ProductShopViewModel>();

        public IReadOnlyList<string> Warnings { get; init; } = new List<string>();

        public bool IsSuccess { get; init; }
    }
}
