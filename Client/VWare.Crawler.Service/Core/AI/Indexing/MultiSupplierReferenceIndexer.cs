using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Domains.Enums;

namespace VWare.Crawler.Service.Core.AI.Indexing;

#region Multi-Supplier Reference Models

/// <summary>
/// A supplier product ready for matching (works for Kalatik, Kalamik, Lipak, GooshiOnline).
/// </summary>
public class MultiSupplierProduct
{
    public string Url { get; set; } = string.Empty;
    public string ProductId { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public Shop Shop { get; set; }

    public string? TitleFa { get; set; }
    public string? TitleEn { get; set; }
    public string? BrandCode { get; set; }
    public string? Category { get; set; }
    public string? Model { get; set; }
    public string? ModelNormalized { get; set; }

    public int? StorageGb { get; set; }
    public int? RamGb { get; set; }

    /// <summary>
    /// Indicates if this product is from a third-party/knockoff brand (e.g., Zilot, Hoco).
    /// </summary>
    public bool IsThirdPartyBrand { get; set; }

    public List<string> SearchTokens { get; set; } = new();
    public DateTime IndexedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Index container for supplier products.
/// </summary>
public class MultiSupplierIndex
{
    public Shop Shop { get; set; }
    public List<MultiSupplierProduct> Products { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int TotalProducts => Products.Count;

    [JsonIgnore]
    public Dictionary<string, List<MultiSupplierProduct>> ByBrand { get; private set; } = new();
    [JsonIgnore]
    public Dictionary<string, List<MultiSupplierProduct>> ByCategory { get; private set; } = new();
    [JsonIgnore]
    public Dictionary<string, MultiSupplierProduct> ByUrl { get; private set; } = new();
    [JsonIgnore]
    public Dictionary<string, List<MultiSupplierProduct>> ByModel { get; private set; } = new();
    [JsonIgnore]
    public Dictionary<string, List<MultiSupplierProduct>> ByBrandAndCategory { get; private set; } = new();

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

public class MultiSupplierMatchResult
{
    public string Url { get; set; } = string.Empty;
    public double Score { get; set; }
    public string ProductId { get; set; } = string.Empty;
    public string ProductSlug { get; set; } = string.Empty;
}

#endregion

/// <summary>
/// Indexes products from multiple suppliers (Kalatik, Kalamik, Lipak, GooshiOnline).
/// </summary>
public class MultiSupplierReferenceIndexer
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
        ["Apple"] = new[] { "اپل", "apple", "آیفون", "iphone", "ایرپاد", "airpod", "اپل-واچ", "apple-watch", "مک-بوک", "macbook" },
        ["Xiaomi"] = new[] { "شیائومی", "xiaomi", "ردمی", "redmi", "پوکو", "poco", "می-بند", "mi-band", "میبرو", "mibro" },
        ["Huawei"] = new[] { "هوآوی", "هواوی", "huawei" },
        ["Honor"] = new[] { "آنر", "honor" },
        ["Realme"] = new[] { "ریلمی", "realme" },
        ["OnePlus"] = new[] { "وان-پلاس", "oneplus", "one-plus" },
        ["Oppo"] = new[] { "اوپو", "oppo" },
        ["Nokia"] = new[] { "نوکیا", "nokia" },
        ["Sony"] = new[] { "سونی", "sony", "اکسپریا", "xperia", "پلی-استیشن", "playstation" },
        ["LG"] = new[] { "ال-جی", "ال جی", "lg" },
        ["Asus"] = new[] { "ایسوس", "asus", "زنفون", "zenfone" },
        ["Lenovo"] = new[] { "لنوو", "lenovo" },
        ["Google"] = new[] { "گوگل", "google", "پیکسل", "pixel" },
        ["Nothing"] = new[] { "ناتینگ", "nothing" },
        ["Motorola"] = new[] { "موتورولا", "motorola" },
        ["Vivo"] = new[] { "ویوو", "vivo" },
        ["JBL"] = new[] { "جی-بی-ال", "jbl" },
        ["Anker"] = new[] { "انکر", "anker", "soundcore" },
        ["QCY"] = new[] { "کیو-سی-وای", "qcy" },
        ["Haylou"] = new[] { "هایلو", "haylou" },
        ["Amazfit"] = new[] { "امیزفیت", "amazfit" },
        ["Mibro"] = new[] { "میبرو", "mibro" },
        ["GreenLion"] = new[] { "گرین-لاین", "green-lion", "greenlion", "گرین لاین" },
        ["Kieslect"] = new[] { "کیسلکت", "kieslect" },
        ["Baseus"] = new[] { "باسئوس", "baseus" },
        ["Glorimi"] = new[] { "گلوریمی", "glorimi" },
        ["iMiki"] = new[] { "آی-میکی", "ایمیکی", "imiki", "i-miki" },
        ["Promate"] = new[] { "پرومیت", "promate" },
        ["Skmei"] = new[] { "اسکمی", "skmei" },
        ["Joyroom"] = new[] { "جوی-روم", "joyroom" },
        ["Sventi"] = new[] { "سوِنتی-می", "سونتی-می", "sventi", "seventy" },
        ["Borofone"] = new[] { "بروفون", "borofone" },
        ["Haynoteco"] = new[] { "هاینوتکو", "haynoteco", "hynoteco" },
        ["Ugreen"] = new[] { "یوگرین", "ugreen" },
        ["Hiska"] = new[] { "هیسکا", "hiska" },
        ["Oraimo"] = new[] { "اورایمو", "oraimo" },
        ["Remax"] = new[] { "ریمکس", "remax" },
        ["Tronsmart"] = new[] { "ترونسمارت", "tronsmart" },
        ["Soundpeats"] = new[] { "ساندپیتس", "soundpeats" },
        ["Edifier"] = new[] { "ادیفایر", "edifier" },
        ["Havit"] = new[] { "هویت", "havit" },
        ["Coolpad"] = new[] { "کولپد", "coolpad", "coolcold" },
    };

    /// <summary>
    /// Third-party/knockoff brands that should not match main brand products.
    /// These are brands that make similar-looking products (e.g., "Zilot AirPods").
    /// </summary>
    private static readonly HashSet<string> ThirdPartyBrands = new(StringComparer.OrdinalIgnoreCase)
    {
        "Zilot", "زیلوت",
        "Hoco", "هوکو",
        "Awei", "آوی",
        "Lenyes", "لنیس",
        "Yesido", "یسیدو",
        "WK", "دبلیو-کی",
        "Koluman", "کلومن",
        "Proda", "پرودا",
        "Earldom", "ارلدام",
        "Tsco", "تسکو",
        "Xp", "ایکس-پی",
    };

    #endregion

    #region Category Patterns

    private static readonly Dictionary<string, string[]> CategoryPatterns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Case"] = new[] { "قاب", "کاور", "case", "cover", "محافظ", "گلس", "glass" },
        ["Handsfree"] = new[] { "airpod", "ایرپاد", "buds", "بادز", "هندزفری", "handsfree", "هدفون", "headphone", "earphone", "هدست", "headset", "ایرفون" },
        ["Smartwatch"] = new[] { "ساعت-هوشمند", "ساعت هوشمند", "smartwatch", "smart-watch", "apple-watch", "اپل-واچ", "galaxy-watch", "می-واچ", "مچ-بند", "مچ بند", "mi-band" },
        ["Tablet"] = new[] { "tablet", "تبلت", "tab", "ipad", "آیپد", "galaxy-tab" },
        ["Laptop"] = new[] { "laptop", "لپ-تاپ", "لپ تاپ", "لپتاپ", "notebook", "macbook", "مک-بوک", "مک بوک" },
        ["Gaming"] = new[] { "پلی-استیشن", "پلی استیشن", "playstation", "ps5", "ps4", "کنسول", "console", "xbox", "nintendo" },
        ["PowerBank"] = new[] { "powerbank", "پاوربانک", "power-bank", "شارژر-همراه", "شارژر همراه" },
        ["Speaker"] = new[] { "اسپیکر", "speaker", "بلندگو", "بلوتوثی", "بلندگو بلوتوثی" },
        ["Charger"] = new[] { "شارژر", "charger", "آداپتور", "adapter", "شارژر موبایل", "شارژر تبلت" },
        ["Cable"] = new[] { "کابل", "cable", "تبدیل", "مبدل", "converter" },
        ["Mobile"] = new[] { "phone", "فون", "موبایل", "mobile", "گوشی", "smartphone" }
    };

    #endregion

    #region Model Patterns

    private static readonly Dictionary<string, (string Pattern, string Prefix)[]> ModelPatternsByBrand = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Samsung"] = new[]
        {
            (@"galaxy[-\s]*(s\d{1,2}[-\s]*(?:ultra|plus|\+|fe|edge)?)", "Galaxy "),
            (@"galaxy[-\s]*(a\d{1,2}[-\s]*s?)", "Galaxy "),
            (@"galaxy[-\s]*(z[-\s]*(?:fold|flip)[-\s]*\d+)", "Galaxy "),
            (@"galaxy[-\s]*(m\d{1,2})", "Galaxy "),
            (@"galaxy[-\s]*(buds[-\s]*\d*[-\s]*(?:pro|plus|fe|live|core)?)", "Galaxy "),
            (@"گلکسی[-\s]*(s\d{1,2}[-\s]*(?:اولترا|پلاس|fe)?)", "Galaxy "),
            (@"گلکسی[-\s]*(a\d{1,2})", "Galaxy "),
        },
        ["Apple"] = new[]
        {
            (@"iphone[-\s]*(\d{1,2}[-\s]*(?:pro[-\s]*max|pro|plus|mini)?)", "iPhone "),
            (@"آیفون[-\s]*(\d{1,2}[-\s]*(?:پرو[-\s]*مکس|پرو|پلاس|مینی)?)", "iPhone "),
            (@"airpods?[-\s]*pro[-\s]*(\d+)(?:st|nd|rd|th)?[-\s]*(?:gen|generation)?", "AirPods Pro "),
            (@"airpods?[-\s]*(pro[-\s]*(?:max)?)", "AirPods "),
            (@"airpods?[-\s]*max", "AirPods Max"),
            (@"airpods?[-\s]*(\d+)", "AirPods "),
            (@"ایرپاد[-\s]*(پرو[-\s]*\d*|مکس|\d+|)", "AirPods "),
            (@"ایرفون.*اپل.*airpods?[-\s]*pro[-\s]*(\d+)", "AirPods Pro "),
            (@"ایرفون.*اپل.*airpods?[-\s]*(\d+)", "AirPods "),
            (@"هدفون.*اپل.*airpods?[-\s]*(\d+)", "AirPods "),
            (@"apple[-\s]*watch[-\s]*(ultra[-\s]*\d*|se[-\s]*\d*|series[-\s]*\d+|\d+)", "Apple Watch "),
            (@"ipad[-\s]*(pro[-\s]*\d*|air[-\s]*\d*|mini[-\s]*\d*|\d+)", "iPad "),
        },
        ["Xiaomi"] = new[]
        {
            (@"redmi[-\s]*(note[-\s]*\d{1,2}[-\s]*(?:pro[-\s]*(?:plus|\+)?|pro|s|t)?)", "Redmi "),
            (@"redmi[-\s]*(\d{1,2}[-\s]*(?:pro|a|c|t)?)", "Redmi "),
            (@"poco[-\s]*([xmfc]\d{1,2}[-\s]*(?:pro|gt|neo)?)", "POCO "),
            (@"mi[-\s]*(\d{1,2}[-\s]*(?:t[-\s]*pro|t|ultra|pro|lite)?)", "Mi "),
            (@"می[-\s]*بند[-\s]*(\d+)", "Mi Band "),
        },
        ["Huawei"] = new[]
        {
            (@"huawei[-\s]*(p\d{1,2}[-\s]*(?:pro[-\s]*plus|pro|lite)?)", "Huawei "),
            (@"huawei[-\s]*(mate[-\s]*\d{1,2}[-\s]*(?:pro|rs|x)?)", "Huawei "),
            (@"huawei[-\s]*(nova[-\s]*\d*[-\s]*(?:plus|i|se)?)", "Huawei "),
        },
        ["Nokia"] = new[]
        {
            (@"nokia[-\s]*(\d{1,4}(?:\.\d)?[-\s]*(?:plus)?)", "Nokia "),
        },
        ["OnePlus"] = new[]
        {
            (@"oneplus[-\s]*(\d{1,2}[-\s]*(?:t|pro|r)?)", "OnePlus "),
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
        ["Amazfit"] = new[]
        {
            (@"amazfit[-\s]*(gts[-\s]*\d*[-\s]*(?:mini|pro|se)?)", "Amazfit "),
            (@"amazfit[-\s]*(gtr[-\s]*\d*[-\s]*(?:mini|pro|se)?)", "Amazfit "),
            (@"amazfit[-\s]*(bip[-\s]*\d*[-\s]*(?:u|s|lite|pro)?)", "Amazfit "),
            (@"amazfit[-\s]*(t-rex[-\s]*\d*[-\s]*(?:ultra|pro)?)", "Amazfit "),
            (@"amazfit[-\s]*(balance|cheetah|falcon|active|verge)", "Amazfit "),
        },
        ["Mibro"] = new[]
        {
            (@"mibro[-\s]*(lite[-\s]*\d*)", "Mibro "),
            (@"mibro[-\s]*(air|watch|color)", "Mibro "),
        },
        ["Kieslect"] = new[]
        {
            (@"kieslect[-\s]*(kr[-\s]*\d+)", "Kieslect "),
            (@"kieslect[-\s]*(ks[-\s]*\d+)", "Kieslect "),
            (@"kieslect[-\s]*(calling[-\s]*\d*)", "Kieslect "),
        },
        ["GreenLion"] = new[]
        {
            (@"green[-\s]*lion[-\s]*(smart[-\s]*watch[-\s]*\d*)", "GreenLion "),
        },
    };

    #endregion

    #region Public Methods

    /// <summary>
    /// Indexes products from a sitemap file for the specified shop.
    /// </summary>
    public MultiSupplierIndex IndexFromSitemapFile(string sitemapFilePath, Shop shop)
    {
        var index = new MultiSupplierIndex { Shop = shop };

        if (!File.Exists(sitemapFilePath))
        {
            Console.WriteLine($"Sitemap file not found: {sitemapFilePath}");
            return index;
        }

        var content = File.ReadAllText(sitemapFilePath);
        var urls = ExtractUrlsFromContent(content);
        Console.WriteLine($"Processing {urls.Count} URLs from sitemap for {shop}...");

        var urlPrefix = GetUrlPrefix(shop);

        foreach (var url in urls)
        {
            // Filter by shop URL pattern
            if (!string.IsNullOrEmpty(urlPrefix) && !url.Contains(urlPrefix))
                continue;

            var product = ExtractProductFromUrl(url, shop);
            if (product != null)
            {
                index.Products.Add(product);
            }
        }

        index.BuildIndexes();
        PrintIndexStats(index);
        return index;
    }

    /// <summary>
    /// Extracts URLs from content - handles both plain text (one URL per line) and XML sitemap format.
    /// </summary>
    private static List<string> ExtractUrlsFromContent(string content)
    {
        var urls = new List<string>();

        // Check if it's XML (contains <loc> tags)
        if (content.Contains("<loc>"))
        {
            // Extract URLs from XML <loc> tags
            var locMatches = Regex.Matches(content, @"<loc>([^<]+)</loc>");
            foreach (Match match in locMatches)
            {
                var url = match.Groups[1].Value.Trim();
                if (!string.IsNullOrWhiteSpace(url) && url.StartsWith("http"))
                {
                    // Decode URL-encoded characters
                    urls.Add(Uri.UnescapeDataString(url));
                }
            }
        }
        else
        {
            // Plain text format - one URL per line
            var lines = content.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines)
            {
                var url = line.Trim();
                if (!string.IsNullOrWhiteSpace(url) && url.StartsWith("http"))
                {
                    urls.Add(url);
                }
            }
        }

        return urls;
    }

