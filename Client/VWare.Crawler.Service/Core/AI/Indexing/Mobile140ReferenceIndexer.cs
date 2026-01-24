using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Domains.Enums;
using VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

namespace VWare.Crawler.Service.Core.AI.Indexing;

#region Mobile140 API Models

/// <summary>
/// Root response from Mobile140 ProductSearch/Category API.
/// </summary>
public class Mobile140ApiResponse
{
    [JsonPropertyName("data")]
    public Mobile140Data? Data { get; set; }
}

public class Mobile140Data
{
    [JsonPropertyName("products")]
    public Mobile140Products? Products { get; set; }
}

public class Mobile140Products
{
    [JsonPropertyName("items")]
    public List<Mobile140Product>? Items { get; set; }

    [JsonPropertyName("totalCount")]
    public int TotalCount { get; set; }

    [JsonPropertyName("totalPages")]
    public int TotalPages { get; set; }
}

public class Mobile140Product
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("slug")]
    public string Slug { get; set; } = string.Empty;

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("categoryId")]
    public int CategoryId { get; set; }

    [JsonPropertyName("categoryFullName")]
    public string? CategoryFullName { get; set; }

    [JsonPropertyName("variants")]
    public List<Mobile140Variant>? Variants { get; set; }

    [JsonPropertyName("images")]
    public List<string>? Images { get; set; }

    [JsonPropertyName("properties")]
    public List<string>? Properties { get; set; }
}

public class Mobile140Variant
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("optionId")]
    public int OptionId { get; set; }

    [JsonPropertyName("isShowPrice")]
    public bool IsShowPrice { get; set; }

    [JsonPropertyName("attributes")]
    public List<Mobile140Attribute>? Attributes { get; set; }

    [JsonPropertyName("amount")]
    public JsonElement? AmountRaw { get; set; }

    // Parsed amount - handles both numeric and string values
    [JsonIgnore]
    public long Amount => ParseAmount();

    private long ParseAmount()
    {
        if (AmountRaw == null) return 0;

        var raw = AmountRaw.Value;
        if (raw.ValueKind == JsonValueKind.Number)
        {
            return raw.GetInt64();
        }
        if (raw.ValueKind == JsonValueKind.String)
        {
            var str = raw.GetString();
            if (long.TryParse(str?.Replace(",", ""), out var parsed))
                return parsed;
        }
        return 0;
    }

    [JsonPropertyName("remain")]
    public int? Remain { get; set; }

    [JsonPropertyName("stock")]
    public string? Stock { get; set; }
}

public class Mobile140Attribute
{
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("display")]
    public string? Display { get; set; }

    [JsonPropertyName("color")]
    public string? Color { get; set; }
}

#endregion

#region Mobile140 Reference Models

