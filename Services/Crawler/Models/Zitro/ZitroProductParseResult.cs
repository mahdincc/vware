using System.Collections.Generic;
using Domains.ViewModels;

namespace Crawler.Models.Zitro
{
    public class ZitroProductParseResult
    {
        public bool Success { get; set; }

        public string? ErrorMessage { get; set; }

        public string? NormalizedUrl { get; set; }

        public string? ProductId { get; set; }

        public List<ProductShopViewModel> Variants { get; set; } = new();

        public List<ZitroProductRow> ProductRows { get; set; } = new();

        public string? RawNextData { get; set; }
    }
}
