using System.Text;
using System.Text.RegularExpressions;
using VWare.SnappShop.Client;

namespace SnappshopLinkFiller.Services
{
    public static class CategoryResolver
    {
        private static readonly (string Token, string Category)[] Keywords =
        {
            ("هندزفری", "Handsfree"),
            ("هدفون", "Handsfree"),
            ("ایرفون", "Handsfree"),
            ("هدست", "Handsfree"),
            ("گوشی", "Mobile"),
            ("موبایل", "Mobile"),
            ("ساعت هوشمند", "SmartWatch"),
            ("ساعت مچی", "SmartWatch"),
            ("ساعت چندمنظوره", "SmartWatch"),
            ("تبلت", "Tablet"),
            ("کیس شارژ", "Accessory")
        };

        public static string Resolve(string? name)
        {
            var normalized = TextNormalizer.Normalize(name);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return "other";
            }

            foreach (var (token, category) in Keywords)
            {
                if (normalized.Contains(token, StringComparison.OrdinalIgnoreCase))
                {
                    return category;
                }
            }

            return "other";
        }
    }

    public static class BrandResolver
    {
        private static readonly (string Brand, string[] Tokens)[] Brands =
        {
            ("Xiaomi", new[] { "xiaomi", "شیائومی", "ردمی", "redmi" }),
            ("Samsung", new[] { "samsung", "سامسونگ" }),
            ("Realme", new[] { "realme", "ریلمی" }),
            ("Apple", new[] { "apple", "اپل", "iphone", "آیفون" }),
            ("Poco", new[] { "poco", "پوکو" }),
            ("Huawei", new[] { "huawei", "هوآوی", "هواوی" }),
            ("Nokia", new[] { "nokia", "نوکیا" }),
            ("Vivo", new[] { "vivo", "ویوو" }),
            ("Honor", new[] { "honor", "آنر", "هونور" }),
            ("OnePlus", new[] { "oneplus", "one plus", "وان پلاس" }),
            ("Motorola", new[] { "motorola", "موتورولا" }),
            ("Sony", new[] { "sony", "سونی" }),
            ("Asus", new[] { "asus", "ایسوس" }),
            ("Lenovo", new[] { "lenovo", "لنوو" }),
            ("Google", new[] { "google", "pixel", "پیکسل" }),
            ("Nothing", new[] { "nothing", "ناتینگ" })
        };

        public static string Resolve(string? name)
        {
            var normalized = TextNormalizer.Normalize(name);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return "other";
            }

            foreach (var (brand, tokens) in Brands)
            {
                foreach (var token in tokens)
                {
                    if (normalized.Contains(token, StringComparison.OrdinalIgnoreCase))
                    {
                        return brand;
                    }
                }
            }

            return "other";
        }
    }

    public static class GuaranteeResolver
    {
        private static readonly Regex MonthRegex = new Regex(@"\d+", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        public static string Resolve(string? name)
        {
            var normalized = TextNormalizer.Normalize(name);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return "اصالت";
            }

            if (normalized.Contains("18", StringComparison.Ordinal))
            {
                return "18";
            }

            if (normalized.Contains("12", StringComparison.Ordinal))
            {
                return "12";
            }

            if (normalized.Contains("6", StringComparison.Ordinal))
            {
                return "6";
            }

            return "اصالت";
        }

        public static string ResolveMonths(string? warrantyTitle, string? fallbackName)
        {
            var months = ExtractMonths(warrantyTitle);
            if (!string.IsNullOrWhiteSpace(months))
            {
                return months;
            }

            var resolved = Resolve(fallbackName);
            return ExtractMonths(resolved);
        }

        private static string ExtractMonths(string? input)
        {
            var normalized = TextNormalizer.Normalize(input);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return string.Empty;
            }

            var match = MonthRegex.Match(normalized);
            return match.Success ? match.Value : string.Empty;
        }
    }

    public static class ColorResolver
    {
        private static readonly (Regex Pattern, string Value)[] Patterns =
        {
            (new Regex("آبی\\s*روشن|light\\s*blue", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "آبی روشن"),
            (new Regex("آبی\\s*تیره|dark\\s*blue", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "آبی تیره"),
            (new Regex("سرمه\\s*ای|navy", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "سرمه ای"),
            (new Regex("نقره\\s*ای|silver", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "نقره ای"),
            (new Regex("رز\\s*گلد|rose\\s*gold", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "رزگلد"),
            (new Regex("طلایی|gold", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "طلایی"),
            (new Regex("گرافیتی|graphite", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "گرافیتی"),
            (new Regex("خاکستری|طوسی|grey|gray", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "خاکستری"),
            (new Regex("لیمویی|lime", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "لیمویی"),
            (new Regex("زرد|yellow", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "زرد"),
            (new Regex("مشکی|black", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "مشکی"),
            (new Regex("سفید|white", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "سفید"),
            (new Regex("آبی|blue", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "آبی"),
            (new Regex("قرمز|red", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "قرمز"),
            (new Regex("سبز|green", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "سبز"),
            (new Regex("صورتی|pink", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "صورتی"),
            (new Regex("بنفش|purple", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "بنفش"),
            (new Regex("قهوه\\s*ای|brown", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "قهوه ای"),
            (new Regex("کرم|cream", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "کرم"),
            (new Regex("نارنجی|orange", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), "نارنجی")
        };

        public static string Resolve(string? name, IReadOnlyList<VendorProductVariationAttribute>? attributes)
        {
            var attributeColor = ExtractColorFromAttributes(attributes);
            if (!string.IsNullOrWhiteSpace(attributeColor))
            {
                return attributeColor!;
            }

            return ResolveFromName(name);
        }

        private static string ResolveFromName(string? name)
        {
            var normalized = TextNormalizer.Normalize(name);
            if (string.IsNullOrWhiteSpace(normalized))
            {
                return "no";
            }

            foreach (var (pattern, value) in Patterns)
            {
                if (pattern.IsMatch(normalized))
                {
                    return value;
                }
            }

            return "no";
        }

        private static string? ExtractColorFromAttributes(IReadOnlyList<VendorProductVariationAttribute>? attributes)
        {
            if (attributes == null || attributes.Count == 0)
            {
                return null;
            }

            foreach (var attribute in attributes)
            {
                var title = attribute.AttributeTitle?.Trim();
                if (string.IsNullOrWhiteSpace(title))
                {
                    continue;
                }

                if (string.Equals(title, "رنگ", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(title, "color", StringComparison.OrdinalIgnoreCase))
                {
                    var value = attribute.ValueTitle?.Trim();
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        return value;
                    }
                }
            }

            return null;
        }
    }

    public static class TextNormalizer
    {
        public static string Normalize(string? input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            var trimmed = input.Trim();
            var builder = new StringBuilder(trimmed.Length);
            foreach (var ch in trimmed)
            {
                builder.Append(NormalizeChar(ch));
            }

            return builder.ToString();
        }

        private static char NormalizeChar(char ch)
        {
            if (ch >= '\u06F0' && ch <= '\u06F9')
            {
                return (char)('0' + (ch - '\u06F0'));
            }

            if (ch >= '\u0660' && ch <= '\u0669')
            {
                return (char)('0' + (ch - '\u0660'));
            }

            return ch switch
            {
                '\u064A' => '\u06CC',
                '\u0643' => '\u06A9',
                _ => ch
            };
        }
    }
}
