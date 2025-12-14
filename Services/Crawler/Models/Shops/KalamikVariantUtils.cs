using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using GiliX.Common;

namespace Crawler.Models.Shops
{
    public static class KalamikVariantUtils
    {
        public static KalamikColorOption? FindPreferredColor(IReadOnlyList<KalamikColorOption>? options, string? desiredTitle)
        {
            if (options == null || options.Count == 0 || string.IsNullOrWhiteSpace(desiredTitle))
            {
                return null;
            }

            var normalizedDesired = NormalizeVariantTitle(desiredTitle);
            if (string.IsNullOrEmpty(normalizedDesired))
            {
                return null;
            }

            foreach (var option in options)
            {
                if (option == null || string.IsNullOrWhiteSpace(option.Title))
                {
                    continue;
                }

                var normalizedOption = NormalizeVariantTitle(option.Title);
                if (normalizedOption.Equals(normalizedDesired, StringComparison.OrdinalIgnoreCase))
                {
                    return option;
                }
            }

            foreach (var option in options)
            {
                if (option == null || string.IsNullOrWhiteSpace(option.Title))
                {
                    continue;
                }

                var normalizedOption = NormalizeVariantTitle(option.Title);
                if (normalizedOption.Contains(normalizedDesired, StringComparison.OrdinalIgnoreCase) ||
                    normalizedDesired.Contains(normalizedOption, StringComparison.OrdinalIgnoreCase))
                {
                    return option;
                }
            }

            return null;
        }

        public static string NormalizeVariantTitle(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(value.Length);
            foreach (var ch in value)
            {
                if (char.IsWhiteSpace(ch) || ch == '-' || ch == '_' || ch == '+' || ch == '–')
                {
                    continue;
                }

                builder.Append(char.ToLowerInvariant(ch));
            }

            return builder.ToString();
        }

        public static int? ExtractWarrantyMonths(string? label)
        {
            if (string.IsNullOrWhiteSpace(label))
            {
                return null;
            }

            var english = label.PersianToEnglish();
            var digits = new StringBuilder();
            var inNumber = false;
            foreach (var ch in english)
            {
                if (char.IsDigit(ch))
                {
                    digits.Append(ch);
                    inNumber = true;
                }
                else if (inNumber)
                {
                    break;
                }
            }

            if (digits.Length == 0)
            {
                return null;
            }

            return int.TryParse(digits.ToString(), out var value) ? value : null;
        }

        public static KalamikWarrantyOption? SelectWarrantyOption(IReadOnlyList<KalamikWarrantyOption>? options, int? desiredMonths)
        {
            if (options == null || options.Count == 0)
            {
                return null;
            }

            if (desiredMonths.HasValue)
            {
                var match = options.FirstOrDefault(option =>
                    option.Months.HasValue && option.Months.Value == desiredMonths.Value);
                if (match != null)
                {
                    return match;
                }
            }

            var selected = options.FirstOrDefault(option => option.IsSelected);
            return selected ?? options[0];
        }
    }

    public sealed record KalamikWarrantyOption(string Label, int? Months, bool IsSelected);
}
