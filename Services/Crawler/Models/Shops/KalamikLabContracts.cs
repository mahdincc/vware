using System;
using System.Collections.Generic;

namespace Crawler.Models.Shops
{
    public enum KalamikUrlKind
    {
        WarmUp,
        List,
        Product,
        VariantApi
    }

    public enum KalamikLabOutcomeType
    {
        Success,
        Captcha,
        Backoff,
        HttpError,
        ParseFail,
        NetworkError,
        OutOfScope
    }

    public sealed class KalamikLabRunOptions
    {
        public IReadOnlyList<string> WarmupUrls { get; init; } = Array.Empty<string>();

        public IReadOnlyList<string> ListUrls { get; init; } = Array.Empty<string>();

        public IReadOnlyList<string> ProductUrls { get; init; } = Array.Empty<string>();
    }

    public sealed class KalamikLabRequestResult
    {
        public required string Url { get; init; }

        public required KalamikUrlKind Kind { get; init; }

        public required KalamikLabOutcomeType Outcome { get; init; }

        public required DateTimeOffset Timestamp { get; init; }

        public required TimeSpan Duration { get; init; }

        public required bool CookieReuse { get; init; }

        public required string HostState { get; init; }

        public TimeSpan? HostPause { get; init; }

        public decimal? Price { get; init; }

        public bool? Available { get; init; }

        public string? Message { get; init; }

        public IReadOnlyList<KalamikColorOption> ColorOptions { get; init; } = Array.Empty<KalamikColorOption>();
    }
}