    /// <summary>
    /// Indexes products from multiple sitemap files.
    /// </summary>
    public MultiSupplierIndex IndexFromSitemapFiles(IEnumerable<string> sitemapFilePaths, Shop shop)
    {
        var index = new MultiSupplierIndex { Shop = shop };
        var urlPrefix = GetUrlPrefix(shop);
        var existingUrls = new HashSet<string>();

        foreach (var sitemapFilePath in sitemapFilePaths)
        {
            if (!File.Exists(sitemapFilePath))
            {
                Console.WriteLine($"Sitemap file not found: {sitemapFilePath}");
                continue;
            }

            var content = File.ReadAllText(sitemapFilePath);
            var urls = ExtractUrlsFromContent(content);
            Console.WriteLine($"Processing {urls.Count} URLs from {Path.GetFileName(sitemapFilePath)}...");

            foreach (var url in urls)
            {
                if (!string.IsNullOrEmpty(urlPrefix) && !url.Contains(urlPrefix))
                    continue;

                if (existingUrls.Contains(url))
                    continue;

                var product = ExtractProductFromUrl(url, shop);
                if (product != null)
                {
                    index.Products.Add(product);
                    existingUrls.Add(url);
                }
            }
        }

        index.BuildIndexes();
        PrintIndexStats(index);
        return index;
    }

