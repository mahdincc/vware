using Microsoft.Extensions.Logging;
using System.Text;

namespace VWare.Crawler.Service.CrawlerGenerator;

/// <summary>
/// Generates crawler parser code based on AI analysis results.
/// Creates production-ready parsers following VWare conventions.
/// </summary>
public sealed class CrawlerCodeGenerator
{
    private readonly ILogger<CrawlerCodeGenerator> _logger;

    public CrawlerCodeGenerator(ILogger<CrawlerCodeGenerator> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Generates parser code based on analysis results.
    /// </summary>
    public CrawlerCodeGenerationResult Generate(CrawlerAnalysisResult analysis, string shopName)
    {
        var result = new CrawlerCodeGenerationResult
        {
            ShopName = shopName,
            GeneratedAt = DateTime.UtcNow
        };

        try
        {
            var normalizedShopName = NormalizeShopName(shopName);

            // Generate parser class
            result.ParserCode = analysis.RecommendedMethod switch
            {
                RecommendedCrawlMethod.Api => GenerateApiParser(normalizedShopName, analysis),
                RecommendedCrawlMethod.JsonInHtml => GenerateJsonInHtmlParser(normalizedShopName, analysis),
                RecommendedCrawlMethod.HtmlAgilityPack => GenerateHtmlParser(normalizedShopName, analysis),
                RecommendedCrawlMethod.Selenium => GenerateSeleniumParser(normalizedShopName, analysis),
                _ => GenerateHtmlParser(normalizedShopName, analysis)
            };

            result.ParserFileName = $"{normalizedShopName}FixtureParser.cs";

            // Generate registration snippet
            result.RegistrationSnippet = GenerateRegistrationSnippet(normalizedShopName);

            // Generate test class
            result.TestCode = GenerateTestClass(normalizedShopName, analysis);
            result.TestFileName = $"{normalizedShopName}ParserTests.cs";

            result.Success = true;
            _logger.LogInformation("Generated parser code for {Shop} using {Method} method",
                shopName, analysis.RecommendedMethod);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate code for {Shop}", shopName);
            result.Error = ex.Message;
        }

        return result;
    }

    /// <summary>
    /// Saves generated code to files.
    /// </summary>
    public async Task<bool> SaveToFilesAsync(
        CrawlerCodeGenerationResult result,
        string outputDirectory,
        CancellationToken cancellationToken = default)
    {
        try
        {
            Directory.CreateDirectory(outputDirectory);

            // Save parser
            if (!string.IsNullOrEmpty(result.ParserCode))
            {
                var parserPath = Path.Combine(outputDirectory, result.ParserFileName);
                await File.WriteAllTextAsync(parserPath, result.ParserCode, cancellationToken);
                _logger.LogInformation("Saved parser to: {Path}", parserPath);
            }

            // Save test
            if (!string.IsNullOrEmpty(result.TestCode))
            {
                var testPath = Path.Combine(outputDirectory, result.TestFileName);
                await File.WriteAllTextAsync(testPath, result.TestCode, cancellationToken);
                _logger.LogInformation("Saved tests to: {Path}", testPath);
            }

            // Save registration instructions
            var instructionsPath = Path.Combine(outputDirectory, "REGISTRATION.md");
            var instructions = GenerateInstructions(result);
            await File.WriteAllTextAsync(instructionsPath, instructions, cancellationToken);
            _logger.LogInformation("Saved instructions to: {Path}", instructionsPath);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save generated code");
            return false;
        }
    }

    private static string NormalizeShopName(string shopName)
    {
        // Convert to PascalCase and remove special characters
        var normalized = new StringBuilder();
        var capitalizeNext = true;

        foreach (var c in shopName)
        {
            if (char.IsLetterOrDigit(c))
            {
                normalized.Append(capitalizeNext ? char.ToUpperInvariant(c) : c);
                capitalizeNext = false;
            }
            else
            {
                capitalizeNext = true;
            }
        }

        return normalized.ToString();
    }

    #region API Parser Template

    private string GenerateApiParser(string shopName, CrawlerAnalysisResult analysis)
    {
        var endpoint = analysis.ApiEndpoint;
        var structure = analysis.ProductStructure;

        return $@"using System.Net.Http.Json;
using System.Text.Json;
using Domains.Enums;
using Domains.ViewModels;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Shops;

/// <summary>
/// Parser for {shopName} - uses API-based extraction.
/// Generated by Crawler Generator on {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC
/// </summary>
public sealed class {shopName}FixtureParser : IShopPageParser
{{
    public Shop Shop => Shop.{shopName};

    public Task<CrawlParseResult> ParseAsync(CrawlFetchResult fetchResult, CancellationToken cancellationToken)
    {{
        var warnings = new List<string>();
        var products = new List<ProductShopViewModel>();

        if (string.IsNullOrWhiteSpace(fetchResult.RawContent))
        {{
            warnings.Add(""empty-content"");
            return Task.FromResult(CreateResult(fetchResult, products, warnings, false));
        }}

        try
        {{
            // Parse JSON response
            using var doc = JsonDocument.Parse(fetchResult.RawContent);
            var root = doc.RootElement;

            // Extract product data
            var product = ExtractProduct(root, fetchResult.Target.Url, warnings);
            if (product != null)
            {{
                products.Add(product);
            }}
        }}
        catch (JsonException ex)
        {{
            warnings.Add($""json-parse-error: {{ex.Message}}"");
        }}

        return Task.FromResult(CreateResult(fetchResult, products, warnings, products.Count > 0));
    }}

    private ProductShopViewModel? ExtractProduct(JsonElement root, string url, List<string> warnings)
    {{
        // TODO: Customize extraction based on actual API response structure
        // API endpoint pattern: {endpoint?.EndpointPattern ?? "Unknown"}

        string? title = null;
        string? sku = null;
        string? brand = null;
        decimal? price = null;
        bool isAvailable = false;

        // Try common property paths
        if (root.TryGetProperty(""data"", out var data))
        {{
            title = GetString(data, ""title"", ""name"", ""productName"");
            sku = GetString(data, ""sku"", ""partNumber"", ""code"");
            brand = GetString(data, ""brand"", ""brandName"", ""manufacturer"");
            price = GetDecimal(data, ""price"", ""finalPrice"", ""salePrice"");
            isAvailable = GetBool(data, ""available"", ""inStock"", ""isAvailable"");
        }}
        else
        {{
            title = GetString(root, ""title"", ""name"", ""productName"");
            sku = GetString(root, ""sku"", ""partNumber"", ""code"");
            brand = GetString(root, ""brand"", ""brandName"", ""manufacturer"");
            price = GetDecimal(root, ""price"", ""finalPrice"", ""salePrice"");
            isAvailable = GetBool(root, ""available"", ""inStock"", ""isAvailable"");
        }}

        if (string.IsNullOrEmpty(title))
        {{
            warnings.Add(""title-missing"");
            return null;
        }}

        if (price == null || price <= 0)
        {{
            warnings.Add(""price-missing"");
        }}

        // Apply price divisor if needed (e.g., divide by 10 for Rial to Toman)
        var finalPrice = price ?? 0;
{(structure?.NeedsPriceDivision == true ? $@"        finalPrice = finalPrice / {structure.PriceDivisor};" : "")}

        return new ProductShopViewModel
        {{
            Link = url,
            Name = title,
            Brand = brand ?? string.Empty,
            PartNumber = sku ?? string.Empty,
            Status = isAvailable ? ""in-stock"" : ""out-of-stock"",
            Seller = ""{shopName}"",
            SellerLink = ExtractBaseUrl(url),
            Price = finalPrice,
            PriceUnit = ""{structure?.Currency ?? "IRT"}""
        }};
    }}

    private static string? GetString(JsonElement element, params string[] propertyNames)
    {{
        foreach (var name in propertyNames)
        {{
            if (element.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String)
            {{
                return prop.GetString();
            }}
        }}
        return null;
    }}

    private static decimal? GetDecimal(JsonElement element, params string[] propertyNames)
    {{
        foreach (var name in propertyNames)
        {{
            if (element.TryGetProperty(name, out var prop))
            {{
                if (prop.ValueKind == JsonValueKind.Number)
                {{
                    return prop.GetDecimal();
                }}
                if (prop.ValueKind == JsonValueKind.String && decimal.TryParse(prop.GetString(), out var val))
                {{
                    return val;
                }}
            }}
        }}
        return null;
    }}

    private static bool GetBool(JsonElement element, params string[] propertyNames)
    {{
        foreach (var name in propertyNames)
        {{
            if (element.TryGetProperty(name, out var prop))
            {{
                if (prop.ValueKind == JsonValueKind.True) return true;
                if (prop.ValueKind == JsonValueKind.False) return false;
                if (prop.ValueKind == JsonValueKind.String)
                {{
                    var str = prop.GetString()?.ToLowerInvariant();
                    return str == ""true"" || str == ""1"" || str == ""yes"";
                }}
            }}
        }}
        return false;
    }}

    private static string ExtractBaseUrl(string url)
    {{
        try
        {{
            var uri = new Uri(url);
            return $""{{uri.Scheme}}://{{uri.Host}}"";
        }}
        catch
        {{
            return url;
        }}
    }}

    private static CrawlParseResult CreateResult(
        CrawlFetchResult fetchResult,
        List<ProductShopViewModel> products,
        List<string> warnings,
        bool isSuccess)
    {{
        return new CrawlParseResult
        {{
            FetchResult = fetchResult,
            Products = products,
            Warnings = warnings,
            IsSuccess = isSuccess
        }};
    }}
}}
";
    }

    #endregion

    #region JsonInHtml Parser Template

    private string GenerateJsonInHtmlParser(string shopName, CrawlerAnalysisResult analysis)
    {
        var structure = analysis.ProductStructure;
        var htmlExtraction = analysis.HtmlExtraction;

        return $@"using System.Text.Json;
using System.Text.RegularExpressions;
using Domains.Enums;
using Domains.ViewModels;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Shops;

/// <summary>
/// Parser for {shopName} - extracts JSON embedded in HTML (NextData pattern).
/// Generated by Crawler Generator on {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC
/// </summary>
public sealed class {shopName}FixtureParser : IShopPageParser
{{
    // Pattern to extract __NEXT_DATA__ JSON from script tag
    private static readonly Regex NextDataRegex = new(
        @""<script[^>]*id=[""']__NEXT_DATA__[""'][^>]*>(?<json>.*?)</script>"",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.IgnoreCase);

    // Alternative patterns for embedded JSON
    private static readonly Regex WindowDataRegex = new(
        @""window\.__(?:INITIAL_STATE__|PRELOADED_STATE__|DATA__)\s*=\s*(?<json>\{{.*?\}});?"",
        RegexOptions.Compiled | RegexOptions.Singleline);

    public Shop Shop => Shop.{shopName};

    public Task<CrawlParseResult> ParseAsync(CrawlFetchResult fetchResult, CancellationToken cancellationToken)
    {{
        var warnings = new List<string>();
        var products = new List<ProductShopViewModel>();

        if (string.IsNullOrWhiteSpace(fetchResult.RawContent))
        {{
            warnings.Add(""empty-html"");
            return Task.FromResult(CreateResult(fetchResult, products, warnings, false));
        }}

        var html = fetchResult.RawContent;

        // Try NextData extraction first
        var nextDataMatch = NextDataRegex.Match(html);
        if (nextDataMatch.Success)
        {{
            var jsonStr = nextDataMatch.Groups[""json""].Value;
            var product = ParseNextData(jsonStr, fetchResult.Target.Url, warnings);
            if (product != null)
            {{
                products.Add(product);
            }}
        }}
        else
        {{
            // Try alternative window data pattern
            var windowMatch = WindowDataRegex.Match(html);
            if (windowMatch.Success)
            {{
                var jsonStr = windowMatch.Groups[""json""].Value;
                var product = ParseWindowData(jsonStr, fetchResult.Target.Url, warnings);
                if (product != null)
                {{
                    products.Add(product);
                }}
            }}
            else
            {{
                warnings.Add(""next-data-missing"");
            }}
        }}

        return Task.FromResult(CreateResult(fetchResult, products, warnings, products.Count > 0));
    }}

    private ProductShopViewModel? ParseNextData(string jsonStr, string url, List<string> warnings)
    {{
        try
        {{
            using var doc = JsonDocument.Parse(jsonStr);
            var root = doc.RootElement;

            // Navigate to props.pageProps for NextJS apps
            if (root.TryGetProperty(""props"", out var props) &&
                props.TryGetProperty(""pageProps"", out var pageProps))
            {{
                return ExtractFromJson(pageProps, url, warnings);
            }}

            // Try direct extraction
            return ExtractFromJson(root, url, warnings);
        }}
        catch (JsonException ex)
        {{
            warnings.Add($""json-parse-error: {{ex.Message}}"");
            return null;
        }}
    }}

    private ProductShopViewModel? ParseWindowData(string jsonStr, string url, List<string> warnings)
    {{
        try
        {{
            using var doc = JsonDocument.Parse(jsonStr);
            return ExtractFromJson(doc.RootElement, url, warnings);
        }}
        catch (JsonException ex)
        {{
            warnings.Add($""json-parse-error: {{ex.Message}}"");
            return null;
        }}
    }}

    private ProductShopViewModel? ExtractFromJson(JsonElement root, string url, List<string> warnings)
    {{
        // Recursively search for product data
        var title = FindFirstString(root, ""title"", ""name"", ""productName"", ""productTitle"");
        var sku = FindFirstString(root, ""sku"", ""partNumber"", ""code"", ""productCode"");
        var brand = FindFirstString(root, ""brand"", ""brandName"", ""manufacturer"");
        var price = FindFirstNumber(root, ""price"", ""finalPrice"", ""salePrice"", ""currentPrice"");
        var available = FindFirstBool(root, ""available"", ""inStock"", ""isAvailable"");

        if (string.IsNullOrEmpty(title))
        {{
            warnings.Add(""title-missing"");
            return null;
        }}

        if (price == null || price <= 0)
        {{
            warnings.Add(""price-missing"");
        }}

        var finalPrice = price ?? 0;
{(structure?.NeedsPriceDivision == true ? $@"        finalPrice = finalPrice / {structure.PriceDivisor};" : "")}
{(structure?.UsesPersianDigits == true ? @"        // Note: Persian digits may need conversion" : "")}

        return new ProductShopViewModel
        {{
            Link = url,
            Name = title,
            Brand = brand ?? string.Empty,
            PartNumber = sku ?? string.Empty,
            Status = available ? ""in-stock"" : ""out-of-stock"",
            Seller = ""{shopName}"",
            SellerLink = ExtractBaseUrl(url),
            Price = finalPrice,
            PriceUnit = ""{structure?.Currency ?? "IRT"}""
        }};
    }}

    private static string? FindFirstString(JsonElement element, params string[] names)
    {{
        foreach (var name in names)
        {{
            var value = SearchProperty(element, name);
            if (value?.ValueKind == JsonValueKind.String)
            {{
                return value.Value.GetString();
            }}
        }}
        return null;
    }}

    private static decimal? FindFirstNumber(JsonElement element, params string[] names)
    {{
        foreach (var name in names)
        {{
            var value = SearchProperty(element, name);
            if (value?.ValueKind == JsonValueKind.Number)
            {{
                return value.Value.GetDecimal();
            }}
            if (value?.ValueKind == JsonValueKind.String)
            {{
                var str = value.Value.GetString();
                if (!string.IsNullOrEmpty(str))
                {{
                    // Handle Persian digits
                    str = ConvertPersianDigits(str);
                    str = new string(str.Where(c => char.IsDigit(c) || c == '.').ToArray());
                    if (decimal.TryParse(str, out var val))
                    {{
                        return val;
                    }}
                }}
            }}
        }}
        return null;
    }}

    private static bool FindFirstBool(JsonElement element, params string[] names)
    {{
        foreach (var name in names)
        {{
            var value = SearchProperty(element, name);
            if (value?.ValueKind == JsonValueKind.True) return true;
            if (value?.ValueKind == JsonValueKind.False) return false;
            if (value?.ValueKind == JsonValueKind.String)
            {{
                var str = value.Value.GetString()?.ToLowerInvariant();
                return str == ""true"" || str == ""1"" || str == ""yes"";
            }}
        }}
        return false;
    }}

    private static JsonElement? SearchProperty(JsonElement element, string name, int maxDepth = 5)
    {{
        if (maxDepth <= 0) return null;

        // Direct property check (case-insensitive)
        foreach (var prop in element.EnumerateObject())
        {{
            if (prop.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {{
                return prop.Value;
            }}
        }}

        // Recursive search in objects and arrays
        foreach (var prop in element.EnumerateObject())
        {{
            if (prop.Value.ValueKind == JsonValueKind.Object)
            {{
                var found = SearchProperty(prop.Value, name, maxDepth - 1);
                if (found != null) return found;
            }}
            else if (prop.Value.ValueKind == JsonValueKind.Array)
            {{
                foreach (var item in prop.Value.EnumerateArray())
                {{
                    if (item.ValueKind == JsonValueKind.Object)
                    {{
                        var found = SearchProperty(item, name, maxDepth - 1);
                        if (found != null) return found;
                    }}
                }}
            }}
        }}

        return null;
    }}

    private static string ConvertPersianDigits(string input)
    {{
        if (string.IsNullOrEmpty(input)) return input;

        var result = new char[input.Length];
        for (int i = 0; i < input.Length; i++)
        {{
            var c = input[i];
            result[i] = c switch
            {{
                >= '\u06F0' and <= '\u06F9' => (char)(c - '\u06F0' + '0'), // Persian
                >= '\u0660' and <= '\u0669' => (char)(c - '\u0660' + '0'), // Arabic
                _ => c
            }};
        }}
        return new string(result);
    }}

    private static string ExtractBaseUrl(string url)
    {{
        try
        {{
            var uri = new Uri(url);
            return $""{{uri.Scheme}}://{{uri.Host}}"";
        }}
        catch
        {{
            return url;
        }}
    }}

    private static CrawlParseResult CreateResult(
        CrawlFetchResult fetchResult,
        List<ProductShopViewModel> products,
        List<string> warnings,
        bool isSuccess)
    {{
        return new CrawlParseResult
        {{
            FetchResult = fetchResult,
            Products = products,
            Warnings = warnings,
            IsSuccess = isSuccess
        }};
    }}
}}
";
    }

    #endregion

    #region HTML Parser Template

    private string GenerateHtmlParser(string shopName, CrawlerAnalysisResult analysis)
    {
        var htmlExtraction = analysis.HtmlExtraction;
        var structure = analysis.ProductStructure;

        var priceSelectors = htmlExtraction?.PriceSelectors ?? new List<string> { ".price", "[data-price]", ".product-price" };
        var stockSelectors = htmlExtraction?.StockSelectors ?? new List<string> { ".stock", ".availability", "[data-stock]" };
        var titleSelectors = htmlExtraction?.TitleSelectors ?? new List<string> { "h1", ".product-title", "[data-title]" };

        return $@"using HtmlAgilityPack;
using Domains.Enums;
using Domains.ViewModels;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Shops;

/// <summary>
/// Parser for {shopName} - uses HtmlAgilityPack for DOM extraction.
/// Generated by Crawler Generator on {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC
/// </summary>
public sealed class {shopName}FixtureParser : IShopPageParser
{{
    // CSS selectors for product data extraction
    private static readonly string[] PriceSelectors = new[]
    {{
        {string.Join(",\n        ", priceSelectors.Select(s => $"\"{s}\""))}
    }};

    private static readonly string[] StockSelectors = new[]
    {{
        {string.Join(",\n        ", stockSelectors.Select(s => $"\"{s}\""))}
    }};

    private static readonly string[] TitleSelectors = new[]
    {{
        {string.Join(",\n        ", titleSelectors.Select(s => $"\"{s}\""))}
    }};

    public Shop Shop => Shop.{shopName};

    public Task<CrawlParseResult> ParseAsync(CrawlFetchResult fetchResult, CancellationToken cancellationToken)
    {{
        var warnings = new List<string>();
        var products = new List<ProductShopViewModel>();

        if (string.IsNullOrWhiteSpace(fetchResult.RawContent))
        {{
            warnings.Add(""empty-html"");
            return Task.FromResult(CreateResult(fetchResult, products, warnings, false));
        }}

        var doc = new HtmlDocument();
        doc.LoadHtml(fetchResult.RawContent);

        var product = ExtractProduct(doc, fetchResult.Target.Url, warnings);
        if (product != null)
        {{
            products.Add(product);
        }}

        return Task.FromResult(CreateResult(fetchResult, products, warnings, products.Count > 0));
    }}

    private ProductShopViewModel? ExtractProduct(HtmlDocument doc, string url, List<string> warnings)
    {{
        // Extract title
        var title = ExtractText(doc, TitleSelectors);
        if (string.IsNullOrEmpty(title))
        {{
            // Fallback to meta og:title or <title>
            title = doc.DocumentNode.SelectSingleNode(""//meta[@property='og:title']"")?.GetAttributeValue(""content"", null)
                ?? doc.DocumentNode.SelectSingleNode(""//title"")?.InnerText?.Trim();
        }}

        if (string.IsNullOrEmpty(title))
        {{
            warnings.Add(""title-missing"");
            return null;
        }}

        // Extract price
        var priceText = ExtractText(doc, PriceSelectors);
        var price = ParsePrice(priceText);
        if (price <= 0)
        {{
            warnings.Add(""price-missing"");
        }}

        // Apply price divisor if needed
{(structure?.NeedsPriceDivision == true ? $@"        price = price / {structure.PriceDivisor};" : "")}

        // Extract availability
        var stockText = ExtractText(doc, StockSelectors);
        var isAvailable = DetermineAvailability(doc, stockText);

        // Extract SKU from various sources
        var sku = ExtractSku(doc);

        // Extract brand
        var brand = ExtractBrand(doc);

        return new ProductShopViewModel
        {{
            Link = url,
            Name = HtmlEntity.DeEntitize(title),
            Brand = brand,
            PartNumber = sku,
            Status = isAvailable ? ""in-stock"" : ""out-of-stock"",
            Seller = ""{shopName}"",
            SellerLink = ExtractBaseUrl(url),
            Price = price,
            PriceUnit = ""{structure?.Currency ?? "IRT"}""
        }};
    }}

    private static string? ExtractText(HtmlDocument doc, string[] selectors)
    {{
        foreach (var selector in selectors)
        {{
            // Convert CSS selector to XPath (simplified)
            var xpath = CssToXPath(selector);
            var node = doc.DocumentNode.SelectSingleNode(xpath);
            if (node != null)
            {{
                var text = node.InnerText?.Trim();
                if (!string.IsNullOrEmpty(text))
                {{
                    return text;
                }}
            }}
        }}
        return null;
    }}

    private static decimal ParsePrice(string? priceText)
    {{
        if (string.IsNullOrEmpty(priceText)) return 0;

        // Convert Persian/Arabic digits
        priceText = ConvertPersianDigits(priceText);

        // Remove non-numeric characters except decimal point
        var numericOnly = new string(priceText.Where(c => char.IsDigit(c) || c == '.').ToArray());

        return decimal.TryParse(numericOnly, out var price) ? price : 0;
    }}

    private static bool DetermineAvailability(HtmlDocument doc, string? stockText)
    {{
        // Check for out-of-stock indicators
        var outOfStockPhrases = new[]
        {{
            ""ناموجود"", ""out of stock"", ""unavailable"", ""sold out"",
            ""عدم موجودی"", ""اتمام موجودی"", ""ناموجود""
        }};

        if (!string.IsNullOrEmpty(stockText))
        {{
            var lower = stockText.ToLowerInvariant();
            if (outOfStockPhrases.Any(p => lower.Contains(p.ToLowerInvariant())))
            {{
                return false;
            }}
        }}

        // Check for add-to-cart button (indicates in-stock)
        var addToCartXpaths = new[]
        {{
            ""//button[contains(@class, 'add-to-cart')]"",
            ""//button[contains(text(), 'افزودن به سبد')]"",
            ""//button[contains(text(), 'Add to')]"",
            ""//*[@data-action='add-to-cart']""
        }};

        foreach (var xpath in addToCartXpaths)
        {{
            var node = doc.DocumentNode.SelectSingleNode(xpath);
            if (node != null && !node.GetAttributeValue(""disabled"", """").Equals(""disabled"", StringComparison.OrdinalIgnoreCase))
            {{
                return true;
            }}
        }}

        // Default to in-stock if no explicit out-of-stock indicator
        return true;
    }}

    private static string ExtractSku(HtmlDocument doc)
    {{
        // Try common SKU patterns
        var skuXpaths = new[]
        {{
            ""//meta[@property='product:retailer_item_id']/@content"",
            ""//*[@itemprop='sku']"",
            ""//*[contains(@class, 'sku')]"",
            ""//*[contains(@class, 'product-code')]""
        }};

        foreach (var xpath in skuXpaths)
        {{
            var node = doc.DocumentNode.SelectSingleNode(xpath);
            if (node != null)
            {{
                var text = node.GetAttributeValue(""content"", null) ?? node.InnerText?.Trim();
                if (!string.IsNullOrEmpty(text))
                {{
                    return text;
                }}
            }}
        }}

        return string.Empty;
    }}

    private static string ExtractBrand(HtmlDocument doc)
    {{
        var brandXpaths = new[]
        {{
            ""//meta[@property='product:brand']/@content"",
            ""//*[@itemprop='brand']"",
            ""//*[contains(@class, 'brand')]"",
            ""//a[contains(@href, '/brand/')]""
        }};

        foreach (var xpath in brandXpaths)
        {{
            var node = doc.DocumentNode.SelectSingleNode(xpath);
            if (node != null)
            {{
                var text = node.GetAttributeValue(""content"", null) ?? node.InnerText?.Trim();
                if (!string.IsNullOrEmpty(text))
                {{
                    return text;
                }}
            }}
        }}

        return string.Empty;
    }}

    private static string CssToXPath(string css)
    {{
        // Simple CSS to XPath conversion for common patterns
        if (css.StartsWith("".""))
        {{
            return $""//*[contains(@class, '{{css[1..]}}')]"";
        }}
        if (css.StartsWith(""#""))
        {{
            return $""//*[@id='{{css[1..]}}']"";
        }}
        if (css.StartsWith(""["") && css.EndsWith(""]""))
        {{
            var attr = css[1..^1];
            return $""//*[@{{attr}}]"";
        }}
        return $""//{{css}}"";
    }}

    private static string ConvertPersianDigits(string input)
    {{
        if (string.IsNullOrEmpty(input)) return input;

        var result = new char[input.Length];
        for (int i = 0; i < input.Length; i++)
        {{
            var c = input[i];
            result[i] = c switch
            {{
                >= '\u06F0' and <= '\u06F9' => (char)(c - '\u06F0' + '0'),
                >= '\u0660' and <= '\u0669' => (char)(c - '\u0660' + '0'),
                _ => c
            }};
        }}
        return new string(result);
    }}

    private static string ExtractBaseUrl(string url)
    {{
        try
        {{
            var uri = new Uri(url);
            return $""{{uri.Scheme}}://{{uri.Host}}"";
        }}
        catch
        {{
            return url;
        }}
    }}

    private static CrawlParseResult CreateResult(
        CrawlFetchResult fetchResult,
        List<ProductShopViewModel> products,
        List<string> warnings,
        bool isSuccess)
    {{
        return new CrawlParseResult
        {{
            FetchResult = fetchResult,
            Products = products,
            Warnings = warnings,
            IsSuccess = isSuccess
        }};
    }}
}}
";
    }

    #endregion

    #region Selenium Parser Template

    private string GenerateSeleniumParser(string shopName, CrawlerAnalysisResult analysis)
    {
        var structure = analysis.ProductStructure;

        return $@"using Domains.Enums;
using Domains.ViewModels;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Shops;

/// <summary>
/// Parser for {shopName} - requires Selenium for JavaScript rendering.
/// Generated by Crawler Generator on {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC
///
/// NOTE: This shop requires JavaScript execution for proper rendering.
/// The parser receives pre-rendered HTML from a Selenium-based provider.
/// Anti-bot notes: {analysis.AntiBotNotes ?? "None detected"}
/// </summary>
public sealed class {shopName}FixtureParser : IShopPageParser
{{
    public Shop Shop => Shop.{shopName};

    public Task<CrawlParseResult> ParseAsync(CrawlFetchResult fetchResult, CancellationToken cancellationToken)
    {{
        var warnings = new List<string>();
        var products = new List<ProductShopViewModel>();

        if (string.IsNullOrWhiteSpace(fetchResult.RawContent))
        {{
            warnings.Add(""empty-html"");
            return Task.FromResult(CreateResult(fetchResult, products, warnings, false));
        }}

        // Note: Content should be pre-rendered by Selenium provider
        // The RawContent here is the fully rendered HTML after JS execution

        var doc = new HtmlAgilityPack.HtmlDocument();
        doc.LoadHtml(fetchResult.RawContent);

        // TODO: Implement extraction logic for {shopName}
        // This shop uses client-side rendering, so standard selectors may not work
        // until the page is fully rendered by JavaScript.

        // Common extraction patterns for SPA sites:
        // 1. Look for data attributes: data-product, data-price, etc.
        // 2. Check for JSON-LD structured data
        // 3. Look for React/Vue state in window.__INITIAL_STATE__

        var product = ExtractProduct(doc, fetchResult.Target.Url, warnings);
        if (product != null)
        {{
            products.Add(product);
        }}

        return Task.FromResult(CreateResult(fetchResult, products, warnings, products.Count > 0));
    }}

    private ProductShopViewModel? ExtractProduct(HtmlAgilityPack.HtmlDocument doc, string url, List<string> warnings)
    {{
        // Try JSON-LD structured data first (most reliable for SPAs)
        var jsonLdNode = doc.DocumentNode.SelectSingleNode(""//script[@type='application/ld+json']"");
        if (jsonLdNode != null)
        {{
            var product = TryParseJsonLd(jsonLdNode.InnerText, url, warnings);
            if (product != null) return product;
        }}

        // Fallback to DOM extraction
        var title = doc.DocumentNode.SelectSingleNode(""//h1"")?.InnerText?.Trim()
            ?? doc.DocumentNode.SelectSingleNode(""//meta[@property='og:title']"")?.GetAttributeValue(""content"", null);

        if (string.IsNullOrEmpty(title))
        {{
            warnings.Add(""title-missing"");
            return null;
        }}

        warnings.Add(""selenium-fallback-extraction"");

        return new ProductShopViewModel
        {{
            Link = url,
            Name = HtmlAgilityPack.HtmlEntity.DeEntitize(title),
            Brand = string.Empty,
            PartNumber = string.Empty,
            Status = ""unknown"", // Cannot reliably determine without JS
            Seller = ""{shopName}"",
            SellerLink = ExtractBaseUrl(url),
            Price = 0,
            PriceUnit = ""{structure?.Currency ?? "IRT"}""
        }};
    }}

    private ProductShopViewModel? TryParseJsonLd(string jsonLd, string url, List<string> warnings)
    {{
        try
        {{
            using var doc = System.Text.Json.JsonDocument.Parse(jsonLd);
            var root = doc.RootElement;

            // Check if it's a Product type
            if (root.TryGetProperty(""@type"", out var typeElement))
            {{
                var type = typeElement.GetString();
                if (type?.Equals(""Product"", StringComparison.OrdinalIgnoreCase) == true)
                {{
                    var name = root.TryGetProperty(""name"", out var n) ? n.GetString() : null;
                    var sku = root.TryGetProperty(""sku"", out var s) ? s.GetString() : null;
                    var brand = root.TryGetProperty(""brand"", out var b) &&
                                b.TryGetProperty(""name"", out var bn) ? bn.GetString() : null;

                    decimal price = 0;
                    var inStock = true;

                    if (root.TryGetProperty(""offers"", out var offers))
                    {{
                        var offer = offers.ValueKind == System.Text.Json.JsonValueKind.Array
                            ? offers.EnumerateArray().FirstOrDefault()
                            : offers;

                        if (offer.TryGetProperty(""price"", out var p))
                        {{
                            price = p.ValueKind == System.Text.Json.JsonValueKind.Number
                                ? p.GetDecimal()
                                : decimal.TryParse(p.GetString(), out var pv) ? pv : 0;
                        }}

                        if (offer.TryGetProperty(""availability"", out var avail))
                        {{
                            var availStr = avail.GetString()?.ToLowerInvariant() ?? """";
                            inStock = availStr.Contains(""instock"") || availStr.Contains(""in stock"");
                        }}
                    }}

                    if (!string.IsNullOrEmpty(name))
                    {{
                        return new ProductShopViewModel
                        {{
                            Link = url,
                            Name = name,
                            Brand = brand ?? string.Empty,
                            PartNumber = sku ?? string.Empty,
                            Status = inStock ? ""in-stock"" : ""out-of-stock"",
                            Seller = ""{shopName}"",
                            SellerLink = ExtractBaseUrl(url),
                            Price = price,
                            PriceUnit = ""{structure?.Currency ?? "IRT"}""
                        }};
                    }}
                }}
            }}
        }}
        catch
        {{
            warnings.Add(""jsonld-parse-failed"");
        }}

        return null;
    }}

    private static string ExtractBaseUrl(string url)
    {{
        try
        {{
            var uri = new Uri(url);
            return $""{{uri.Scheme}}://{{uri.Host}}"";
        }}
        catch
        {{
            return url;
        }}
    }}

    private static CrawlParseResult CreateResult(
        CrawlFetchResult fetchResult,
        List<ProductShopViewModel> products,
        List<string> warnings,
        bool isSuccess)
    {{
        return new CrawlParseResult
        {{
            FetchResult = fetchResult,
            Products = products,
            Warnings = warnings,
            IsSuccess = isSuccess
        }};
    }}
}}
";
    }

    #endregion

    #region Test Generation

    private string GenerateTestClass(string shopName, CrawlerAnalysisResult analysis)
    {
        return $@"using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Shops;

namespace VWare.Crawler.Lab;

/// <summary>
/// Tests for {shopName}FixtureParser.
/// Generated by Crawler Generator on {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC
/// </summary>
public static class {shopName}ParserTests
{{
    /// <summary>
    /// Tests parsing a sample HTML fixture.
    /// </summary>
    public static async Task TestParseFixture()
    {{
        // Arrange
        var parser = new {shopName}FixtureParser();
        var sampleHtml = GetSampleHtml();

        var fetchResult = new CrawlFetchResult
        {{
            Target = new CrawlTarget
            {{
                Url = ""https://example.com/product/123"",
                Shop = Domains.Enums.Shop.{shopName}
            }},
            RawContent = sampleHtml,
            CapturedAtUtc = DateTime.UtcNow
        }};

        // Act
        var result = await parser.ParseAsync(fetchResult, CancellationToken.None);

        // Assert
        Console.WriteLine($""Parse success: {{result.IsSuccess}}"");
        Console.WriteLine($""Products found: {{result.Products.Count}}"");
        Console.WriteLine($""Warnings: {{string.Join("", "", result.Warnings)}}"");

        foreach (var product in result.Products)
        {{
            Console.WriteLine($""  Name: {{product.Name}}"");
            Console.WriteLine($""  Price: {{product.Price}} {{product.PriceUnit}}"");
            Console.WriteLine($""  Status: {{product.Status}}"");
            Console.WriteLine($""  SKU: {{product.PartNumber}}"");
            Console.WriteLine($""  Brand: {{product.Brand}}"");
        }}

        if (!result.IsSuccess)
        {{
            throw new Exception($""Parser failed: {{string.Join("", "", result.Warnings)}}"");
        }}

        if (result.Products.Count == 0)
        {{
            throw new Exception(""No products extracted"");
        }}
    }}

    /// <summary>
    /// Tests parsing empty content.
    /// </summary>
    public static async Task TestParseEmptyContent()
    {{
        var parser = new {shopName}FixtureParser();

        var fetchResult = new CrawlFetchResult
        {{
            Target = new CrawlTarget
            {{
                Url = ""https://example.com/product/123"",
                Shop = Domains.Enums.Shop.{shopName}
            }},
            RawContent = """",
            CapturedAtUtc = DateTime.UtcNow
        }};

        var result = await parser.ParseAsync(fetchResult, CancellationToken.None);

        if (result.IsSuccess)
        {{
            throw new Exception(""Expected failure for empty content"");
        }}

        if (!result.Warnings.Contains(""empty-html"") && !result.Warnings.Contains(""empty-content""))
        {{
            throw new Exception(""Expected empty warning"");
        }}

        Console.WriteLine(""Empty content test passed"");
    }}

    /// <summary>
    /// Returns sample HTML for testing.
    /// TODO: Replace with actual fixture content from recorded HAR.
    /// </summary>
    private static string GetSampleHtml()
    {{
        // TODO: Load from fixture file or paste sample HTML here
        return @""
<!DOCTYPE html>
<html>
<head>
    <title>Sample Product - {shopName}</title>
    <meta property='og:title' content='Sample Product Title' />
    <meta property='product:brand' content='Sample Brand' />
</head>
<body>
    <h1 class='product-title'>Sample Product Title</h1>
    <div class='price'>۱۲٬۵۰۰٬۰۰۰ تومان</div>
    <div class='stock'>موجود</div>
    <span class='sku'>SKU-12345</span>
    <button class='add-to-cart'>افزودن به سبد خرید</button>
</body>
</html>
"";
    }}

    /// <summary>
    /// Runs all tests.
    /// </summary>
    public static async Task RunAllTests()
    {{
        Console.WriteLine(""=== {shopName} Parser Tests ==="" + Environment.NewLine);

        try
        {{
            await TestParseFixture();
            Console.WriteLine(""✓ TestParseFixture passed"" + Environment.NewLine);
        }}
        catch (Exception ex)
        {{
            Console.WriteLine($""✗ TestParseFixture failed: {{ex.Message}}"" + Environment.NewLine);
        }}

        try
        {{
            await TestParseEmptyContent();
            Console.WriteLine(""✓ TestParseEmptyContent passed"" + Environment.NewLine);
        }}
        catch (Exception ex)
        {{
            Console.WriteLine($""✗ TestParseEmptyContent failed: {{ex.Message}}"" + Environment.NewLine);
        }}
    }}
}}
";
    }

    #endregion

    #region Registration and Instructions

    private static string GenerateRegistrationSnippet(string shopName)
    {
        return $@"// Add to Program.cs in the service registration section:
services.AddSingleton<IShopPageParser, {shopName}FixtureParser>();

// Add to Shop enum in Domains/Enums/Shop.cs (if not already present):
{shopName} = XX, // Replace XX with next available number";
    }

    private static string GenerateInstructions(CrawlerCodeGenerationResult result)
    {
        return $@"# {result.ShopName} Crawler - Registration Instructions

Generated: {result.GeneratedAt:yyyy-MM-dd HH:mm:ss} UTC

## Files Generated

1. **Parser**: `{result.ParserFileName}`
   - Copy to: `Client/VWare.Crawler.Service/Shops/Parsers/`

2. **Tests**: `{result.TestFileName}`
   - Copy to: `Test/VWare.Crawler.Lab/`

## Registration Steps

### Step 1: Add Shop Enum Value

Edit `Domains/Enums/Shop.cs` and add:

```csharp
{result.ShopName} = XX, // Replace XX with next available number
```

### Step 2: Register Parser

Edit `Client/VWare.Crawler.Service/Program.cs` and add in the service registration section:

```csharp
{result.RegistrationSnippet}
```

### Step 3: Create Test Fixtures

1. Record a HAR file for a product page using:
   ```
   dotnet run -- --generate-crawler --shop {result.ShopName} --record-url ""https://..."" --no-headless
   ```

2. Copy the generated `.html` file to:
   ```
   Test/VWare.Crawler.Lab/Fixtures/{result.ShopName}/
   ```

3. Update the test class to load the fixture file.

### Step 4: Run Tests

```bash
# Build and run the test
cd Test/VWare.Crawler.Lab
dotnet run
```

## Next Steps

1. Review the generated parser code and customize extraction logic
2. Test with real product pages
3. Handle edge cases (variants, out-of-stock, etc.)
4. Add comprehensive test fixtures
";
    }

    #endregion
}

/// <summary>
/// Result of code generation.
/// </summary>
public sealed class CrawlerCodeGenerationResult
{
    public string ShopName { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string? Error { get; set; }
    public DateTime GeneratedAt { get; set; }

    public string? ParserCode { get; set; }
    public string ParserFileName { get; set; } = string.Empty;

    public string? TestCode { get; set; }
    public string TestFileName { get; set; } = string.Empty;

    public string? RegistrationSnippet { get; set; }
}