/// <summary>
/// A Mobile140 product ready for matching.
/// </summary>
public class Mobile140ReferenceProduct
{
    public int ProductId { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string TitleFa { get; set; } = string.Empty;
    public string? TitleEn { get; set; }
    public string CategoryCode { get; set; } = string.Empty;
    public string? CategoryFullName { get; set; }

    // Extracted features
    public string? BrandCode { get; set; }
    public string? Model { get; set; }

    // Mobile-specific
    public int? StorageGb { get; set; }
    public int? RamGb { get; set; }
    public string? Network { get; set; }
    public string? Region { get; set; }

    // Laptop-specific
    public string? Cpu { get; set; }
    public string? Gpu { get; set; }
    public double? ScreenSizeInch { get; set; }

    // Headphone-specific
    public string? AudioDeviceKind { get; set; }
    public bool? HasANC { get; set; }

    // PowerBank-specific
    public int? CapacityMah { get; set; }

    // Smartwatch-specific
    public int? CaseSizeMm { get; set; }

    // Variants (colors/warranties in stock)
    public List<Mobile140VariantInfo> Variants { get; set; } = new();

    // Best price (lowest in-stock variant)
    public long? Price { get; set; }
    public bool HasInStock { get; set; }

    // Confidence
    public CategoryConfidence CategoryConfidence { get; set; } = CategoryConfidence.Low;
    public int ExtractionConfidence { get; set; }

    public DateTime IndexedAt { get; set; } = DateTime.UtcNow;
}

public class Mobile140VariantInfo
{
    public int VariantId { get; set; }
    public string? Color { get; set; }
    public string? ColorDisplay { get; set; }
    public string? Warranty { get; set; }
    public long Price { get; set; }
    public bool InStock { get; set; }
}

/// <summary>
/// Index container for Mobile140 products by category.
/// </summary>
public class Mobile140ReferenceIndex
{
    public string Category { get; set; } = string.Empty;
    public List<Mobile140ReferenceProduct> Products { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int TotalProducts => Products.Count;

    // Lookup indexes (built at runtime)
    [JsonIgnore]
    public Dictionary<string, List<Mobile140ReferenceProduct>> ByBrand { get; private set; } = new();
    [JsonIgnore]
    public Dictionary<string, Mobile140ReferenceProduct> ByUrl { get; private set; } = new();
    [JsonIgnore]
    public Dictionary<int, Mobile140ReferenceProduct> ByProductId { get; private set; } = new();

    public void BuildIndexes()
    {
        ByBrand = Products
            .Where(p => !string.IsNullOrEmpty(p.BrandCode))
            .GroupBy(p => p.BrandCode!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

        ByUrl = Products
            .Where(p => !string.IsNullOrEmpty(p.Url))
            .GroupBy(p => p.Url)
            .ToDictionary(g => g.Key, g => g.First());

        ByProductId = Products
            .GroupBy(p => p.ProductId)
            .ToDictionary(g => g.Key, g => g.First());
    }

    public IEnumerable<Mobile140ReferenceProduct> GetMatchableProducts()
    {
        return Products.Where(p => p.CategoryConfidence >= CategoryConfidence.Medium);
    }
}

#endregion

/// <summary>
/// Indexes Mobile140 products from API response fixtures.
/// </summary>
public class Mobile140ReferenceIndexer
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    #region Category Mapping

    private static readonly Dictionary<string, string> CategorySlugMapping = new(StringComparer.OrdinalIgnoreCase)
    {
        // Mobile phones
        ["mobile"] = "Mobile",
        ["iphone-phone"] = "Mobile",
        ["samsung-phone"] = "Mobile",
        ["xiaomi-phone"] = "Mobile",
        ["nokia-phone"] = "Mobile",
        ["realme-phone"] = "Mobile",
        ["nothing-phone"] = "Mobile",
        ["honor-phone"] = "Mobile",
        ["one-plus-phone"] = "Mobile",
        ["oppo-phone"] = "Mobile",
        ["doogee-phone"] = "Mobile",
        ["blackview-phone"] = "Mobile",

        // Headphones/Handsfree
        ["headphone-handsfree"] = "Headphone",
        ["handsfree"] = "Headphone",
        ["headphone"] = "Headphone",
        ["samsung-handsfree"] = "Headphone",
        ["apple-handsfree"] = "Headphone",
        ["xiaomi-handsfree"] = "Headphone",
        ["anker-handsfree"] = "Headphone",
        ["sony-handsfree"] = "Headphone",
        ["qcy-handsfree"] = "Headphone",
        ["haylou-handsfree"] = "Headphone",

        // Smartwatch
        ["smart-watch"] = "Smartwatch",
        ["apple-smart-watch"] = "Smartwatch",
        ["samsung-smart-watch"] = "Smartwatch",
        ["xiaomi-smart-watch"] = "Smartwatch",

        // PowerBank
        ["power-bank"] = "PowerBank",
        ["green-lion-power-bank"] = "PowerBank",

        // Laptop/Tablet
        ["laptop-tablet"] = "Laptop",
        ["lap-top"] = "Laptop",

        // Charger
        ["mobile-charger"] = "Charger",

        // Speaker
        ["speaker"] = "Speaker",

        // Console
        ["game-console"] = "Console",
        ["playstation"] = "Console",
        ["xbox"] = "Console",
        ["nintendo"] = "Console",

        // Case / Cover / Screen Protector
        ["mobile-case"] = "Case",
        ["mobile-phone-case"] = "Case",
        ["phone-case"] = "Case",
        ["cover"] = "Case",
        ["screen-protector"] = "Case",
        ["glass"] = "Case",
        ["گلس"] = "Case",
        ["قاب"] = "Case",
        ["کاور"] = "Case",
    };

    #endregion

    #region Public Methods

    /// <summary>
    /// Parses a Mobile140 API response fixture file.
    /// </summary>
    public Mobile140ApiResponse? ParseApiResponseFixture(string filePath)
    {
        if (!File.Exists(filePath))
            return null;

        var content = File.ReadAllText(filePath);

        // Find "response body:" and extract JSON
        var responseBodyMarker = "response body:";
        var jsonStartIndex = content.IndexOf(responseBodyMarker, StringComparison.OrdinalIgnoreCase);
        if (jsonStartIndex < 0)
            return null;

        jsonStartIndex += responseBodyMarker.Length;
        var jsonContent = content[jsonStartIndex..].Trim();

        // Find the JSON object
        var braceStart = jsonContent.IndexOf('{');
        if (braceStart < 0)
            return null;

        jsonContent = jsonContent[braceStart..];

        try
        {
            return JsonSerializer.Deserialize<Mobile140ApiResponse>(jsonContent, JsonOptions);
        }
        catch (JsonException ex)
        {
            Console.WriteLine($"  JSON parse error at position {ex.BytePositionInLine}: {ex.Message}");
            // Show first 200 chars of JSON for debugging
            Console.WriteLine($"  JSON preview: {jsonContent.Substring(0, Math.Min(200, jsonContent.Length))}...");
            return null;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"  Parse error: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Extracts the category from the request body of a fixture file.
    /// </summary>
    public string? ExtractCategoryFromRequestBody(string filePath)
    {
        if (!File.Exists(filePath))
            return null;

        var content = File.ReadAllText(filePath);

        // Find "request body:" section
        var requestBodyMarker = "request body:";
        var requestBodyIndex = content.IndexOf(requestBodyMarker, StringComparison.OrdinalIgnoreCase);
        if (requestBodyIndex < 0)
            return null;

        requestBodyIndex += requestBodyMarker.Length;

        // Find the end of request body (before "response:")
        var responseMarker = "response:";
        var responseIndex = content.IndexOf(responseMarker, requestBodyIndex, StringComparison.OrdinalIgnoreCase);
        if (responseIndex < 0)
            responseIndex = content.Length;

        var requestBodyContent = content.Substring(requestBodyIndex, responseIndex - requestBodyIndex).Trim();

        // Extract category from JSON
        var categoryMatch = Regex.Match(requestBodyContent, @"""category""\s*:\s*""([^""]+)""", RegexOptions.IgnoreCase);
        if (categoryMatch.Success)
            return categoryMatch.Groups[1].Value;

        return null;
    }

    /// <summary>
    /// Indexes products from a Mobile140 API response.
    /// </summary>
    public List<Mobile140ReferenceProduct> IndexApiResponse(Mobile140ApiResponse response, string categorySlug)
    {
        var products = new List<Mobile140ReferenceProduct>();

        if (response?.Data?.Products?.Items == null)
            return products;

        var categoryCode = MapCategorySlug(categorySlug);

        foreach (var item in response.Data.Products.Items)
        {
            var product = ExtractProduct(item, categoryCode);
            if (product != null)
            {
                products.Add(product);
            }
        }

        return products;
    }

    /// <summary>
    /// Indexes all fixture files from a directory.
    /// </summary>
    public Dictionary<string, Mobile140ReferenceIndex> IndexFromDirectory(string directoryPath, bool verbose = false)
    {
        var indexes = new Dictionary<string, Mobile140ReferenceIndex>(StringComparer.OrdinalIgnoreCase);

        if (!Directory.Exists(directoryPath))
        {
            if (verbose) Console.WriteLine($"Directory does not exist: {directoryPath}");
            return indexes;
        }

        // Find all API response fixture files
        var allTxtFiles = Directory.GetFiles(directoryPath, "*.txt", SearchOption.AllDirectories);
        if (verbose) Console.WriteLine($"Found {allTxtFiles.Length} .txt files in {directoryPath}");

        var fixtureFiles = allTxtFiles
            .Where(f => f.Contains("services.mobile140.com", StringComparison.OrdinalIgnoreCase) ||
                       f.Contains("ProductSearch", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (verbose) Console.WriteLine($"Filtered to {fixtureFiles.Count} API response fixtures");

        foreach (var file in fixtureFiles)
        {
            if (verbose) Console.WriteLine($"Processing: {Path.GetFileName(file)}");

            // Try to extract category from request body first, then fall back to filename
            var categorySlug = ExtractCategoryFromRequestBody(file);
            if (verbose) Console.WriteLine($"  Category from request body: {categorySlug ?? "(null)"}");

            if (string.IsNullOrEmpty(categorySlug))
            {
                categorySlug = ExtractCategoryFromFileName(file);
                if (verbose) Console.WriteLine($"  Category from filename: {categorySlug ?? "(null)"}");
            }
            if (string.IsNullOrEmpty(categorySlug))
            {
                if (verbose) Console.WriteLine($"  Skipping: no category found");
                continue;
            }

            var response = ParseApiResponseFixture(file);
            if (response == null)
            {
                if (verbose) Console.WriteLine($"  Skipping: failed to parse response");
                continue;
            }

            var products = IndexApiResponse(response, categorySlug);
            if (verbose) Console.WriteLine($"  Indexed {products.Count} products as '{categorySlug}'");

            foreach (var product in products)
            {
                if (!indexes.TryGetValue(product.CategoryCode, out var index))
                {
                    index = new Mobile140ReferenceIndex { Category = product.CategoryCode };
                    indexes[product.CategoryCode] = index;
                }
                index.Products.Add(product);
            }
        }

        // Build lookup indexes
        foreach (var index in indexes.Values)
        {
            index.BuildIndexes();
        }

        return indexes;
    }

    /// <summary>
    /// Saves indexes to a directory.
    /// </summary>
    public async Task SaveIndexesAsync(Dictionary<string, Mobile140ReferenceIndex> indexes, string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);

        foreach (var (category, index) in indexes)
        {
            var fileName = $"mobile140_{category.ToLowerInvariant()}_reference.json";
            var filePath = Path.Combine(outputDirectory, fileName);

            var json = JsonSerializer.Serialize(index, new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

            await File.WriteAllTextAsync(filePath, json);
        }
    }

    /// <summary>
    /// Loads indexes from a directory.
    /// </summary>
    public async Task<Dictionary<string, Mobile140ReferenceIndex>> LoadIndexesAsync(string directoryPath)
    {
        var indexes = new Dictionary<string, Mobile140ReferenceIndex>(StringComparer.OrdinalIgnoreCase);

        if (!Directory.Exists(directoryPath))
            return indexes;

        var files = Directory.GetFiles(directoryPath, "mobile140_*_reference.json");

        foreach (var file in files)
        {
            try
            {
                var json = await File.ReadAllTextAsync(file);
                var index = JsonSerializer.Deserialize<Mobile140ReferenceIndex>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (index != null && !string.IsNullOrEmpty(index.Category))
                {
                    index.BuildIndexes();
                    indexes[index.Category] = index;
                }
            }
            catch
            {
                // Skip invalid files
            }
        }

        return indexes;
    }

    #endregion

    #region Private Methods

    private Mobile140ReferenceProduct? ExtractProduct(Mobile140Product item, string categoryCode)
    {
        if (string.IsNullOrWhiteSpace(item.Title) || string.IsNullOrWhiteSpace(item.Slug))
            return null;

        var product = new Mobile140ReferenceProduct
        {
            ProductId = item.Id,
            Slug = item.Slug,
            Url = $"https://mobile140.com/product-single/{item.Slug}",
            TitleFa = item.Title,
            CategoryCode = categoryCode,
            CategoryFullName = item.CategoryFullName,
            IndexedAt = DateTime.UtcNow
        };

        // Extract brand and model from title
        ExtractBrandAndModel(product);

        // Extract category-specific features from title and properties
        ExtractFeatures(product, item.Properties);

        // Process variants
        if (item.Variants != null)
        {
            foreach (var variant in item.Variants)
            {
                var variantInfo = new Mobile140VariantInfo
                {
                    VariantId = variant.Id,
                    Price = variant.Amount,
                    InStock = variant.Stock?.Equals("inStock", StringComparison.OrdinalIgnoreCase) == true
                };

                if (variant.Attributes != null)
                {
                    foreach (var attr in variant.Attributes)
                    {
                        if (attr.Title?.Contains("رنگ") == true || attr.Title?.Equals("color", StringComparison.OrdinalIgnoreCase) == true)
                        {
                            variantInfo.Color = attr.Name;
                            variantInfo.ColorDisplay = attr.Display;
                        }
                        else if (attr.Title?.Contains("گارانتی") == true || attr.Title?.Contains("warranty", StringComparison.OrdinalIgnoreCase) == true)
                        {
                            variantInfo.Warranty = attr.Display ?? attr.Name;
                        }
                    }
                }

                product.Variants.Add(variantInfo);

                if (variantInfo.InStock)
                {
                    product.HasInStock = true;
                    if (!product.Price.HasValue || variantInfo.Price < product.Price)
                    {
                        product.Price = variantInfo.Price;
                    }
                }
            }
        }

        // Calculate confidence
        product.CategoryConfidence = DetermineCategoryConfidence(product);
        product.ExtractionConfidence = CalculateExtractionConfidence(product);

        return product;
    }

    private void ExtractBrandAndModel(Mobile140ReferenceProduct product)
    {
        // Combine title, slug, and categoryFullName for brand detection
        var searchText = $"{product.TitleFa} {product.Slug} {product.CategoryFullName ?? ""}";

        // Brand patterns
        var brandPatterns = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Samsung"] = new[] { "سامسونگ", "samsung", "گلکسی", "galaxy" },
            ["Apple"] = new[] { "اپل", "apple", "آیفون", "iphone", "ایرپاد", "airpod", "اپل واچ", "apple-watch" },
            ["Xiaomi"] = new[] { "شیائومی", "xiaomi", "ردمی", "redmi", "پوکو", "poco" },
            ["Huawei"] = new[] { "هواوی", "huawei" },
            ["Honor"] = new[] { "آنر", "honor" },
            ["Realme"] = new[] { "ریلمی", "realme" },
            ["OnePlus"] = new[] { "وان پلاس", "oneplus", "one plus" },
            ["Oppo"] = new[] { "اوپو", "oppo" },
            ["Nokia"] = new[] { "نوکیا", "nokia" },
            ["Sony"] = new[] { "سونی", "sony", "playstation", "پلی استیشن" },
            ["Anker"] = new[] { "انکر", "anker", "soundcore" },
            ["JBL"] = new[] { "جی بی ال", "jbl" },
            ["QCY"] = new[] { "qcy", "کیو سی وای" },
            ["Haylou"] = new[] { "هایلو", "haylou" },
            ["Lenovo"] = new[] { "لنوو", "lenovo" },
            ["Nothing"] = new[] { "ناتینگ", "nothing" },
            ["GreenLion"] = new[] { "گرین لاین", "green lion", "greenlion" },
            ["Glorimi"] = new[] { "گلوریمی", "glorimi" },
            ["Asus"] = new[] { "ایسوس", "asus" },
            ["Hanofer"] = new[] { "هانوفر", "hanofer" },
            ["Microsoft"] = new[] { "مایکروسافت", "microsoft", "xbox" },
            ["Nintendo"] = new[] { "نینتندو", "nintendo" },
        };

        foreach (var (brand, patterns) in brandPatterns)
        {
            if (patterns.Any(p => searchText.Contains(p, StringComparison.OrdinalIgnoreCase)))
            {
                product.BrandCode = brand;
                break;
            }
        }

        // Extract model patterns
        ExtractModel(product);
    }

    private void ExtractModel(Mobile140ReferenceProduct product)
    {
        var title = product.TitleFa;

        // Common model patterns
        var modelPatterns = new[]
        {
            // Samsung Galaxy
            @"Galaxy\s*(S\d+\s*(?:Ultra|Plus|\+|FE)?)",
            @"Galaxy\s*(A\d+\s*(?:s)?)",
            @"Galaxy\s*(Z\s*(?:Fold|Flip)\s*\d+)",
            @"Galaxy\s*(M\d+)",
            @"Galaxy\s*(Note\s*\d+)",
            @"Galaxy\s*(Buds\s*\d*\s*(?:Pro|Plus|FE)?)",

            // iPhone
            @"iPhone\s*(\d+\s*(?:Pro\s*Max|Pro|Plus|mini)?)",
            @"آیفون\s*(\d+\s*(?:پرو\s*مکس|پرو|پلاس|مینی)?)",

            // Apple AirPods - order matters: most specific first
            @"AirPods?\s*(Pro\s*2(?:nd)?(?:\s*Gen(?:eration)?)?)",  // AirPods Pro 2, Pro 2nd Gen
            @"AirPods?\s*(Pro)",                                    // AirPods Pro (1st gen)
            @"AirPods?\s*(Max)",                                    // AirPods Max
            @"AirPods?\s*(3(?:rd)?(?:\s*Gen(?:eration)?)?)",        // AirPods 3, 3rd Gen
            @"AirPods?\s*(2(?:nd)?(?:\s*Gen(?:eration)?)?)",        // AirPods 2, 2nd Gen
            @"ایرپاد\s*(پرو\s*۲|پرو\s*2)",                          // Persian: AirPods Pro 2
            @"ایرپاد\s*(پرو)",                                      // Persian: AirPods Pro
            @"ایرپاد\s*(مکس)",                                      // Persian: AirPods Max
            @"ایرپاد\s*(۳|3)",                                      // Persian: AirPods 3
            @"ایرپاد\s*(۲|2)",                                      // Persian: AirPods 2

            // Samsung Galaxy Buds
            @"Galaxy\s*(Buds\s*3\s*Pro)",                           // Galaxy Buds 3 Pro
            @"Galaxy\s*(Buds\s*3)",                                 // Galaxy Buds 3
            @"Galaxy\s*(Buds\s*2\s*Pro)",                           // Galaxy Buds 2 Pro
            @"Galaxy\s*(Buds\s*2)",                                 // Galaxy Buds 2
            @"Galaxy\s*(Buds\s*Pro)",                               // Galaxy Buds Pro
            @"Galaxy\s*(Buds\s*FE)",                                // Galaxy Buds FE
            @"Galaxy\s*(Buds\s*Live)",                              // Galaxy Buds Live
            @"Galaxy\s*(Buds\s*Plus|\+)",                           // Galaxy Buds Plus
            @"Galaxy\s*(Buds)",                                     // Galaxy Buds (original)

            // JBL headphones
            @"JBL\s*(Tune\s*\d+\s*(?:BT|TWS|NC)?)",                 // JBL Tune series
            @"JBL\s*(Wave\s*\d+\s*(?:TWS|Flex)?)",                  // JBL Wave series
            @"JBL\s*(Live\s*\d+\s*(?:NC|TWS)?)",                    // JBL Live series
            @"JBL\s*(Free\s*\d*)",                                  // JBL Free series

            // Sony headphones
            @"Sony\s*(WF-\d+\w*)",                                  // Sony WF-1000XM5, etc.
            @"Sony\s*(WH-\d+\w*)",                                  // Sony WH-1000XM5, etc.

            // Anker Soundcore
            @"Soundcore\s*(Liberty\s*\d*\s*(?:Pro|Air)?)",          // Soundcore Liberty
            @"Soundcore\s*(Life\s*\w+)",                            // Soundcore Life series
            @"Soundcore\s*(P\d+\w*)",                               // Soundcore P40i, etc.

            // Xiaomi/Redmi/Poco
            @"Redmi\s*(Note\s*\d+\s*(?:Pro\s*Plus|Pro\+|Pro|S)?)",
            @"Redmi\s*(\d+\s*(?:Pro|A|C)?)",
            @"Poco\s*(X\d+\s*(?:Pro|GT)?)",
            @"Poco\s*(M\d+\s*(?:Pro)?)",
            @"Poco\s*(F\d+\s*(?:Pro|GT)?)",
            @"Xiaomi\s*(\d+\s*(?:T\s*Pro|T|Ultra|Pro)?)",

            // Generic model number
            @"مدل\s+([A-Za-z0-9\-]+)",
        };

        foreach (var pattern in modelPatterns)
        {
            var match = Regex.Match(title, pattern, RegexOptions.IgnoreCase);
            if (match.Success && match.Groups.Count > 1)
            {
                product.Model = match.Groups[1].Value.Trim();
                break;
            }
        }
    }

    private void ExtractFeatures(Mobile140ReferenceProduct product, List<string>? properties)
    {
        var title = product.TitleFa;
        var allText = title + " " + string.Join(" ", properties ?? new List<string>());

        switch (product.CategoryCode)
        {
            case "Mobile":
                ExtractMobileFeatures(product, allText);
                break;
            case "Laptop":
                ExtractLaptopFeatures(product, allText);
                break;
            case "Headphone":
                ExtractHeadphoneFeatures(product, allText);
                break;
            case "PowerBank":
                ExtractPowerBankFeatures(product, allText);
                break;
            case "Smartwatch":
                ExtractSmartwatchFeatures(product, allText);
                break;
        }
    }

    private void ExtractMobileFeatures(Mobile140ReferenceProduct product, string text)
    {
        // Storage patterns - Persian format: "ظرفیت 128 گیگابایت" or "128GB" or "128 گیگ"
        var storagePatterns = new[]
        {
            @"ظرفیت\s*(\d+)\s*(?:GB|گیگ|گیگابایت)",  // ظرفیت 128 گیگابایت
            @"حافظه\s*(\d+)\s*(?:GB|گیگ|گیگابایت)",  // حافظه 128 گیگابایت
            @"(\d+)\s*(?:GB|گیگابایت)\s*(?:ظرفیت|حافظه|داخلی)",  // 128GB ظرفیت
            @"(\d+)\s*GB",  // 128GB in slug/title
            @"(\d+)\s*گیگابایت",  // 128 گیگابایت standalone
        };

        foreach (var pattern in storagePatterns)
        {
            var storageMatch = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
            if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var storage))
            {
                if (storage >= 16 && storage <= 2048)
                {
                    product.StorageGb = storage;
                    break;
                }
            }
        }

        // RAM patterns - Persian format: "رم 4 گیگابایت" or "RAM 8GB"
        var ramPatterns = new[]
        {
            @"رم\s*(\d+)\s*(?:GB|گیگ|گیگابایت)",  // رم 4 گیگابایت
            @"RAM\s*(\d+)\s*(?:GB|گیگ)?",  // RAM 8GB or RAM 8
            @"(\d+)\s*(?:GB|گیگابایت)\s*رم",  // 8GB رم
            @"ram[-_]?(\d+)(?:gb)?",  // ram-4gb or ram4gb in slug
        };

        foreach (var pattern in ramPatterns)
        {
            var ramMatch = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
            if (ramMatch.Success && int.TryParse(ramMatch.Groups[1].Value, out var ram))
            {
                if (ram >= 1 && ram <= 24)
                {
                    product.RamGb = ram;
                    break;
                }
            }
        }

        // Network
        if (text.Contains("5G", StringComparison.OrdinalIgnoreCase))
            product.Network = "5G";
        else if (text.Contains("4G", StringComparison.OrdinalIgnoreCase) || text.Contains("LTE", StringComparison.OrdinalIgnoreCase))
            product.Network = "4G";

        // Region
        if (text.Contains("ویتنام", StringComparison.OrdinalIgnoreCase) || text.Contains("vietnam", StringComparison.OrdinalIgnoreCase))
            product.Region = "Vietnam";
        else if (text.Contains("هند", StringComparison.OrdinalIgnoreCase) || text.Contains("india", StringComparison.OrdinalIgnoreCase))
            product.Region = "India";
        else if (text.Contains("چین", StringComparison.OrdinalIgnoreCase) || text.Contains("china", StringComparison.OrdinalIgnoreCase))
            product.Region = "China";
        else if (text.Contains("اروپا", StringComparison.OrdinalIgnoreCase) || text.Contains("global", StringComparison.OrdinalIgnoreCase))
            product.Region = "Global";
    }

    private void ExtractLaptopFeatures(Mobile140ReferenceProduct product, string text)
    {
        // CPU
        var cpuPatterns = new[] { @"(Core\s*i[357][-\s]\d+[A-Z]*)", @"(Ryzen\s*\d+\s*\d+[A-Z]*)", @"(M[123]\s*(?:Pro|Max)?)" };
        foreach (var pattern in cpuPatterns)
        {
            var match = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                product.Cpu = match.Groups[1].Value;
                break;
            }
        }

        // RAM
        var ramMatch = Regex.Match(text, @"(\d+)\s*(?:GB|گیگ)\s*(?:رم|RAM)", RegexOptions.IgnoreCase);
        if (ramMatch.Success && int.TryParse(ramMatch.Groups[1].Value, out var ram))
            product.RamGb = ram;

        // Storage
        var storageMatch = Regex.Match(text, @"(\d+)\s*(?:GB|TB|گیگ|ترا)\s*(?:SSD|HDD|حافظه)", RegexOptions.IgnoreCase);
        if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var storage))
            product.StorageGb = text.Contains("TB", StringComparison.OrdinalIgnoreCase) ? storage * 1024 : storage;