    public async Task SaveIndexAsync(MultiSupplierIndex index, string outputPath)
    {
        var json = JsonSerializer.Serialize(index, JsonOptions);
        await File.WriteAllTextAsync(outputPath, json);
        Console.WriteLine($"Index saved to: {outputPath}");
    }

    public async Task<MultiSupplierIndex?> LoadIndexAsync(string indexPath)
    {
        if (!File.Exists(indexPath))
            return null;

        var json = await File.ReadAllTextAsync(indexPath);
        var index = JsonSerializer.Deserialize<MultiSupplierIndex>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        index?.BuildIndexes();
        return index;
    }

    #endregion

    #region Private Methods

    private static string GetUrlPrefix(Shop shop) => shop switch
    {
        Shop.Kalatik => "kalatik.com/product/",
        Shop.Kalamik => "kalamik.com/fa/product/",
        Shop.Lipak => "lipak.com/categories/",
        Shop.GooshiOnline => "gooshi.online/",
        Shop.Farnaa => "farnaa.com/product/",
        Shop.TapsiShop => "tapsi.shop/product/",
        Shop.Avaneed => "avaneed.com/product/",
        Shop.Barsam => "barsamgd.com/product/",
        Shop.GooshiPlaza => "gooshiplaza.com/product/",
        Shop.GooshiShop => "gooshishop.com/gsp-",
        Shop.HamrahSeeb => "hamrahseeb.net/product/",
        Shop.TechnoLife => "technolife.com/product-",
        _ => ""
    };

