using System;
using System.Collections.Generic;
using System.Linq;

namespace Crawler.Models.Shops
{
    public enum KalamikCrawlStatus
    {
        Success,
        Captcha,
        Backoff,
        HttpError,
        ParseError
    }

    public class KalamikCrawlResult
    {
        public KalamikCrawlStatus Status { get; init; }

        public bool IsBlocked => Status == KalamikCrawlStatus.Captcha || Status == KalamikCrawlStatus.Backoff;

        public string Url { get; init; } = string.Empty;

        public string? Title { get; init; }

        public string? EnglishTitle { get; init; }

        public string? Category { get; init; }

        public string? Brand { get; init; }

        public string? Sku { get; init; }

        public string? Mpn { get; init; }

        public int? Price { get; init; }

        public bool? Available { get; init; }

        public IReadOnlyList<string> Colors { get; init; } = Array.Empty<string>();

        public IReadOnlyList<KalamikColorOption> ColorOptions { get; init; } = Array.Empty<KalamikColorOption>();

        public int RawHtmlLength { get; init; }

        public string? ErrorMessage { get; init; }

        public static KalamikCrawlResult FromSuccess(
            string url,
            string? title,
            string? englishTitle,
            string? category,
            string? brand,
            string? sku,
            string? mpn,
            int? price,
            bool? available,
            IReadOnlyList<KalamikColorOption> colorOptions,
            int rawHtmlLength)
        {
            var options = colorOptions ?? Array.Empty<KalamikColorOption>();
            return new KalamikCrawlResult
            {
                Status = KalamikCrawlStatus.Success,
                Url = url,
                Title = title,
                EnglishTitle = englishTitle,
                Category = category,
                Brand = brand,
                Sku = sku,
                Mpn = mpn,
                Price = price,
                Available = available,
                ColorOptions = options,
                Colors = options.Select(c => c.Title).ToList(),
                RawHtmlLength = rawHtmlLength
            };
        }

        public static KalamikCrawlResult FromWarmupSuccess(string url, int rawHtmlLength)
        {
            return new KalamikCrawlResult
            {
                Status = KalamikCrawlStatus.Success,
                Url = url,
                RawHtmlLength = rawHtmlLength
            };
        }

        public static KalamikCrawlResult FromCaptcha(string url, int rawHtmlLength)
        {
            return new KalamikCrawlResult
            {
                Status = KalamikCrawlStatus.Captcha,
                Url = url,
                RawHtmlLength = rawHtmlLength,
                ErrorMessage = "Kalamik CAPTCHA detected (cap.php)"
            };
        }

        public static KalamikCrawlResult FromBackoff(string url, DateTimeOffset? nextAllowed = null)
        {
            var message = nextAllowed.HasValue
                ? $"Kalamik backoff in effect until {nextAllowed:O}"
                : "Kalamik backoff in effect";
            return new KalamikCrawlResult
            {
                Status = KalamikCrawlStatus.Backoff,
                Url = url,
                ErrorMessage = message
            };
        }

        public static KalamikCrawlResult FromHttpError(string url, int statusCode, int rawHtmlLength, string? message)
        {
            return new KalamikCrawlResult
            {
                Status = KalamikCrawlStatus.HttpError,
                Url = url,
                RawHtmlLength = rawHtmlLength,
                ErrorMessage = $"HTTP {statusCode}: {message}"
            };
        }

        public static KalamikCrawlResult FromParseError(string url, int rawHtmlLength, string? message)
        {
            return new KalamikCrawlResult
            {
                Status = KalamikCrawlStatus.ParseError,
                Url = url,
                RawHtmlLength = rawHtmlLength,
                ErrorMessage = message
            };
        }
    }

    public class KalamikColorOption
    {
        public string Id { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        public bool IsDefault { get; set; }
    }
}
