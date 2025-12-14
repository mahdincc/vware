using System;
using System.Net;
using Crawler.Infrastructure.Policies;

namespace Crawler.Models.Shops
{
    public interface IKalamikTelemetrySink
    {
        void Publish(KalamikTelemetryPacket packet);
    }

    public sealed record KalamikTelemetryPacket
    {
        public required DateTimeOffset Timestamp { get; init; }

        public required KalamikUrlKind Kind { get; init; }

        public required KalamikLabOutcomeType Outcome { get; init; }

        public required string Url { get; init; }

        public required TimeSpan Duration { get; init; }

        public required bool CookieReuse { get; init; }

        public KalamikHostStateSnapshot HostState { get; init; }

        public int Attempt { get; init; }

        public HttpStatusCode? StatusCode { get; init; }

        public string? Message { get; init; }

        public decimal? Price { get; init; }

        public bool? Available { get; init; }

        public string? Color { get; init; }

        public string? Warranty { get; init; }

        public int? WarrantyMonths { get; init; }

        public string? VariantId { get; init; }

        public string? VariantTitle { get; init; }

        public string? Sku { get; init; }

        public string? Mpn { get; init; }

        public int RawHtmlLength { get; init; }
    }
}