    private MultiSupplierProduct? ExtractProductFromUrl(string url, Shop shop)
    {
        try
        {
            var product = shop switch
            {
                Shop.Kalatik => ExtractKalatikProduct(url),
                Shop.Kalamik => ExtractKalamikProduct(url),
                Shop.Lipak => ExtractLipakProduct(url),
                Shop.GooshiOnline => ExtractGooshiOnlineProduct(url),
                Shop.Farnaa => ExtractFarnaaProduct(url),
                Shop.TapsiShop => ExtractTapsiShopProduct(url),
                Shop.Avaneed => ExtractAvaneedProduct(url),
                Shop.Barsam => ExtractBarsamProduct(url),
                Shop.GooshiPlaza => ExtractGooshiPlazaProduct(url),
                Shop.GooshiShop => ExtractGooshiShopProduct(url),
                Shop.HamrahSeeb => ExtractHamrahSeebProduct(url),
                Shop.TechnoLife => ExtractTechnoLifeProduct(url),
                _ => null
            };

            if (product != null)
            {
                product.Shop = shop;
            }

            return product;
        }
        catch
        {
            return null;
        }
    }

    // Kalatik: https://kalatik.com/product/{id}/{persian-slug}
    private MultiSupplierProduct? ExtractKalatikProduct(string url)
    {
        var uri = new Uri(url);
        var pathParts = uri.AbsolutePath.TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (pathParts.Length < 3 || pathParts[0] != "product")
            return null;

        var productId = pathParts[1];
        var slug = Uri.UnescapeDataString(pathParts[2]);

        var product = new MultiSupplierProduct
        {
            Url = url,
            ProductId = productId,
            Slug = slug
        };

        ExtractProductInfo(product, slug);
        return product;
    }

