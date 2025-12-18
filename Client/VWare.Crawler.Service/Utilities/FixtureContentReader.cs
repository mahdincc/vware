using System;
using System.IO;
using System.Linq;

namespace VWare.Crawler.Service.Utilities
{
    public static class FixtureContentReader
    {
        public static string ExtractHtml(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            var htmlIndex = FindHtmlStart(raw);
            if (htmlIndex >= 0)
            {
                return raw.Substring(htmlIndex);
            }

            var responseIndex = raw.IndexOf("Response:", StringComparison.OrdinalIgnoreCase);
            if (responseIndex >= 0)
            {
                var after = raw.Substring(responseIndex + "Response:".Length);
                var responseHtmlIndex = FindHtmlStart(after);
                if (responseHtmlIndex >= 0)
                {
                    return after.Substring(responseHtmlIndex);
                }

                return after.Trim();
            }

            return raw.Trim();
        }

        public static string? TryExtractUrl(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            using var reader = new StringReader(raw);
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.Equals(line.Trim(), "URL", StringComparison.OrdinalIgnoreCase) ||
                    line.Trim().StartsWith("URL:", StringComparison.OrdinalIgnoreCase))
                {
                    var urlCandidate = line.Contains(':') ? line.Split(':', 2)[1].Trim() : null;
                    if (!string.IsNullOrWhiteSpace(urlCandidate))
                    {
                        return urlCandidate;
                    }

                    var nextLine = reader.ReadLine();
                    if (!string.IsNullOrWhiteSpace(nextLine))
                    {
                        return nextLine.Trim();
                    }
                }

                if (line.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    return line.Trim();
                }
            }

            return null;
        }

        private static int FindHtmlStart(string content)
        {
            var doctypeIndex = content.IndexOf("<!DOCTYPE", StringComparison.OrdinalIgnoreCase);
            if (doctypeIndex >= 0)
            {
                return doctypeIndex;
            }

            var htmlIndex = content.IndexOf("<html", StringComparison.OrdinalIgnoreCase);
            if (htmlIndex >= 0)
            {
                return htmlIndex;
            }

            return -1;
        }
    }
}