        // Screen size
        var screenMatch = Regex.Match(text, @"(\d+(?:\.\d+)?)\s*(?:اینچ|inch|"")", RegexOptions.IgnoreCase);
        if (screenMatch.Success && double.TryParse(screenMatch.Groups[1].Value, out var screen))
            product.ScreenSizeInch = screen;
    }

    private void ExtractHeadphoneFeatures(Mobile140ReferenceProduct product, string text)
    {
        // Device kind
        if (text.Contains("ایرپاد", StringComparison.OrdinalIgnoreCase) || text.Contains("airpod", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("TWS", StringComparison.OrdinalIgnoreCase) || text.Contains("بی سیم", StringComparison.OrdinalIgnoreCase))
            product.AudioDeviceKind = "TWS";
        else if (text.Contains("هدفون", StringComparison.OrdinalIgnoreCase) || text.Contains("headphone", StringComparison.OrdinalIgnoreCase))
            product.AudioDeviceKind = "Headphone";
        else
            product.AudioDeviceKind = "Earphone";

        // ANC
        product.HasANC = text.Contains("ANC", StringComparison.OrdinalIgnoreCase) ||
                        text.Contains("نویز کنسلینگ", StringComparison.OrdinalIgnoreCase) ||
                        text.Contains("noise cancel", StringComparison.OrdinalIgnoreCase);
    }

    private void ExtractPowerBankFeatures(Mobile140ReferenceProduct product, string text)
    {
        // Capacity
        var capacityMatch = Regex.Match(text, @"(\d+)\s*(?:mAh|میلی آمپر|میلی‌آمپر)", RegexOptions.IgnoreCase);
        if (capacityMatch.Success && int.TryParse(capacityMatch.Groups[1].Value, out var capacity))
            product.CapacityMah = capacity;
    }

    private void ExtractSmartwatchFeatures(Mobile140ReferenceProduct product, string text)
    {
        // Case size
        var sizeMatch = Regex.Match(text, @"(\d+)\s*(?:mm|میلیمتر|میلی‌متر)", RegexOptions.IgnoreCase);
        if (sizeMatch.Success && int.TryParse(sizeMatch.Groups[1].Value, out var size))
        {
            if (size >= 30 && size <= 60)
                product.CaseSizeMm = size;
        }
    }

    private string MapCategorySlug(string categorySlug)
    {
        // Clean the slug
        var cleaned = categorySlug
            .Replace("category-", "")
            .Replace("product-search-", "")
            .Trim();

        if (CategorySlugMapping.TryGetValue(cleaned, out var category))
            return category;

        // Try partial match
        foreach (var (slug, cat) in CategorySlugMapping)
        {
            if (cleaned.Contains(slug, StringComparison.OrdinalIgnoreCase))
                return cat;
        }

        return "Unknown";
    }

    private string? ExtractCategoryFromFileName(string filePath)
    {
        var fileName = Path.GetFileNameWithoutExtension(filePath).ToLowerInvariant();

        // Try to find category pattern in filename
        var match = Regex.Match(fileName, @"category[_-]?([a-z0-9-]+)", RegexOptions.IgnoreCase);
        if (match.Success)
            return match.Groups[1].Value;

        // Check for ProductSearch in path
        if (fileName.Contains("productsearch", StringComparison.OrdinalIgnoreCase))
        {
            // Default to mobile if category not specified
            return "mobile";
        }

        return null;
    }

    private CategoryConfidence DetermineCategoryConfidence(Mobile140ReferenceProduct product)
    {
        if (string.IsNullOrEmpty(product.CategoryCode) || product.CategoryCode == "Unknown")
            return CategoryConfidence.Low;

        var hasFeatures = product.CategoryCode switch
        {
            "Mobile" => product.StorageGb.HasValue || product.RamGb.HasValue,
            "Laptop" => product.Cpu != null || product.RamGb.HasValue,
            "Headphone" => product.AudioDeviceKind != null,
            "PowerBank" => product.CapacityMah.HasValue,
            "Smartwatch" => product.CaseSizeMm.HasValue || !string.IsNullOrEmpty(product.BrandCode),
            _ => !string.IsNullOrEmpty(product.BrandCode)
        };

        if (!string.IsNullOrEmpty(product.BrandCode) && hasFeatures)
            return CategoryConfidence.High;
        if (!string.IsNullOrEmpty(product.BrandCode) || hasFeatures)
            return CategoryConfidence.Medium;

        return CategoryConfidence.Low;
    }

    private int CalculateExtractionConfidence(Mobile140ReferenceProduct product)
    {
        int confidence = 0;

        if (!string.IsNullOrEmpty(product.BrandCode)) confidence += 25;
        if (!string.IsNullOrEmpty(product.Model)) confidence += 25;
        if (product.StorageGb.HasValue) confidence += 15;
        if (product.RamGb.HasValue) confidence += 10;
        if (!string.IsNullOrEmpty(product.Network)) confidence += 5;
        if (product.HasInStock) confidence += 10;
        if (product.Variants.Count > 0) confidence += 10;

        return Math.Min(confidence, 100);
    }

    #endregion
}
