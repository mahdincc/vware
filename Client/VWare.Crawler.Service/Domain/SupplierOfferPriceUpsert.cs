using System;

namespace VWare.Crawler.Service.Domain
{
    public sealed record SupplierOfferPriceUpsert(
        string SupplierName,
        string SupplierUrl,
        string ColorKey,
        int? WarrantyMonths,
        decimal? Price,
        string? Currency,
        DateTimeOffset LastCrawledAtUtc,
        string Status,
        string? StatusDetail,
        string? EvidenceHash);
}
