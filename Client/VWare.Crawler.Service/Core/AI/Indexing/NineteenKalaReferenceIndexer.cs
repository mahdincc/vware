using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Domains.Enums;

namespace VWare.Crawler.Service.Core.AI.Indexing;

#region NineteenKala Reference Models

/// <summary>
/// A 19kala product ready for matching.
/// </summary>
public class NineteenKalaReferenceProduct
{
    public string Url { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;

    // Extracted from URL slug
    public string? TitleFa { get; set; }
    public string? TitleEn { get; set; }
    public string? BrandCode { get; set; }
    public string? Category { get; set; }  // Mobile, Handsfree, Smartwatch, Tablet, Laptop, etc.
    public string? Model { get; set; }
    public string? ModelNormalized { get; set; }  // Normalized for matching (e.g., "galaxya56", "iphone15promax")

    // Mobile-specific
    public int? StorageGb { get; set; }
    public int? RamGb { get; set; }

    // Normalized search tokens
    public List<string> SearchTokens { get; set; } = new();

    public DateTime IndexedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Index container for 19kala products.
/// </summary>
public class NineteenKalaReferenceIndex
{
    public List<NineteenKalaReferenceProduct> Products { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int TotalProducts => Products.Count;

    // Lookup indexes (built at runtime)
    [JsonIgnore]
    public Dictionary<string, List<NineteenKalaReferenceProduct>> ByBrand { get; private set; } = new();
    [JsonIgnore]
    public Dictionary<string, List<NineteenKalaReferenceProduct>> ByCategory { get; private set; } = new();
    [JsonIgnore]
    public Dictionary<string, NineteenKalaReferenceProduct> ByUrl { get; private set; } = new();
    [JsonIgnore]
    public Dictionary<string, List<NineteenKalaReferenceProduct>> ByModel { get; private set; } = new();
    [JsonIgnore]
    public Dictionary<string, List<NineteenKalaReferenceProduct>> ByBrandAndCategory { get; private set; } = new();

    public void BuildIndexes()
    {
        ByBrand = Products
            .Where(p => !string.IsNullOrEmpty(p.BrandCode))
            .GroupBy(p => p.BrandCode!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        ByCategory = Products
            .Where(p => !string.IsNullOrEmpty(p.Category))
            .GroupBy(p => p.Category!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        ByUrl = Products
            .Where(p => !string.IsNullOrEmpty(p.Url))
            .GroupBy(p => p.Url)
            .ToDictionary(g => g.Key, g => g.First());

        ByModel = Products
            .Where(p => !string.IsNullOrEmpty(p.ModelNormalized))
            .GroupBy(p => p.ModelNormalized!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        ByBrandAndCategory = Products
            .Where(p => !string.IsNullOrEmpty(p.BrandCode) && !string.IsNullOrEmpty(p.Category))
            .GroupBy(p => $"{p.BrandCode}|{p.Category}", StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
    }
}

#endregion

/// <summary>
/// Indexes 19kala products from sitemap URLs.
/// </summary>
public class NineteenKalaReferenceIndexer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    #region Brand Patterns

    private static readonly Dictionary<string, string[]> BrandPatterns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Samsung"] = new[] { "سامسونگ", "samsung", "گلکسی", "galaxy" },
        ["Apple"] = new[] { "اپل", "apple", "آیفون", "iphone", "ایرپاد", "airpod", "اپل-واچ", "apple-watch" },
        ["Xiaomi"] = new[] { "شیائومی", "xiaomi", "ردمی", "redmi", "پوکو", "poco", "می-بند", "mi-band" },
        ["Huawei"] = new[] { "هوآوی", "هواوی", "huawei" },
        ["Honor"] = new[] { "آنر", "honor" },
        ["Realme"] = new[] { "ریلمی", "realme" },
        ["OnePlus"] = new[] { "وان-پلاس", "oneplus", "one-plus" },
        ["Oppo"] = new[] { "اوپو", "oppo" },
        ["Nokia"] = new[] { "نوکیا", "nokia" },
        ["Sony"] = new[] { "سونی", "sony", "اکسپریا", "xperia" },
        ["LG"] = new[] { "ال-جی", "ال جی", "lg" },
        ["HTC"] = new[] { "اچ-تی-سی", "htc" },
        ["Asus"] = new[] { "ایسوس", "asus", "زنفون", "zenfone" },
        ["Lenovo"] = new[] { "لنوو", "lenovo" },
        ["Meizu"] = new[] { "میزو", "meizu" },
        ["Google"] = new[] { "گوگل", "google", "پیکسل", "pixel" },
        ["Nothing"] = new[] { "ناتینگ", "nothing" },
        ["Motorola"] = new[] { "موتورولا", "motorola" },
        ["Vivo"] = new[] { "ویوو", "vivo" },
        ["ZTE"] = new[] { "زد-تی-ای", "zte" },
        ["Vertu"] = new[] { "ورتو", "vertu" },
        ["Intel"] = new[] { "اینتل", "intel" },
        ["AMD"] = new[] { "ای-ام-دی", "amd", "ryzen" },
        ["BenQ"] = new[] { "بنکیو", "benq" },
        ["JBL"] = new[] { "جی-بی-ال", "jbl" },
        ["Anker"] = new[] { "انکر", "anker", "soundcore" },
        ["QCY"] = new[] { "کیو-سی-وای", "qcy" },
        ["Haylou"] = new[] { "هایلو", "haylou" },
    };

    #endregion

    #region Category Patterns

    private static readonly Dictionary<string, string[]> CategoryPatterns = new(StringComparer.OrdinalIgnoreCase)
    {
        // Case / Cover (must be checked FIRST - before Mobile)
        ["Case"] = new[] {
            "قاب", "کاور", "case", "cover",
            "محافظ-صفحه", "گلس", "glass", "screen-protector",
            "کیف", "pouch", "sleeve"
        },

        // Handsfree / Earbuds / Headphones
        ["Handsfree"] = new[] {
            "airpod", "ایرپاد", "ایرپادز",
            "buds", "بادز",
            "هندزفری", "handsfree", "هدفون", "headphone", "earphone", "earbuds",
            "هدست", "headset",
            "mi-band", "می-بند", "band"  // Mi Band is also accessory
        },

        // Smartwatch
        ["Smartwatch"] = new[] {
            "watch", "واچ", "ساعت",
            "apple-watch", "اپل-واچ",
            "galaxy-watch", "گلکسی-واچ",
            "mi-watch", "می-واچ",
            "smart-watch", "اسمارت-واچ"
        },

        // Tablet
        ["Tablet"] = new[] {
            "tablet", "تبلت", "tab", "تب",
            "ipad", "آیپد",
            "galaxy-tab", "گلکسی-تب"
        },

        // Laptop
        ["Laptop"] = new[] {
            "laptop", "لپ-تاپ", "لپتاپ",
            "notebook", "نوت-بوک",
            "macbook", "مک-بوک"
        },

        // PowerBank
        ["PowerBank"] = new[] {
            "powerbank", "پاوربانک", "power-bank", "پاور-بانک",
            "شارژر-همراه"
        },

        // Monitor
        ["Monitor"] = new[] {
            "monitor", "مانیتور"
        },

        // Processor/CPU
        ["Processor"] = new[] {
            "processor", "پردازنده", "cpu",
            "core-i", "ryzen"
        },

        // Mobile (default for phones)
        ["Mobile"] = new[] {
            "phone", "فون", "موبایل", "mobile",
            "گوشی", "smartphone"
        }
    };

    #endregion

    #region Model Patterns by Brand

    private static readonly Dictionary<string, (string Pattern, string Prefix)[]> ModelPatternsByBrand = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Samsung"] = new[]
        {
            (@"galaxy[-\s]*(s\d{1,2}[-\s]*(?:ultra|plus|\+|fe|edge)?)", "Galaxy "),
            (@"galaxy[-\s]*(a\d{1,2}[-\s]*s?)", "Galaxy "),
            (@"galaxy[-\s]*(z[-\s]*(?:fold|flip)[-\s]*\d+)", "Galaxy "),
            (@"galaxy[-\s]*(m\d{1,2})", "Galaxy "),
            (@"galaxy[-\s]*(note[-\s]*\d+[-\s]*(?:ultra|plus)?)", "Galaxy "),
            (@"galaxy[-\s]*(j\d+[-\s]*(?:prime|pro)?)", "Galaxy "),
            (@"galaxy[-\s]*(c\d+[-\s]*(?:pro)?)", "Galaxy "),
            (@"galaxy[-\s]*(buds[-\s]*\d*[-\s]*(?:pro|plus|fe|live)?)", "Galaxy "),
            (@"galaxy[-\s]*(watch[-\s]*\d*[-\s]*(?:ultra|classic)?)", "Galaxy "),
        },
        ["Apple"] = new[]
        {
            (@"iphone[-\s]*(\d{1,2}[-\s]*(?:pro[-\s]*max|pro|plus|mini)?)", "iPhone "),
            (@"آیفون[-\s]*(\d{1,2}[-\s]*(?:پرو[-\s]*مکس|پرو|پلاس|مینی)?)", "iPhone "),
            (@"iphone[-\s]*(se[-\s]*\d*)", "iPhone "),
            (@"airpods?[-\s]*(pro[-\s]*\d*|max|\d+|)", "AirPods "),
            (@"ایرپاد[-\s]*(پرو[-\s]*\d*|مکس|\d+|)", "AirPods "),
            (@"apple[-\s]*watch[-\s]*(ultra[-\s]*\d*|se[-\s]*\d*|series[-\s]*\d+|\d+)", "Apple Watch "),
            (@"ipad[-\s]*(pro[-\s]*\d*|air[-\s]*\d*|mini[-\s]*\d*|\d+)", "iPad "),
            (@"macbook[-\s]*(pro[-\s]*\d*|air[-\s]*\d*)", "MacBook "),
        },
        ["Xiaomi"] = new[]
        {
            (@"redmi[-\s]*(note[-\s]*\d{1,2}[-\s]*(?:pro[-\s]*(?:plus|\+)?|pro|s|t)?)", "Redmi "),
            (@"redmi[-\s]*(\d{1,2}[-\s]*(?:pro|a|c|t)?)", "Redmi "),
            (@"poco[-\s]*([xmfc]\d{1,2}[-\s]*(?:pro|gt|neo)?)", "POCO "),
            (@"mi[-\s]*(\d{1,2}[-\s]*(?:t[-\s]*pro|t|ultra|pro|lite)?)", "Mi "),
            (@"xiaomi[-\s]*(\d{1,2}[-\s]*(?:t[-\s]*pro|t|ultra|pro|lite)?)", "Xiaomi "),
            (@"mi[-\s]*(mix[-\s]*\d*[-\s]*(?:fold)?)", "Mi "),
            (@"mi[-\s]*(band[-\s]*\d+)", "Mi "),
        },
        ["Huawei"] = new[]
        {
            (@"huawei[-\s]*(p\d{1,2}[-\s]*(?:pro[-\s]*plus|pro|lite)?)", "Huawei "),
            (@"huawei[-\s]*(mate[-\s]*\d{1,2}[-\s]*(?:pro|rs|x)?)", "Huawei "),
            (@"huawei[-\s]*(nova[-\s]*\d*[-\s]*(?:plus|i|se)?)", "Huawei "),
            (@"huawei[-\s]*(y\d+[-\s]*(?:prime)?)", "Huawei "),
            (@"huawei[-\s]*(g\d+)", "Huawei "),
        },
        ["Honor"] = new[]
        {
            (@"honor[-\s]*(\d{1,2}[-\s]*(?:x|pro|lite)?)", "Honor "),
            (@"آنر[-\s]*(\d{1,2})", "Honor "),
        },
        ["Nokia"] = new[]
        {
            (@"nokia[-\s]*(\d{1,4}(?:\.\d)?[-\s]*(?:plus)?)", "Nokia "),
            (@"نوکیا[-\s]*(\d+)", "Nokia "),
            (@"lumia[-\s]*(\d+)", "Lumia "),
        },
        ["OnePlus"] = new[]
        {
            (@"oneplus[-\s]*(\d{1,2}[-\s]*(?:t|pro|r)?)", "OnePlus "),
            (@"one[-\s]*plus[-\s]*(\d{1,2}[-\s]*(?:t|pro)?)", "OnePlus "),
        },
        ["Sony"] = new[]
        {
            (@"xperia[-\s]*([a-z]?\d*[-\s]*(?:premium|compact|plus|ultra)?)", "Xperia "),
            (@"اکسپریا[-\s]*([a-z]?\d*)", "Xperia "),
        },
        ["LG"] = new[]
        {
            (@"lg[-\s]*(v\d{1,2})", "LG "),
            (@"lg[-\s]*(g\d{1,2}[-\s]*(?:flex|pro)?)", "LG "),
            (@"lg[-\s]*(k\d{1,2})", "LG "),
            (@"lg[-\s]*(x[-\s]*(?:style|power|cam))", "LG "),
        },
        ["HTC"] = new[]
        {
            (@"htc[-\s]*(one[-\s]*(?:m\d+|a\d+|x\d*)?)", "HTC "),
            (@"htc[-\s]*(u[-\s]*(?:ultra|play|\d+)?)", "HTC "),
            (@"htc[-\s]*(desire[-\s]*\d+[-\s]*(?:pro)?)", "HTC "),
            (@"htc[-\s]*(\d+)", "HTC "),
        },
        ["Asus"] = new[]
        {
            (@"zenfone[-\s]*(\d+[-\s]*(?:max|ultra|laser|selfie|ar|zoom)?[-\s]*(?:pro)?)", "ZenFone "),
            (@"ایسوس[-\s]*زنفون[-\s]*(\d+)", "ZenFone "),
        },
        ["Motorola"] = new[]
        {
            (@"moto[-\s]*([gxez][-\s]*\d*[-\s]*(?:plus|play|power)?)", "Moto "),
            (@"motorola[-\s]*([gxez][-\s]*\d*)", "Moto "),
        },
        ["Realme"] = new[]
        {
            (@"realme[-\s]*(\d{1,2}[-\s]*(?:pro[-\s]*plus|pro|i)?)", "Realme "),
            (@"realme[-\s]*(gt[-\s]*\d*[-\s]*(?:neo|master)?)", "Realme "),
            (@"realme[-\s]*(c\d{1,2})", "Realme "),
        },
        ["Nothing"] = new[]
        {
            (@"nothing[-\s]*(phone[-\s]*\d*[-\s]*(?:a)?)", "Nothing "),
        },
        ["Google"] = new[]
        {
            (@"pixel[-\s]*(\d[-\s]*(?:a|xl|pro)?)", "Pixel "),
        },
    };

    #endregion

    #region Public Methods

    /// <summary>
    /// Indexes products from a sitemap file containing URLs.
    /// </summary>
    public NineteenKalaReferenceIndex IndexFromSitemapFile(string sitemapFilePath)
    {
        var index = new NineteenKalaReferenceIndex();

        if (!File.Exists(sitemapFilePath))
        {
            Console.WriteLine($"Sitemap file not found: {sitemapFilePath}");
            return index;
        }

        var lines = File.ReadAllLines(sitemapFilePath);
        Console.WriteLine($"Processing {lines.Length} URLs from sitemap...");

        foreach (var line in lines)
        {
            var url = line.Trim();
            if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("https://www.19kala.com/"))
                continue;

            var product = ExtractProductFromUrl(url);
            if (product != null)
            {
                index.Products.Add(product);
            }
        }

        index.BuildIndexes();
        Console.WriteLine($"Indexed {index.TotalProducts} products");
        Console.WriteLine($"Brands found: {index.ByBrand.Count}");
        Console.WriteLine($"Categories found: {index.ByCategory.Count}");
        Console.WriteLine($"Models found: {index.ByModel.Count}");

        // Show category breakdown
        Console.WriteLine("\nCategory breakdown:");
        foreach (var (cat, products) in index.ByCategory.OrderByDescending(x => x.Value.Count))
        {
            Console.WriteLine($"  {cat}: {products.Count} products");
        }

        return index;
    }

    /// <summary>
    /// Saves the index to a JSON file.
    /// </summary>
    public async Task SaveIndexAsync(NineteenKalaReferenceIndex index, string outputPath)
    {
        var json = JsonSerializer.Serialize(index, JsonOptions);
        await File.WriteAllTextAsync(outputPath, json);
        Console.WriteLine($"Index saved to: {outputPath}");
    }

    /// <summary>
    /// Loads the index from a JSON file.
    /// </summary>
    public async Task<NineteenKalaReferenceIndex?> LoadIndexAsync(string indexPath)
    {
        if (!File.Exists(indexPath))
            return null;

        var json = await File.ReadAllTextAsync(indexPath);
        var index = JsonSerializer.Deserialize<NineteenKalaReferenceIndex>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        index?.BuildIndexes();
        return index;
    }

    #endregion

    #region Private Methods

    private NineteenKalaReferenceProduct? ExtractProductFromUrl(string url)
    {
        // Extract slug from URL
        var uri = new Uri(url);
        var slug = uri.AbsolutePath.TrimStart('/').TrimEnd('/');

        // Remove .html extension if present
        if (slug.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
            slug = slug[..^5];
        if (slug.EndsWith(".htm", StringComparison.OrdinalIgnoreCase))
            slug = slug[..^4];

        // Skip non-product URLs
        if (string.IsNullOrWhiteSpace(slug) ||
            slug.Contains('/') ||
            slug.Equals("tracking", StringComparison.OrdinalIgnoreCase) ||
            slug.Equals("pools", StringComparison.OrdinalIgnoreCase) ||
            slug.Equals("All-Category", StringComparison.OrdinalIgnoreCase))
            return null;

        var product = new NineteenKalaReferenceProduct
        {
            Url = url,
            Slug = slug,
            IndexedAt = DateTime.UtcNow
        };

        // Decode URL-encoded characters and normalize
        var decodedSlug = Uri.UnescapeDataString(slug);

        // Extract Persian and English parts
        ExtractTitles(product, decodedSlug);

        // Extract brand (must be before category for proper detection)
        ExtractBrand(product, decodedSlug);

        // Extract category
        ExtractCategory(product, decodedSlug);

        // Extract model (brand-specific patterns)
        ExtractModel(product, decodedSlug);

        // Extract storage/RAM
        ExtractSpecs(product, decodedSlug);

        // Build search tokens
        BuildSearchTokens(product, decodedSlug);

        return product;
    }

    private void ExtractTitles(NineteenKalaReferenceProduct product, string slug)
    {
        // Split by common separators
        var parts = slug.Split(new[] { '-', '_', ' ' }, StringSplitOptions.RemoveEmptyEntries);

        var persianParts = new List<string>();
        var englishParts = new List<string>();

        foreach (var part in parts)
        {
            if (ContainsPersian(part))
                persianParts.Add(part);
            else if (Regex.IsMatch(part, @"[a-zA-Z]"))
                englishParts.Add(part);
        }

        if (persianParts.Count > 0)
            product.TitleFa = string.Join(" ", persianParts);
        if (englishParts.Count > 0)
            product.TitleEn = string.Join(" ", englishParts);
    }

    private void ExtractBrand(NineteenKalaReferenceProduct product, string slug)
    {
        var lowerSlug = slug.ToLowerInvariant();

        foreach (var (brand, patterns) in BrandPatterns)
        {
            foreach (var pattern in patterns)
            {
                if (lowerSlug.Contains(pattern.ToLowerInvariant()))
                {
                    product.BrandCode = brand;
                    return;
                }
            }
        }
    }

    private void ExtractCategory(NineteenKalaReferenceProduct product, string slug)
    {
        var lowerSlug = slug.ToLowerInvariant();

        // Check category patterns (order matters - Case must be first to catch phone cases before Mobile)
        var categoryOrder = new[] { "Case", "Handsfree", "Smartwatch", "Tablet", "Laptop", "PowerBank", "Monitor", "Processor" };

        foreach (var category in categoryOrder)
        {
            if (CategoryPatterns.TryGetValue(category, out var patterns))
            {
                foreach (var pattern in patterns)
                {
                    if (lowerSlug.Contains(pattern.ToLowerInvariant()))
                    {
                        product.Category = category;
                        return;
                    }
                }
            }
        }

        // Default to Mobile for phone-like products with known phone brands
        var phoneBrands = new[] { "Samsung", "Apple", "Xiaomi", "Huawei", "Honor", "Nokia", "OnePlus",
                                   "Oppo", "Sony", "LG", "HTC", "Motorola", "Realme", "Vivo", "Nothing", "Google" };

        if (phoneBrands.Contains(product.BrandCode, StringComparer.OrdinalIgnoreCase))
        {
            // Check if it's NOT a known non-phone product
            if (!lowerSlug.Contains("buds") &&
                !lowerSlug.Contains("watch") &&
                !lowerSlug.Contains("band") &&
                !lowerSlug.Contains("airpod") &&
                !lowerSlug.Contains("tab") &&
                !lowerSlug.Contains("pad") &&
                !lowerSlug.Contains("book") &&
                !lowerSlug.Contains("قاب") &&
                !lowerSlug.Contains("کاور") &&
                !lowerSlug.Contains("case") &&
                !lowerSlug.Contains("cover") &&
                !lowerSlug.Contains("محافظ") &&
                !lowerSlug.Contains("گلس"))
            {
                product.Category = "Mobile";
            }
        }
    }

    private void ExtractModel(NineteenKalaReferenceProduct product, string slug)
    {
        var lowerSlug = slug.ToLowerInvariant();

        // Try brand-specific patterns first
        if (!string.IsNullOrEmpty(product.BrandCode) &&
            ModelPatternsByBrand.TryGetValue(product.BrandCode, out var brandPatterns))
        {
            foreach (var (pattern, prefix) in brandPatterns)
            {
                var match = Regex.Match(lowerSlug, pattern, RegexOptions.IgnoreCase);
                if (match.Success && match.Groups.Count > 1)
                {
                    var modelPart = match.Groups[1].Value
                        .Replace("-", " ")
                        .Replace("  ", " ")
                        .Trim();

                    product.Model = prefix + modelPart;
                    product.ModelNormalized = NormalizeModelForMatching(product.Model);
                    return;
                }
            }
        }

        // Generic model extraction if no brand-specific match
        var genericPatterns = new[]
        {
            @"[-\s]([a-z]\d{2,}[-\s]*(?:pro|plus|lite|ultra|max)?)",
            @"(\d{3,}[-\s]*(?:pro|plus|lite)?)",
        };

        foreach (var pattern in genericPatterns)
        {
            var match = Regex.Match(lowerSlug, pattern, RegexOptions.IgnoreCase);
            if (match.Success && match.Groups.Count > 1)
            {
                var model = match.Groups[1].Value
                    .Replace("-", " ")
                    .Replace("  ", " ")
                    .Trim();
                product.Model = model;
                product.ModelNormalized = NormalizeModelForMatching(model);
                return;
            }
        }
    }

    private void ExtractSpecs(NineteenKalaReferenceProduct product, string slug)
    {
        // Storage patterns - be more specific to avoid false matches
        var storagePatterns = new[]
        {
            @"[-\s](\d{2,4})[-\s]*(?:gb|گیگابایت)(?:[-\s]|$)",
            @"[-\s](\d{2,4})[-\s]+\d{1,2}[-\s]*(?:gb|گیگ)",  // 128-8-gb pattern
        };

        foreach (var pattern in storagePatterns)
        {
            var storageMatch = Regex.Match(slug, pattern, RegexOptions.IgnoreCase);
            if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var storage))
            {
                if (storage >= 16 && storage <= 2048)
                {
                    product.StorageGb = storage;
                    break;
                }
            }
        }

        // RAM patterns
        var ramPatterns = new[]
        {
            @"(\d{1,2})[-\s]*gb[-\s]*ram",
            @"ram[-\s]*(\d{1,2})[-\s]*gb",
            @"\d{2,4}[-\s]+(\d{1,2})[-\s]*gb",  // 128-8-gb means 8GB RAM
        };

        foreach (var pattern in ramPatterns)
        {
            var ramMatch = Regex.Match(slug, pattern, RegexOptions.IgnoreCase);
            if (ramMatch.Success && int.TryParse(ramMatch.Groups[1].Value, out var ram))
            {
                if (ram >= 1 && ram <= 24)
                {
                    product.RamGb = ram;
                    break;
                }
            }
        }
    }

    private void BuildSearchTokens(NineteenKalaReferenceProduct product, string slug)
    {
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Add slug parts
        var parts = Regex.Split(slug, @"[-_\s\.]+");
        foreach (var part in parts)
        {
            if (part.Length >= 2)
            {
                tokens.Add(NormalizeToken(part));
            }
        }

        // Add brand
        if (!string.IsNullOrEmpty(product.BrandCode))
            tokens.Add(product.BrandCode.ToLowerInvariant());

        // Add category
        if (!string.IsNullOrEmpty(product.Category))
            tokens.Add(product.Category.ToLowerInvariant());

        // Add model and normalized model
        if (!string.IsNullOrEmpty(product.Model))
        {
            tokens.Add(NormalizeToken(product.Model));
        }
        if (!string.IsNullOrEmpty(product.ModelNormalized))
        {
            tokens.Add(product.ModelNormalized);
        }

        // Add storage
        if (product.StorageGb.HasValue)
            tokens.Add($"{product.StorageGb}gb");

        product.SearchTokens = tokens.ToList();
    }

    private static string NormalizeToken(string token)
    {
        return Regex.Replace(token.ToLowerInvariant(), @"[^a-z0-9\u0600-\u06FF]", "");
    }

    private static string NormalizeModelForMatching(string model)
    {
        // Remove all non-alphanumeric, convert to lowercase
        return Regex.Replace(model.ToLowerInvariant(), @"[^a-z0-9]", "");
    }

    private static bool ContainsPersian(string text)
    {
        return Regex.IsMatch(text, @"[\u0600-\u06FF]");
    }

    #endregion
}
