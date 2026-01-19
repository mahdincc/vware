using System.Text.RegularExpressions;

namespace VWare.Crawler.Service.Core.AI;

/// <summary>
/// Rule-based product feature extraction.
/// Ported from Python normalizer in LinkMatching draft.
/// Used as fallback when Claude is unavailable.
/// </summary>
public static partial class ProductFeatureExtractor
{
    /// <summary>
    /// Brand tokens mapping (canonical name -> recognized tokens).
    /// </summary>
    private static readonly Dictionary<string, HashSet<string>> BrandTokens = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Samsung"] = ["samsung", "سامسونگ", "galaxy", "گلکسی"],
        ["Xiaomi"] = ["xiaomi", "شیائومی", "mi", "redmi", "ردمی", "poco", "پوکو"],
        ["Apple"] = ["apple", "اپل", "iphone", "آیفون", "ios"],
        ["Huawei"] = ["huawei", "هواوی", "honor", "آنر"],
        ["Nokia"] = ["nokia", "نوکیا"],
        ["LG"] = ["lg", "ال جی"],
        ["Sony"] = ["sony", "سونی", "xperia"],
        ["OnePlus"] = ["oneplus", "وان پلاس", "1+"],
        ["Oppo"] = ["oppo", "اوپو"],
        ["Vivo"] = ["vivo", "ویوو"],
        ["Realme"] = ["realme", "ریلمی"],
        ["Motorola"] = ["motorola", "موتورولا", "moto"],
        ["Google"] = ["google", "گوگل", "pixel"],
        ["Nothing"] = ["nothing", "ناتینگ"],
        ["Asus"] = ["asus", "ایسوس", "rog", "zenfone"]
    };

    /// <summary>
    /// Variant keywords to detect.
    /// </summary>
    private static readonly HashSet<string> VariantKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "Pro", "Plus", "Ultra", "Max", "Lite", "Mini", "SE", "FE",
        "Pro+", "Pro Plus", "Ultra Plus"
    };

    /// <summary>
    /// Color patterns (Persian and English).
    /// </summary>
    private static readonly Dictionary<string, string[]> ColorPatterns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Black"] = ["black", "مشکی", "سیاه", "noir", "phantom black", "obsidian"],
        ["White"] = ["white", "سفید", "cream", "کرم", "ivory"],
        ["Blue"] = ["blue", "آبی", "navy", "سرمه ای", "cobalt", "ocean"],
        ["Green"] = ["green", "سبز", "mint", "olive", "emerald"],
        ["Red"] = ["red", "قرمز", "crimson", "burgundy"],
        ["Purple"] = ["purple", "بنفش", "violet", "lavender", "lilac"],
        ["Pink"] = ["pink", "صورتی", "rose", "رز"],
        ["Gold"] = ["gold", "طلایی", "champagne"],
        ["Silver"] = ["silver", "نقره ای", "platinum"],
        ["Gray"] = ["gray", "grey", "خاکستری", "graphite", "titanium"],
        ["Yellow"] = ["yellow", "زرد", "lime"],
        ["Orange"] = ["orange", "نارنجی", "coral"],
        ["Bronze"] = ["bronze", "برنز", "copper"]
    };

    /// <summary>
    /// Extracts product features from title using rule-based parsing.
    /// </summary>
    public static ProductFeatures ExtractFromTitle(string title, IDictionary<string, string>? metadata = null)
    {
        var normalizedTitle = NormalizeText(title);
        var tokens = Tokenize(normalizedTitle);

        var brand = ExtractBrand(tokens);
        var model = ExtractModel(normalizedTitle, brand);
        var variants = ExtractVariants(normalizedTitle);
        var storage = ExtractStorage(normalizedTitle, metadata);
        var ram = ExtractRam(normalizedTitle, metadata);
        var network = ExtractNetwork(normalizedTitle, metadata);
        var colors = ExtractColors(normalizedTitle, metadata);

        return new ProductFeatures
        {
            Title = title,
            Brand = brand,
            Model = model,
            Variants = variants,
            StorageGb = storage,
            RamGb = ram,
            Network = network,
            Colors = colors
        };
    }

    /// <summary>
    /// Normalizes text for comparison (converts Persian digits, normalizes whitespace).
    /// </summary>
    public static string NormalizeText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var result = text;

        // Convert Persian/Arabic digits to standard
        result = ConvertPersianDigits(result);

        // Normalize Persian characters
        result = result
            .Replace('ی', 'ی')
            .Replace('ي', 'ی')
            .Replace('ك', 'ک')
            .Replace('ە', 'ه');

        // Normalize whitespace
        result = WhitespaceRegex().Replace(result, " ").Trim();

        return result;
    }

    private static string ConvertPersianDigits(string text)
    {
        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = chars[i] switch
            {
                '۰' or '٠' => '0',
                '۱' or '١' => '1',
                '۲' or '٢' => '2',
                '۳' or '٣' => '3',
                '۴' or '٤' => '4',
                '۵' or '٥' => '5',
                '۶' or '٦' => '6',
                '۷' or '٧' => '7',
                '۸' or '٨' => '8',
                '۹' or '٩' => '9',
                _ => chars[i]
            };
        }
        return new string(chars);
    }

    private static List<string> Tokenize(string text)
    {
        return TokenizeRegex()
            .Split(text.ToLowerInvariant())
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .ToList();
    }

    private static string? ExtractBrand(List<string> tokens)
    {
        foreach (var (brand, brandTokensList) in BrandTokens)
        {
            if (tokens.Any(t => brandTokensList.Contains(t)))
            {
                return brand;
            }
        }
        return null;
    }

    private static string? ExtractModel(string text, string? brand)
    {
        // Try to extract model patterns
        var patterns = new[]
        {
            // Samsung: Galaxy A54, Galaxy S24, Galaxy Z Fold 5
            @"galaxy\s+([a-z]?\d+\s*(ultra|plus|\+|pro|fe|lite)?)",
            // Xiaomi: Redmi Note 13, Redmi 13C, Poco X6
            @"redmi\s+(note\s+)?\d+\s*[a-z]?\s*(pro|plus|\+|ultra)?",
            @"poco\s+[a-z]\d+\s*(pro|ultra)?",
            // iPhone patterns
            @"iphone\s+\d+\s*(pro\s*max|pro|plus|mini)?",
            // Generic model number patterns
            @"[a-z]+\s*\d+\s*(pro|plus|ultra|max|lite|mini|se|fe)?",
        };

        foreach (var pattern in patterns)
        {
            var match = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                var model = match.Value.Trim();
                // Remove brand prefix if present
                if (brand is not null)
                {
                    foreach (var token in BrandTokens.GetValueOrDefault(brand, []))
                    {
                        model = Regex.Replace(model, $@"^{Regex.Escape(token)}\s*", "", RegexOptions.IgnoreCase);
                    }
                }
                return model.Trim();
            }
        }

        return null;
    }

    private static HashSet<string> ExtractVariants(string text)
    {
        var variants = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lowerText = text.ToLowerInvariant();

        foreach (var variant in VariantKeywords)
        {
            // Check for variant as whole word
            var pattern = $@"\b{Regex.Escape(variant.ToLowerInvariant())}\b";
            if (Regex.IsMatch(lowerText, pattern))
            {
                // Normalize variant name
                var normalized = variant switch
                {
                    "Pro+" or "Pro Plus" => "Pro+",
                    "Ultra Plus" => "Ultra+",
                    _ => variant
                };
                variants.Add(normalized);
            }
        }

        return variants;
    }

    private static int? ExtractStorage(string text, IDictionary<string, string>? metadata)
    {
        // Check metadata first
        if (metadata is not null)
        {
            var storageKeys = new[] { "storage", "حافظه داخلی", "حافظه", "ظرفیت" };
            foreach (var key in storageKeys)
            {
                if (metadata.TryGetValue(key, out var value) && TryParseStorage(value, out var storage))
                {
                    return storage;
                }
            }
        }

        // Try to extract from text
        var patterns = new[]
        {
            @"(\d+)\s*(gb|گیگ|گیگابایت)\s*(storage|حافظه|داخلی)?",
            @"(\d+)\s*[/\\]\s*\d+\s*(gb|گیگ)", // Pattern like "256/8 GB"
            @"(\d+)\s*gb\b"
        };

        foreach (var pattern in patterns)
        {
            var match = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
            if (match.Success && int.TryParse(match.Groups[1].Value, out var value))
            {
                // Validate it's a reasonable storage size
                if (value is 32 or 64 or 128 or 256 or 512 or 1024)
                {
                    return value;
                }
            }
        }

        return null;
    }

    private static bool TryParseStorage(string value, out int storage)
    {
        storage = 0;
        var match = Regex.Match(value, @"(\d+)", RegexOptions.IgnoreCase);
        if (match.Success && int.TryParse(match.Groups[1].Value, out var parsed))
        {
            if (parsed is 32 or 64 or 128 or 256 or 512 or 1024)
            {
                storage = parsed;
                return true;
            }
        }
        return false;
    }

    private static int? ExtractRam(string text, IDictionary<string, string>? metadata)
    {
        // Check metadata first
        if (metadata is not null)
        {
            var ramKeys = new[] { "ram", "رم", "حافظه رم" };
            foreach (var key in ramKeys)
            {
                if (metadata.TryGetValue(key, out var value))
                {
                    var match = Regex.Match(value, @"(\d+)");
                    if (match.Success && int.TryParse(match.Groups[1].Value, out var ram))
                    {
                        if (ram is >= 2 and <= 24)
                            return ram;
                    }
                }
            }
        }

        // Try to extract from text - look for patterns like "8GB RAM" or "8/256"
        var patterns = new[]
        {
            @"(\d+)\s*(gb)?\s*ram",
            @"(\d+)\s*[/\\]\s*\d+\s*gb", // Pattern like "8/256 GB" - RAM/Storage
            @"ram[:\s]+(\d+)\s*gb?"
        };

        foreach (var pattern in patterns)
        {
            var match = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
            if (match.Success && int.TryParse(match.Groups[1].Value, out var value))
            {
                if (value is >= 2 and <= 24)
                    return value;
            }
        }

        return null;
    }

    private static NetworkType? ExtractNetwork(string text, IDictionary<string, string>? metadata)
    {
        var lowerText = text.ToLowerInvariant();

        // Check for 5G first (more specific)
        if (lowerText.Contains("5g"))
            return NetworkType.FiveG;

        // Check for 4G/LTE
        if (lowerText.Contains("4g") || lowerText.Contains("lte"))
            return NetworkType.FourG;

        // Check metadata
        if (metadata is not null)
        {
            var networkKeys = new[] { "network", "شبکه", "نسل شبکه" };
            foreach (var key in networkKeys)
            {
                if (metadata.TryGetValue(key, out var value))
                {
                    if (value.Contains("5g", StringComparison.OrdinalIgnoreCase))
                        return NetworkType.FiveG;
                    if (value.Contains("4g", StringComparison.OrdinalIgnoreCase) ||
                        value.Contains("lte", StringComparison.OrdinalIgnoreCase))
                        return NetworkType.FourG;
                }
            }
        }

        return null;
    }

    private static List<string> ExtractColors(string text, IDictionary<string, string>? metadata)
    {
        var colors = new List<string>();
        var lowerText = text.ToLowerInvariant();

        foreach (var (canonical, patterns) in ColorPatterns)
        {
            if (patterns.Any(p => lowerText.Contains(p.ToLowerInvariant())))
            {
                if (!colors.Contains(canonical))
                    colors.Add(canonical);
            }
        }

        // Check metadata
        if (metadata is not null)
        {
            var colorKeys = new[] { "color", "رنگ", "colour" };
            foreach (var key in colorKeys)
            {
                if (metadata.TryGetValue(key, out var value))
                {
                    foreach (var (canonical, patterns) in ColorPatterns)
                    {
                        if (patterns.Any(p => value.Contains(p, StringComparison.OrdinalIgnoreCase)))
                        {
                            if (!colors.Contains(canonical))
                                colors.Add(canonical);
                        }
                    }
                }
            }
        }

        return colors;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"[\s\-_/\\,]+")]
    private static partial Regex TokenizeRegex();
}
