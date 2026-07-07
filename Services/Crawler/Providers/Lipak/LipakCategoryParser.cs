using System;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Crawler.Providers.Lipak
{
    public sealed class LipakCategoryParser
    {
        public LipakCategoryParseResult Parse(string categoryUrl, string html)
        {
            var result = new LipakCategoryParseResult();
            var normalizedHtml = LipakNuxtPayloadExtractor.NormalizeHtml(html);

            if (!LipakNuxtPayloadExtractor.TryExtract(normalizedHtml, out var extract))
            {
                result.Warnings.Add("Lipak category payload not found.");
                return result;
            }

            if (!LipakNuxtPayloadDecoder.TryDecode(extract.Json, out var payload, out var error))
            {
                result.Warnings.Add($"Lipak category payload decode failed: {error}");
                return result;
            }

            var list = LipakNuxtPayloadDecoder.FindProductsList(payload);
            if (list == null)
            {
                result.Warnings.Add("Lipak category product list not found.");
                return result;
            }

            var categorySlug = ExtractCategorySlug(categoryUrl);
            foreach (var item in list.OfType<JObject>())
            {
                var slug = GetString(item["slug"]);
                if (string.IsNullOrWhiteSpace(slug))
                {
                    continue;
                }

                var lpId = GetString(item["lpId"]);
                var pgSlug = GetString(item["pgSlug"]) ?? categorySlug;
                var url = BuildProductUrl(pgSlug, slug);

                result.Seeds.Add(new LipakCategorySeed
                {
                    Url = url,
                    Slug = slug,
                    PgSlug = pgSlug,
                    LpId = lpId
                });
            }

            return result;
        }

        private static string BuildProductUrl(string? pgSlug, string slug)
        {
            const string baseUrl = "https://lipak.com/";
            if (string.IsNullOrWhiteSpace(pgSlug))
            {
                return baseUrl;
            }

            var cleanedSlug = slug.StartsWith("lp-", StringComparison.OrdinalIgnoreCase)
                ? slug.Substring(3)
                : slug;
            return $"{baseUrl}categories/{pgSlug.Trim('/')}/lp-{cleanedSlug.Trim('/')}/";
        }

        private static string? GetString(JToken? token)
        {
            return token?.Type == JTokenType.String ? token.Value<string>() : token?.ToString();
        }

        private static string? ExtractCategorySlug(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return null;
            }

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                Uri.TryCreate("https://lipak.com/" + url.TrimStart('/'), UriKind.Absolute, out uri);
            }

            if (uri == null)
            {
                return null;
            }

            var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < segments.Length - 1; i++)
            {
                if (string.Equals(segments[i], "categories", StringComparison.OrdinalIgnoreCase))
                {
                    return segments[i + 1];
                }
            }

            return null;
        }
    }
}
