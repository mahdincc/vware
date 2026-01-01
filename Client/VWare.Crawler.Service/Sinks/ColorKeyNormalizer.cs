using System.Text;
using System.Text.RegularExpressions;

namespace VWare.Crawler.Service.Sinks
{
    public static class ColorKeyNormalizer
    {
        private static readonly Regex SeparatorRegex = new(@"[\s\-_]+", RegexOptions.Compiled);

        // Characters to remove for consistent key generation:
        // U+0640: Arabic Tatweel (kashida) - used for text stretching
        // U+200C: Zero Width Non-Joiner (ZWNJ) - used in Persian
        // U+200D: Zero Width Joiner (ZWJ)
        // U+FEFF: Byte Order Mark (BOM)
        // U+200B: Zero Width Space
        private static readonly Regex InvisibleCharsRegex = new(@"[\u0640\u200C\u200D\uFEFF\u200B]", RegexOptions.Compiled);

        public static string Normalize(string? input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            // Unicode NFC normalization for consistent character representation
            var normalized = input.Normalize(NormalizationForm.FormC);

            // Remove invisible/stretching characters common in Persian/Arabic text
            normalized = InvisibleCharsRegex.Replace(normalized, string.Empty);

            var lowered = normalized.Trim().ToLowerInvariant();
            return SeparatorRegex.Replace(lowered, " ");
        }
    }
}
