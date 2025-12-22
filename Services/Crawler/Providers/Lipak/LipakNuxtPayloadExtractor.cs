using System;
using System.Net;

namespace Crawler.Providers.Lipak
{
    public sealed class LipakNuxtPayloadExtractResult
    {
        public string Json { get; init; } = string.Empty;
        public string Source { get; init; } = string.Empty;
    }

    public static class LipakNuxtPayloadExtractor
    {
        public static string NormalizeHtml(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            var htmlIndex = raw.IndexOf("<html", StringComparison.OrdinalIgnoreCase);
            return htmlIndex >= 0 ? raw.Substring(htmlIndex) : raw;
        }

        public static bool TryExtract(string html, out LipakNuxtPayloadExtractResult result)
        {
            result = new LipakNuxtPayloadExtractResult();
            if (string.IsNullOrWhiteSpace(html))
            {
                return false;
            }

            if (TryExtractNuxtData(html, out var json))
            {
                result = new LipakNuxtPayloadExtractResult
                {
                    Json = json,
                    Source = "__NUXT_DATA__"
                };
                return true;
            }

            if (TryExtractWindowNuxt(html, out json))
            {
                result = new LipakNuxtPayloadExtractResult
                {
                    Json = json,
                    Source = "window.__NUXT__"
                };
                return true;
            }

            return false;
        }

        private static bool TryExtractNuxtData(string html, out string json)
        {
            json = string.Empty;
            var markerIndex = html.IndexOf("__NUXT_DATA__", StringComparison.OrdinalIgnoreCase);
            if (markerIndex < 0)
            {
                return false;
            }

            var tagOpen = html.LastIndexOf("<script", markerIndex, StringComparison.OrdinalIgnoreCase);
            if (tagOpen < 0)
            {
                return false;
            }

            var contentStart = html.IndexOf('>', markerIndex);
            if (contentStart < 0)
            {
                return false;
            }

            var tagClose = html.IndexOf("</script>", contentStart, StringComparison.OrdinalIgnoreCase);
            if (tagClose < 0)
            {
                return false;
            }

            var rawJson = html.Substring(contentStart + 1, tagClose - contentStart - 1);
            rawJson = WebUtility.HtmlDecode(rawJson).Trim();
            if (string.IsNullOrWhiteSpace(rawJson))
            {
                return false;
            }

            json = rawJson;
            return true;
        }

        private static bool TryExtractWindowNuxt(string html, out string json)
        {
            json = string.Empty;
            var markerIndex = html.IndexOf("window.__NUXT__", StringComparison.OrdinalIgnoreCase);
            if (markerIndex < 0)
            {
                return false;
            }

            var assignIndex = html.IndexOf('=', markerIndex);
            if (assignIndex < 0)
            {
                return false;
            }

            var braceStart = html.IndexOf('{', assignIndex);
            if (braceStart < 0)
            {
                return false;
            }

            if (!TryExtractJsonObject(html, braceStart, out var obj))
            {
                return false;
            }

            json = obj;
            return true;
        }

        private static bool TryExtractJsonObject(string html, int startIndex, out string json)
        {
            json = string.Empty;
            if (startIndex < 0 || startIndex >= html.Length)
            {
                return false;
            }

            var depth = 0;
            var inString = false;
            var escapeNext = false;
            for (var i = startIndex; i < html.Length; i++)
            {
                var ch = html[i];
                if (escapeNext)
                {
                    escapeNext = false;
                    continue;
                }

                if (ch == '\\')
                {
                    escapeNext = true;
                    continue;
                }

                if (ch == '"')
                {
                    inString = !inString;
                    continue;
                }

                if (inString)
                {
                    continue;
                }

                if (ch == '{')
                {
                    depth++;
                }
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        json = html.Substring(startIndex, i - startIndex + 1);
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