    // Kalamik: https://www.kalamik.com/fa/product/{persian-slug}
    private MultiSupplierProduct? ExtractKalamikProduct(string url)
    {
        var uri = new Uri(url);
        var pathParts = uri.AbsolutePath.TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        // Expect: fa, product, {slug}
        if (pathParts.Length < 3 || pathParts[0] != "fa" || pathParts[1] != "product")
            return null;

        var slug = Uri.UnescapeDataString(pathParts[2]);

        var product = new MultiSupplierProduct
        {
            Url = url,
            ProductId = slug.GetHashCode().ToString(),
            Slug = slug
        };

        ExtractProductInfo(product, slug);
        return product;
    }

    // Lipak: https://lipak.com/categories/{category}/lp-{slug}/
    private MultiSupplierProduct? ExtractLipakProduct(string url)
    {
        var uri = new Uri(url);
        var pathParts = uri.AbsolutePath.TrimStart('/').TrimEnd('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        // Expect: categories, {category}, lp-{slug}
        if (pathParts.Length < 3 || pathParts[0] != "categories")
            return null;

        var category = pathParts[1];
        var slugPart = Uri.UnescapeDataString(pathParts[2]);

        // Remove lp- prefix if present
        var slug = slugPart.StartsWith("lp-") ? slugPart[3..] : slugPart;

        var product = new MultiSupplierProduct
        {
            Url = url,
            ProductId = slug.GetHashCode().ToString(),
            Slug = slug
        };

        // Map Lipak categories
        product.Category = MapLipakCategory(category);
        ExtractProductInfo(product, slug);

        return product;
    }

    // GooshiOnline: https://gooshi.online/{slug}
    private MultiSupplierProduct? ExtractGooshiOnlineProduct(string url)
    {
        var uri = new Uri(url);
        var pathParts = uri.AbsolutePath.TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (pathParts.Length < 1)
            return null;

        var slug = Uri.UnescapeDataString(pathParts[0]);

        // Skip non-product pages
        if (slug.StartsWith("category") || slug.StartsWith("tag") || slug.StartsWith("page") ||
            slug == "shop" || slug == "cart" || slug == "checkout" || slug == "my-account")
            return null;

        var product = new MultiSupplierProduct
        {
            Url = url,
            ProductId = slug.StartsWith("product-") ? slug[8..] : slug.GetHashCode().ToString(),
            Slug = slug
        };

        ExtractProductInfo(product, slug);
        return product;
    }

    // Farnaa: https://farnaa.com/product/{id}/{category}/{slug}
    private MultiSupplierProduct? ExtractFarnaaProduct(string url)
    {
        var uri = new Uri(url);
        var pathParts = uri.AbsolutePath.TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        // Expect: product, {id}, {category}, {slug}
        if (pathParts.Length < 4 || pathParts[0] != "product")
            return null;

        var productId = pathParts[1];
        var category = pathParts[2];
        var slug = Uri.UnescapeDataString(pathParts[3]);

        var product = new MultiSupplierProduct
        {
            Url = url,
            ProductId = productId,
            Slug = slug
        };

        // Map Farnaa categories
        product.Category = MapFarnaaCategory(category);
        ExtractProductInfo(product, slug);

        return product;
    }

    // TapsiShop: https://tapsi.shop/product/{id}/{slug}
    private MultiSupplierProduct? ExtractTapsiShopProduct(string url)
    {
        var uri = new Uri(url);
        var pathParts = uri.AbsolutePath.TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        // Expect: product, {id}, {slug}
        if (pathParts.Length < 3 || pathParts[0] != "product")
            return null;

        var productId = pathParts[1];
        var slug = Uri.UnescapeDataString(pathParts[2]);

        var product = new MultiSupplierProduct
        {
            Url = url,
            ProductId = productId,
            Slug = slug
        };

        ExtractProductInfo(product, slug);
        return product;
    }

    // Avaneed: https://avaneed.com/product/{slug}/
    private MultiSupplierProduct? ExtractAvaneedProduct(string url)
    {
        var uri = new Uri(url);
        var pathParts = uri.AbsolutePath.TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        // Expect: product, {slug}
        if (pathParts.Length < 2 || pathParts[0] != "product")
            return null;

        var slug = Uri.UnescapeDataString(pathParts[1]);

        var product = new MultiSupplierProduct
        {
            Url = url,
            Slug = slug
        };

        ExtractProductInfo(product, slug);
        return product;
    }

    // Barsam: https://barsamgd.com/product/{slug}/
    private MultiSupplierProduct? ExtractBarsamProduct(string url)
    {
        var uri = new Uri(url);
        var pathParts = uri.AbsolutePath.TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        // Expect: product, {slug}
        if (pathParts.Length < 2 || pathParts[0] != "product")
            return null;

        var slug = Uri.UnescapeDataString(pathParts[1]);

        var product = new MultiSupplierProduct
        {
            Url = url,
            Slug = slug
        };

        ExtractProductInfo(product, slug);
        return product;
    }

    // GooshiPlaza: https://gooshiplaza.com/product/{slug}/
    private MultiSupplierProduct? ExtractGooshiPlazaProduct(string url)
    {
        var uri = new Uri(url);
        var pathParts = uri.AbsolutePath.TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        // Expect: product, {slug}
        if (pathParts.Length < 2 || pathParts[0] != "product")
            return null;

        var slug = Uri.UnescapeDataString(pathParts[1]);

        var product = new MultiSupplierProduct
        {
            Url = url,
            Slug = slug
        };

        ExtractProductInfo(product, slug);
        return product;
    }

    // GooshiShop: https://gooshishop.com/gsp-{id}/{slug}
    private MultiSupplierProduct? ExtractGooshiShopProduct(string url)
    {
        var uri = new Uri(url);
        var pathParts = uri.AbsolutePath.TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        // Expect: gsp-{id}, {slug}
        if (pathParts.Length < 2)
            return null;

        var gspIdPart = pathParts[0];
        if (!gspIdPart.StartsWith("gsp-"))
            return null;

        var productId = gspIdPart.Substring(4); // Remove "gsp-" prefix
        var slug = Uri.UnescapeDataString(pathParts[1]);

        var product = new MultiSupplierProduct
        {
            Url = url,
            ProductId = productId,
            Slug = slug
        };

        ExtractProductInfo(product, slug);
        return product;
    }

    // HamrahSeeb: https://hamrahseeb.net/product/{slug}/
    private MultiSupplierProduct? ExtractHamrahSeebProduct(string url)
    {
        var uri = new Uri(url);
        var pathParts = uri.AbsolutePath.TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        // Expect: product, {slug}
        if (pathParts.Length < 2 || pathParts[0] != "product")
            return null;

        var slug = Uri.UnescapeDataString(pathParts[1]);

        var product = new MultiSupplierProduct
        {
            Url = url,
            Slug = slug
        };

        ExtractProductInfo(product, slug);
        return product;
    }

    // TechnoLife: https://www.technolife.com/product-{id}/{slug}
    private MultiSupplierProduct? ExtractTechnoLifeProduct(string url)
    {
        var uri = new Uri(url);
        var pathParts = uri.AbsolutePath.TrimStart('/').Split('/', StringSplitOptions.RemoveEmptyEntries);

        // Expect: product-{id}, {slug}
        if (pathParts.Length < 2)
            return null;

        var productIdPart = pathParts[0];
        if (!productIdPart.StartsWith("product-"))
            return null;

        var productId = productIdPart.Substring(8); // Remove "product-" prefix
        var slug = Uri.UnescapeDataString(pathParts[1]);

        var product = new MultiSupplierProduct
        {
            Url = url,
            ProductId = productId,
            Slug = slug
        };

        ExtractProductInfo(product, slug);
        return product;
    }

    private static string MapFarnaaCategory(string farnaaCategory) => farnaaCategory.ToLowerInvariant() switch
    {
        "mobile" => "Mobile",
        "tablet" => "Tablet",
        "laptop" => "Laptop",
        "console" => "Gaming",
        "headphone" or "handsfree" or "earphone" or "airpod" => "Handsfree",
        "smartwatch" or "watch" => "Smartwatch",
        "powerbank" => "PowerBank",
        "charger" or "adapter" => "Charger",
        "speaker" => "Speaker",
        "case" or "cover" => "Case",
        _ => farnaaCategory
    };

    private static string MapLipakCategory(string lipakCategory) => lipakCategory.ToLowerInvariant() switch
    {
        "mobile" => "Mobile",
        "tablet" => "Tablet",
        "laptop" => "Laptop",
        "console" => "Gaming",
        "headphone" or "handsfree" or "earphone" => "Handsfree",
        "smartwatch" or "watch" => "Smartwatch",
        "powerbank" => "PowerBank",
        "charger" or "adapter" => "Charger",
        "speaker" => "Speaker",
        "case" or "cover" => "Case",
        "coolpad" => "Accessory",
        _ => lipakCategory
    };

    private void ExtractProductInfo(MultiSupplierProduct product, string slug)
    {
        var decodedSlug = slug;

        // Extract titles
        ExtractTitles(product, decodedSlug);

        // Extract brand
        ExtractBrand(product, decodedSlug);

        // Extract category (if not already set)
        if (string.IsNullOrEmpty(product.Category))
            ExtractCategory(product, decodedSlug);

        // Extract model
        ExtractModel(product, decodedSlug);

        // Extract specs
        ExtractSpecs(product, decodedSlug);

        // Build search tokens
        BuildSearchTokens(product, decodedSlug);
    }

    private void ExtractTitles(MultiSupplierProduct product, string slug)
    {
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

    private void ExtractBrand(MultiSupplierProduct product, string slug)
    {
        var lowerSlug = slug.ToLowerInvariant();

        // Check for third-party/knockoff brands first
        foreach (var thirdPartyBrand in ThirdPartyBrands)
        {
            if (lowerSlug.Contains(thirdPartyBrand.ToLowerInvariant()))
            {
                product.BrandCode = thirdPartyBrand;
                product.IsThirdPartyBrand = true;
                return;
            }
        }

        // Check main brands
        foreach (var (brand, patterns) in BrandPatterns)
        {
            foreach (var pattern in patterns)
            {
                if (lowerSlug.Contains(pattern.ToLowerInvariant()))
                {
                    product.BrandCode = brand;
                    product.IsThirdPartyBrand = false;
                    return;
                }
            }
        }
    }

    private void ExtractCategory(MultiSupplierProduct product, string slug)
    {
        var lowerSlug = slug.ToLowerInvariant();

        // Check non-mobile categories first
        var categoryOrder = new[] { "Case", "Gaming", "Handsfree", "Smartwatch", "Tablet", "Laptop", "PowerBank", "Speaker", "Charger" };

        foreach (var category in categoryOrder)
        {
            if (CategoryPatterns.TryGetValue(category, out var patterns))
            {
                foreach (var pattern in patterns)
                {
                    if (lowerSlug.Contains(pattern.ToLowerInvariant()))
                    {
                        product.Category = MapPersianCategoryToEnglish(category) ?? category;
                        return;
                    }
                }
            }
        }

        // Default to Mobile for phone brands
        var phoneBrands = new[] { "Samsung", "Apple", "Xiaomi", "Huawei", "Honor", "Nokia", "OnePlus", "Oppo", "Motorola", "Realme", "Vivo", "Nothing", "Google" };

        if (phoneBrands.Contains(product.BrandCode, StringComparer.OrdinalIgnoreCase))
        {
            if (!lowerSlug.Contains("buds") && !lowerSlug.Contains("watch") && !lowerSlug.Contains("band") &&
                !lowerSlug.Contains("airpod") && !lowerSlug.Contains("tab") && !lowerSlug.Contains("pad") &&
                !lowerSlug.Contains("book") && !lowerSlug.Contains("قاب") && !lowerSlug.Contains("کاور") &&
                !lowerSlug.Contains("case") && !lowerSlug.Contains("هندزفری") && !lowerSlug.Contains("هدفون"))
            {
                product.Category = MapPersianCategoryToEnglish("Mobile") ?? "Mobile";
            }
        }
    }

    private void ExtractModel(MultiSupplierProduct product, string slug)
    {
        var lowerSlug = slug.ToLowerInvariant();

        if (!string.IsNullOrEmpty(product.BrandCode) &&
            ModelPatternsByBrand.TryGetValue(product.BrandCode, out var brandPatterns))
        {
            foreach (var (pattern, prefix) in brandPatterns)
            {
                var match = Regex.Match(lowerSlug, pattern, RegexOptions.IgnoreCase);
                if (match.Success && match.Groups.Count > 1)
                {
                    var modelPart = match.Groups[1].Value.Replace("-", " ").Replace("  ", " ").Trim();
                    product.Model = prefix + modelPart;
                    product.ModelNormalized = NormalizeModelForMatching(product.Model);
                    return;
                }
            }
        }
    }

    private void ExtractSpecs(MultiSupplierProduct product, string slug)
    {
        // Storage patterns
        var storagePatterns = new[]
        {
            @"ظرفیت[-\s]*(\d{2,4})[-\s]*(?:گیگابایت|گیگ)",
            @"[-\s](\d{2,4})[-\s]*(?:gb|گیگابایت|گیگ)(?:[-\s]|$)",
            @"(\d{2,4})[-\s]*gb[-\s]",
            @"capacity[-\s]*(\d{2,4})",
        };

        foreach (var pattern in storagePatterns)
        {
            var match = Regex.Match(slug, pattern, RegexOptions.IgnoreCase);
            if (match.Success && int.TryParse(match.Groups[1].Value, out var storage))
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
            @"رم[-\s]*(\d{1,2})[-\s]*(?:گیگابایت|گیگ)",
            @"(\d{1,2})[-\s]*gb[-\s]*ram",
            @"ram[-\s]*(\d{1,2})[-\s]*gb",
            @"ram[-\s]*(\d{1,2})",
        };

        foreach (var pattern in ramPatterns)
        {
            var match = Regex.Match(slug, pattern, RegexOptions.IgnoreCase);
            if (match.Success && int.TryParse(match.Groups[1].Value, out var ram))
            {
                if (ram >= 1 && ram <= 64)
                {
                    product.RamGb = ram;
                    break;
                }
            }
        }
    }

    private void BuildSearchTokens(MultiSupplierProduct product, string slug)
    {
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var parts = Regex.Split(slug, @"[-_\s\.]+");
        foreach (var part in parts)
        {
            if (part.Length >= 2)
            {
                tokens.Add(NormalizeToken(part));
            }
        }

        if (!string.IsNullOrEmpty(product.BrandCode))
            tokens.Add(product.BrandCode.ToLowerInvariant());

        if (!string.IsNullOrEmpty(product.Category))
            tokens.Add(product.Category.ToLowerInvariant());

        if (!string.IsNullOrEmpty(product.ModelNormalized))
            tokens.Add(product.ModelNormalized);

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
        return Regex.Replace(model.ToLowerInvariant(), @"[^a-z0-9]", "");
    }

    private static bool ContainsPersian(string text)
    {
        return Regex.IsMatch(text, @"[\u0600-\u06FF]");
    }

    private static string? MapPersianCategoryToEnglish(string? persianCategory)
    {
        if (string.IsNullOrEmpty(persianCategory))
            return null;

        var categoryMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["هدفون، هدست و هندزفری"] = "Handsfree",
            ["شارژر موبایل و تبلت"] = "Charger",
            ["پاوربانک (شارژر همراه)"] = "PowerBank",
            ["کابل و تبدیل"] = "Cable",
            ["اسپیکر (بلندگو)"] = "Speaker",
            ["ساعت هوشمند"] = "Smartwatch",
            ["تبلت"] = "Tablet",
            ["موبایل"] = "Mobile",
            ["لپ تاپ"] = "Laptop",
            ["پلی استیشن"] = "Gaming",
            ["کاور و قاب"] = "Case",
            ["USB هاب"] = "Accessory",
            ["پایه، استند و گیمبال"] = "Accessory",
            ["مبدل"] = "Cable",
            ["کابل صوتی و تصویری"] = "Cable",
            ["سایر لوازم جانبی موبایل و تبلت"] = "Accessory",
            ["میکروفون"] = "Accessory",
            ["جارو رباتیک"] = "Accessory",
            ["کالای خواب و استراحت طبی"] = "Accessory",
            ["لوازم جانبی گجت های پوشیدنی"] = "Accessory",
            ["ترازو"] = "Accessory",
            // English categories (pass through)
            ["SmartWatch"] = "Smartwatch",
            ["Mobile"] = "Mobile",
            ["Handsfree"] = "Handsfree",
            ["Tablet"] = "Tablet",
            ["Laptop"] = "Laptop",
            ["Gaming"] = "Gaming",
            ["Case"] = "Case",
            ["PowerBank"] = "PowerBank",
            ["Speaker"] = "Speaker",
            ["Charger"] = "Charger",
            ["Cable"] = "Cable",
            ["Accessory"] = "Accessory",
        };

        if (categoryMap.TryGetValue(persianCategory, out var englishCategory))
            return englishCategory;

        // If no mapping found, return original
        return persianCategory;
    }

    private void PrintIndexStats(MultiSupplierIndex index)
    {
        Console.WriteLine($"\n=== {index.Shop} Reference Index Stats ===");
        Console.WriteLine($"Total products: {index.TotalProducts}");
        Console.WriteLine($"Brands found: {index.ByBrand.Count}");
        Console.WriteLine($"Categories found: {index.ByCategory.Count}");
        Console.WriteLine($"Models found: {index.ByModel.Count}");

        if (index.ByCategory.Count > 0)
        {
            Console.WriteLine("\nCategory breakdown:");
            foreach (var (cat, products) in index.ByCategory.OrderByDescending(x => x.Value.Count).Take(10))
            {
                Console.WriteLine($"  {cat}: {products.Count} products");
            }
        }

        if (index.ByBrand.Count > 0)
        {
            Console.WriteLine("\nBrand breakdown (top 10):");
            foreach (var (brand, products) in index.ByBrand.OrderByDescending(x => x.Value.Count).Take(10))
            {
                Console.WriteLine($"  {brand}: {products.Count} products");
            }
        }
    }

    #endregion
}
