using System;
using System.Collections.Generic;
using Domains.Enums;
using Domains.ViewModels;

namespace VWare.Crawler.Service.Domain
{
    public sealed class CrawlFetchResult
    {
        public required CrawlTarget Target { get; init; }

        public DateTime CapturedAtUtc { get; init; }

        public int? HttpStatusCode { get; init; }

        public string? ContentType { get; init; }

        public string? RawContent { get; init; }

        public string? RawHash { get; init; }

        public CrawlErrorType ErrorType { get; init; } = CrawlErrorType.None;

        public string? ErrorMessage { get; init; }

        public IReadOnlyList<ProductShopViewModel>? ParsedProducts { get; init; }

        public bool IsSuccess => ErrorType == CrawlErrorType.None;
    }
}
