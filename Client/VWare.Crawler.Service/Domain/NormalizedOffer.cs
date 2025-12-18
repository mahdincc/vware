using System;
using System.Collections.Generic;
using Domains.Enums;

namespace VWare.Crawler.Service.Domain
{
    public sealed class NormalizedOffer
    {
        public required Shop SourceShop { get; init; }

        public required string SourceUrl { get; init; }

        public string? ExternalId { get; init; }

        public string? Title { get; init; }

        public string? Brand { get; init; }

        public string? Seller { get; init; }

        public string VariantKey { get; init; } = string.Empty;

        public Dictionary<string, string> VariantAttributes { get; init; } = new(StringComparer.OrdinalIgnoreCase);

        public decimal? Price { get; init; }

        public decimal? PriceWithDiscount { get; init; }

        public string? StockStatus { get; init; }

        public int? Quantity { get; init; }

        public string? Currency { get; init; }

        public DateTime CapturedAtUtc { get; init; }

        public string? RawHash { get; init; }

        public IReadOnlyList<string> ParseWarnings { get; init; } = new List<string>();

        public string NormalizedHash { get; set; } = string.Empty;
    }
}
