using System.Text.RegularExpressions;

namespace VWare.Crawler.Service.Utilities
{
    public static class ColorKeyNormalizer
    {
        private static readonly Regex SeparatorRegex = new(@"[\s\-_]+", RegexOptions.Compiled);

        public static string Normalize(string? input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            var lowered = input.Trim().ToLowerInvariant();
            return SeparatorRegex.Replace(lowered, " ");
        }
    }
}
