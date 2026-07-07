using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Domains.Enums;

namespace VWare.Crawler.Service.Core.AI.Indexing;

#region Mobile140 Sitemap Reference Models

/// <summary>
/// A Mobile140 product (sitemap-based) ready for matching.
/// </summary>
public class Mobile140SitemapReferenceProduct
{
    public string Url { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;

    // Extracted from URL slug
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
/// Index container for Mobile140 sitemap products.
/// </summary>
public class Mobile140SitemapReferenceIndex
{
    public List<Mobile140SitemapReferenceProduct> Products { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int TotalProducts => Products.Count;

    // Lookup indexes (built at runtime)
    [JsonIgnore]
    public Dictionary<string, List<Mobile140SitemapReferenceProduct>> ByBrand { get; private set; } = new();
    [JsonIgnore]
    public Dictionary<string, List<Mobile140SitemapReferenceProduct>> ByCategory { get; private set; } = new();
    [JsonIgnore]
    public Dictionary<string, Mobile140SitemapReferenceProduct> ByUrl { get; private set; } = new();
    [JsonIgnore]
    public Dictionary<string, List<Mobile140SitemapReferenceProduct>> ByModel { get; private set; } = new();
    [JsonIgnore]
    public Dictionary<string, List<Mobile140SitemapReferenceProduct>> ByBrandAndCategory { get; private set; } = new();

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
/// Indexes Mobile140 products from sitemap URLs.
/// URL format: https://mobile140.com/product-single/{slug}
/// </summary>
public class Mobile140SitemapReferenceIndexer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    #region Brand Patterns

    private static readonly Dictionary<string, string[]> BrandPatterns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Samsung"] = new[] { "samsung", "galaxy" },
        ["Apple"] = new[] { "apple", "iphone", "airpod", "airpods", "ipad", "macbook", "apple-watch" },
        ["Xiaomi"] = new[] { "xiaomi", "redmi", "poco", "mi-band" },
        ["Huawei"] = new[] { "huawei" },
        ["Honor"] = new[] { "honor" },
        ["Realme"] = new[] { "realme" },
        ["OnePlus"] = new[] { "oneplus", "one-plus" },
        ["Oppo"] = new[] { "oppo" },
        ["Nokia"] = new[] { "nokia" },
        ["Sony"] = new[] { "sony", "playstation", "ps5", "ps4", "dualsense", "dualshock" },
        ["Asus"] = new[] { "asus", "zenfone", "vivobook", "zenbook", "tuf", "rog" },
        ["Lenovo"] = new[] { "lenovo" },
        ["Google"] = new[] { "google", "pixel" },
        ["Nothing"] = new[] { "nothing" },
        ["Motorola"] = new[] { "motorola", "moto" },
        ["Vivo"] = new[] { "vivo" },
        ["JBL"] = new[] { "jbl" },
        ["Anker"] = new[] { "anker", "soundcore" },
        ["QCY"] = new[] { "qcy" },
        ["Haylou"] = new[] { "haylou" },
        ["Amazfit"] = new[] { "amazfit" },
        ["Microsoft"] = new[] { "microsoft", "surface", "xbox" },
        ["TCL"] = new[] { "tcl" },
        ["GreenLion"] = new[] { "green-lion", "green-line", "gree-lion" },
        ["Amaya"] = new[] { "amaya" },
        ["Porodo"] = new[] { "porodo" },
        ["Hanofer"] = new[] { "hanofer" },
        ["Enchen"] = new[] { "enchen" },
        ["Remax"] = new[] { "remax" },
        ["Hadron"] = new[] { "hadron" },
        ["Glorimi"] = new[] { "glorimi" },
        ["Blackview"] = new[] { "blackview" },
        ["Oraimo"] = new[] { "oraimo" },
        ["Baseus"] = new[] { "baseus" },
        ["Ugreen"] = new[] { "ugreen" },
        ["Havit"] = new[] { "havit" },
        ["Edifier"] = new[] { "edifier" },
        ["Tronsmart"] = new[] { "tronsmart" },
        ["70mai"] = new[] { "70mai" },
        ["Logitech"] = new[] { "logitech" },
        ["Meta"] = new[] { "meta", "oculus", "quest" },
        ["HP"] = new[] { "hp-" },
        ["Dell"] = new[] { "dell" },
        ["MSI"] = new[] { "msi" },
        ["Acer"] = new[] { "acer" },
        ["Vocal"] = new[] { "vocal" },
        ["GJBY"] = new[] { "gjby" },
        ["Otel"] = new[] { "otel" },
        ["Nintendo"] = new[] { "nintendo" },
        ["Westinghouse"] = new[] { "westinghouse" },
        ["Apacer"] = new[] { "apacer" },
    };

    #endregion

    #region Category Patterns

    private static readonly Dictionary<string, string[]> CategoryPatterns = new(StringComparer.OrdinalIgnoreCase)
    {
        // Case / Cover (must be checked FIRST - before Mobile)
        ["Case"] = new[] {
            "case", "cover", "leather-cover", "clear-view-cover", "back-panel-cover",
            "screen-protector", "glass", "protector",
            "bag", "pouch", "sleeve"
        },

        // Headphones / Earbuds / Handsfree
        ["Handsfree"] = new[] {
            "airpod", "airpods",
            "buds", "earbuds", "wireless-earbuds",
            "handsfree", "headphone", "headphones", "earphone",
            "headset", "gaming-headset", "wireless-headphone"
        },

        // Smartwatch / Wearables
        ["Smartwatch"] = new[] {
            "smartwatch", "smart-watch",
            "apple-watch",
            "galaxy-watch",
            "mi-watch",
            "band", "mi-band", "smart-band",
            "fitness"
        },

        // Tablet
        ["Tablet"] = new[] {
            "tablet", "tab-",
            "ipad",
            "galaxy-tab",
            "surface-pro"
        },

        // Laptop
        ["Laptop"] = new[] {
            "laptop",
            "notebook",
            "macbook",
            "vivobook", "zenbook", "tuf-gaming", "rog"
        },

        // Console/Gaming
        ["Gaming"] = new[] {
            "playstation", "ps5", "ps4",
            "console", "game-console",
            "xbox",
            "nintendo",
            "dualsense", "dualshock", "controller"
        },

        // TV / Display
        ["TV"] = new[] {
            "tv", "television",
            "soundbar", "sound-bar"
        },

        // PowerBank
        ["PowerBank"] = new[] {
            "powerbank", "power-bank",
            "mah-power", "mah-capacity"
        },

        // Speaker
        ["Speaker"] = new[] {
            "speaker", "bluetooth-speaker"
        },

        // Charger/Adapter/Cable
        ["Charger"] = new[] {
            "charger", "charging-adapter", "watt-charger", "car-charger",
            "adapter",
            "cable", "charging-cable", "usb-to", "type-c-to"
        },

        // Camera / Dash Cam
        ["Camera"] = new[] {
            "camera", "dash-cam", "webcam"
        },

        // Mobile (default for phones - checked last)
        ["Mobile"] = new[] {
            "mobile-phone", "phone",
            "128gb-ram", "256gb-ram", "512gb-ram", "1tb-ram",  // Storage patterns indicate phones
            "5g", "4g-lte"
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
            (@"galaxy[-\s]*(buds[-\s]*\d*[-\s]*(?:pro|plus|fe|live)?)", "Galaxy "),
            (@"galaxy[-\s]*(watch[-\s]*\d*[-\s]*(?:ultra|classic)?)", "Galaxy "),
        },
        ["Apple"] = new[]
        {
            (@"iphone[-\s]*(\d{1,2}[-\s]*(?:pro[-\s]*max|pro|plus|mini)?)", "iPhone "),
            (@"iphone[-\s]*(se[-\s]*\d*)", "iPhone "),
            (@"airpods?[-\s]*(pro[-\s]*\d*|max|\d+|4)?", "AirPods "),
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
            (@"mi[-\s]*(band[-\s]*\d+)", "Mi "),
        },
        ["Huawei"] = new[]
        {
            (@"huawei[-\s]*(p\d{1,2}[-\s]*(?:pro[-\s]*plus|pro|lite)?)", "Huawei "),
            (@"huawei[-\s]*(mate[-\s]*\d{1,2}[-\s]*(?:pro|rs|x)?)", "Huawei "),
            (@"huawei[-\s]*(nova[-\s]*\d*[-\s]*(?:plus|i|se)?)", "Huawei "),
        },
        ["Honor"] = new[]
        {
            (@"honor[-\s]*(\d{1,2}[-\s]*(?:x|pro|lite)?)", "Honor "),
            (@"honor[-\s]*(magic[-\s]*\d*[-\s]*(?:pro|lite)?)", "Honor "),
        },
        ["Nokia"] = new[]
        {
            (@"nokia[-\s]*(\d{1,4}(?:\.\d)?[-\s]*(?:plus)?)", "Nokia "),
        },
        ["OnePlus"] = new[]
        {
            (@"oneplus[-\s]*(\d{1,2}[-\s]*(?:t|pro|r)?)", "OnePlus "),
        },
        ["Sony"] = new[]
        {
            (@"playstation[-\s]*(\d+)", "PlayStation "),
            (@"ps(\d+)", "PlayStation "),
            (@"dualsense[-\s]*(edge)?", "DualSense "),
        },
        ["Nothing"] = new[]
        {
            (@"nothing[-\s]*(phone[-\s]*\d*[-\s]*(?:a)?)", "Nothing "),
        },
        ["Realme"] = new[]
        {
            (@"realme[-\s]*(\d{1,2}[-\s]*(?:pro[-\s]*plus|pro|i)?)", "Realme "),
            (@"realme[-\s]*(gt[-\s]*\d*[-\s]*(?:neo|master)?)", "Realme "),
            (@"realme[-\s]*(c\d{1,2})", "Realme "),
        },
        ["Microsoft"] = new[]
        {
            (@"xbox[-\s]*(series[-\s]*[sx]|one[-\s]*(?:s|x)?)", "Xbox "),
            (@"surface[-\s]*(pro[-\s]*\d*|go[-\s]*\d*|laptop[-\s]*\d*)", "Surface "),
        },
        ["JBL"] = new[]
        {
            (@"jbl[-\s]*(tune[-\s]*\d+[-\s]*(?:bt|tws|nc)?)", "JBL "),
            (@"jbl[-\s]*(wave[-\s]*\d+[-\s]*(?:tws|flex)?)", "JBL "),
            (@"jbl[-\s]*(live[-\s]*\d+[-\s]*(?:nc|tws)?)", "JBL "),
            (@"jbl[-\s]*(flip[-\s]*\d+|charge[-\s]*\d+|go[-\s]*\d+|partybox[-\s]*\d+)", "JBL "),
        },
        ["Anker"] = new[]
        {
            (@"soundcore[-\s]*(liberty[-\s]*\d*[-\s]*(?:pro|air)?)", "Soundcore "),
            (@"soundcore[-\s]*(life[-\s]*\w+)", "Soundcore "),
            (@"soundcore[-\s]*(p\d+\w*)", "Soundcore "),
            (@"soundcore[-\s]*(r\d+\w*[-\s]*(?:nc)?)", "Soundcore "),
            (@"anker[-\s]*(a\d+)", "Anker "),
        },
        ["Amazfit"] = new[]
        {
            (@"amazfit[-\s]*(gts[-\s]*\d*[-\s]*(?:mini)?|gtr[-\s]*\d*|bip[-\s]*\d*|t[-\s]*rex[-\s]*(?:pro)?)", "Amazfit "),
        },
        ["Blackview"] = new[]
        {
            (@"blackview[-\s]*(bv\d+[-\s]*(?:pro|plus)?)", "Blackview "),
            (@"blackview[-\s]*(a\d+[-\s]*(?:pro|plus)?)", "Blackview "),
        },
        ["GreenLion"] = new[]
        {
            (@"green[-\s]*lion[-\s]*([\w\-]+)", "Green Lion "),
        },
    };

    #endregion

    #region Public Methods

    /// <summary>
    /// Indexes products from a sitemap file containing URLs.
    /// </summary>
    public Mobile140SitemapReferenceIndex IndexFromSitemapFile(string sitemapFilePath)
    {
        var index = new Mobile140SitemapReferenceIndex();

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
            if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("https://mobile140.com/product-single/"))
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

        // Show brand breakdown
        Console.WriteLine("\nBrand breakdown (top 15):");
        foreach (var (brand, products) in index.ByBrand.OrderByDescending(x => x.Value.Count).Take(15))
        {
            Console.WriteLine($"  {brand}: {products.Count} products");
        }

        return index;
    }

    /// <summary>
    /// Saves the index to a JSON file.
    /// </summary>
    public async Task SaveIndexAsync(Mobile140SitemapReferenceIndex index, string outputPath)
    {
        var json = JsonSerializer.Serialize(index, JsonOptions);
        await File.WriteAllTextAsync(outputPath, json);
        Console.WriteLine($"Index saved to: {outputPath}");
    }

    /// <summary>
    /// Loads the index from a JSON file.
    /// </summary>
    public async Task<Mobile140SitemapReferenceIndex?> LoadIndexAsync(string indexPath)
    {
        if (!File.Exists(indexPath))
            return null;

        var json = await File.ReadAllTextAsync(indexPath);
        var index = JsonSerializer.Deserialize<Mobile140SitemapReferenceIndex>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        index?.BuildIndexes();
        return index;
    }

    #endregion

    #region Private Methods

    private Mobile140SitemapReferenceProduct? ExtractProductFromUrl(string url)
    {
        // URL format: https://mobile140.com/product-single/{slug}
        var uri = new Uri(url);
        var pathParts = uri.AbsolutePath.TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        // Expect: product-single, {slug}
        if (pathParts.Length < 2 || pathParts[0] != "product-single")
            return null;

        var slug = pathParts[1];

        // Remove any query string from slug
        if (slug.Contains('?'))
            slug = slug.Split('?')[0];

        var product = new Mobile140SitemapReferenceProduct
        {
            Url = url,
            Slug = slug,
            IndexedAt = DateTime.UtcNow
        };

        // Decode URL-encoded characters
        var decodedSlug = Uri.UnescapeDataString(slug);

        // Extract title (English - Mobile140 uses English slugs)
        ExtractTitle(product, decodedSlug);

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

    private void ExtractTitle(Mobile140SitemapReferenceProduct product, string slug)
    {
        // Convert slug to title by replacing hyphens with spaces and title-casing
        var title = slug.Replace("-", " ");
        product.TitleEn = System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(title);
    }

    private void ExtractBrand(Mobile140SitemapReferenceProduct product, string slug)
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

    private void ExtractCategory(Mobile140SitemapReferenceProduct product, string slug)
    {
        var lowerSlug = slug.ToLowerInvariant();

        // Check category patterns (order matters - Case must be first to catch phone cases before Mobile)
        var categoryOrder = new[] { "Case", "Gaming", "Handsfree", "Smartwatch", "Tablet", "Laptop", "TV", "PowerBank", "Speaker", "Camera", "Charger" };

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

        // Check for Mobile patterns last (since many products have phone-related terms)
        if (CategoryPatterns.TryGetValue("Mobile", out var mobilePatterns))
        {
            foreach (var pattern in mobilePatterns)
            {
                if (lowerSlug.Contains(pattern.ToLowerInvariant()))
                {
                    // Make sure it's not a case/accessory
                    var casePatterns = CategoryPatterns["Case"];
                    var isCase = casePatterns.Any(cp => lowerSlug.Contains(cp.ToLowerInvariant()));
                    if (!isCase)
                    {
                        product.Category = "Mobile";
                        return;
                    }
                }
            }
        }

        // Default category based on brand if still unknown
        if (string.IsNullOrEmpty(product.Category) && !string.IsNullOrEmpty(product.BrandCode))
        {
            product.Category = product.BrandCode switch
            {
                "GreenLion" or "Amaya" or "Porodo" or "Hanofer" => null, // These have mixed products
                "Sony" when lowerSlug.Contains("playstation") || lowerSlug.Contains("ps5") || lowerSlug.Contains("dualsense") => "Gaming",
                "Microsoft" when lowerSlug.Contains("xbox") => "Gaming",
                "Apple" when lowerSlug.Contains("iphone") => "Mobile",
                "Apple" when lowerSlug.Contains("airpod") => "Handsfree",
                "Apple" when lowerSlug.Contains("watch") => "Smartwatch",
                "Samsung" when lowerSlug.Contains("galaxy") && !lowerSlug.Contains("buds") && !lowerSlug.Contains("watch") => "Mobile",
                "Samsung" when lowerSlug.Contains("buds") => "Handsfree",
                "Xiaomi" when lowerSlug.Contains("redmi") || lowerSlug.Contains("poco") => "Mobile",
                _ => null
            };
        }
    }

    private void ExtractModel(Mobile140SitemapReferenceProduct product, string slug)
    {
        if (string.IsNullOrEmpty(product.BrandCode))
            return;

        var lowerSlug = slug.ToLowerInvariant();

        if (ModelPatternsByBrand.TryGetValue(product.BrandCode, out var patterns))
        {
            foreach (var (pattern, prefix) in patterns)
            {
                var match = Regex.Match(lowerSlug, pattern, RegexOptions.IgnoreCase);
                if (match.Success && match.Groups.Count > 1)
                {
                    var modelPart = match.Groups[1].Value.Trim();
                    if (!string.IsNullOrEmpty(modelPart))
                    {
                        // Clean up the model
                        modelPart = Regex.Replace(modelPart, @"[-\s]+", " ").Trim();
                        product.Model = prefix + modelPart;

                        // Normalize for matching (remove spaces, lowercase)
                        product.ModelNormalized = Regex.Replace(product.Model, @"[\s\-]+", "").ToLowerInvariant();
                        return;
                    }
                }
            }
        }
    }

    private void ExtractSpecs(Mobile140SitemapReferenceProduct product, string slug)
    {
        var lowerSlug = slug.ToLowerInvariant();

        // Storage patterns - e.g., "128gb", "256gb-ram"
        var storageMatch = Regex.Match(lowerSlug, @"(\d+)gb[-\s]*(?:ram|mobile|phone|storage)?", RegexOptions.IgnoreCase);
        if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var storage))
        {
            // Common storage sizes
            if (storage is 16 or 32 or 64 or 128 or 256 or 512 or 1024)
            {
                product.StorageGb = storage;
            }
        }

        // RAM patterns - e.g., "ram-8gb", "8gb-ram"
        var ramMatch = Regex.Match(lowerSlug, @"ram[-\s]*(\d+)(?:gb)?|(\d+)gb[-\s]*ram", RegexOptions.IgnoreCase);
        if (ramMatch.Success)
        {
            var ramStr = ramMatch.Groups[1].Success ? ramMatch.Groups[1].Value : ramMatch.Groups[2].Value;
            if (int.TryParse(ramStr, out var ram) && ram is >= 1 and <= 24)
            {
                product.RamGb = ram;
            }
        }

        // PowerBank capacity - e.g., "10000mah", "20000-mah"
        if (product.Category == "PowerBank")
        {
            var mahMatch = Regex.Match(lowerSlug, @"(\d+)[-\s]*mah", RegexOptions.IgnoreCase);
            if (mahMatch.Success && int.TryParse(mahMatch.Groups[1].Value, out var capacity))
            {
                // Store capacity in StorageGb field (reused for powerbanks)
                if (capacity is >= 1000 and <= 100000)
                {
                    product.StorageGb = capacity;
                }
            }
        }
    }

    private void BuildSearchTokens(Mobile140SitemapReferenceProduct product, string slug)
    {
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Add slug parts
        var parts = slug.Split(new[] { '-', '_', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            if (part.Length >= 2)
            {
                tokens.Add(part.ToLowerInvariant());
            }
        }

        // Add brand
        if (!string.IsNullOrEmpty(product.BrandCode))
            tokens.Add(product.BrandCode.ToLowerInvariant());

        // Add model
        if (!string.IsNullOrEmpty(product.Model))
        {
            var modelParts = product.Model.Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var part in modelParts)
            {
                if (part.Length >= 2)
                    tokens.Add(part.ToLowerInvariant());
            }
        }

        // Add normalized model
        if (!string.IsNullOrEmpty(product.ModelNormalized))
            tokens.Add(product.ModelNormalized);

        product.SearchTokens = tokens.ToList();
    }

    #endregion
}
