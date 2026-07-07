using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Configuration;
using VWare.Crawler.Service.Core.AI;

namespace VWare.Crawler.Service.CrawlerGenerator;

/// <summary>
/// Uses Claude AI to analyze HAR data and determine optimal crawling strategy.
/// </summary>
public sealed class ClaudeHarAnalyzer : IHarAnalyzer
{
    private readonly IClaudeClient _claudeClient;
    private readonly ClaudeOptions _options;
    private readonly ILogger<ClaudeHarAnalyzer> _logger;

    public ClaudeHarAnalyzer(
        IClaudeClient claudeClient,
        IOptions<ClaudeOptions> options,
        ILogger<ClaudeHarAnalyzer> logger)
    {
        _claudeClient = claudeClient;
        _options = options.Value;
        _logger = logger;
    }

    public bool IsAvailable => _options.Enabled && !string.IsNullOrEmpty(_options.ApiKey);

    public async Task<CrawlerAnalysisResult> AnalyzeAsync(
        HarAnalysisData harData,
        string? htmlContent,
        string shopName,
        CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            return new CrawlerAnalysisResult
            {
                Success = false,
                Error = "Claude AI is not available. Please configure the API key in appsettings.json under 'Claude:ApiKey'."
            };
        }

        try
        {
            _logger.LogInformation("Starting Claude AI analysis for {Shop}", shopName);

            // Build the analysis prompt
            var prompt = BuildAnalysisPrompt(harData, htmlContent, shopName);

            // Call Claude API
            var response = await _claudeClient.SendPromptAsync(prompt, cancellationToken);

            if (string.IsNullOrEmpty(response))
            {
                return new CrawlerAnalysisResult
                {
                    Success = false,
                    Error = "Claude returned an empty response"
                };
            }

            // Parse the response
            var result = ParseAnalysisResponse(response);
            result.RawResponse = response;

            _logger.LogInformation(
                "Analysis complete: Recommended method = {Method}, Confidence = {Confidence}",
                result.RecommendedMethod,
                result.Confidence);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Claude analysis failed for {Shop}", shopName);
            return new CrawlerAnalysisResult
            {
                Success = false,
                Error = $"Analysis failed: {ex.Message}"
            };
        }
    }

    private string BuildAnalysisPrompt(HarAnalysisData harData, string? htmlContent, string shopName)
    {
        var sb = new System.Text.StringBuilder();

        sb.AppendLine("You are an expert web crawler developer analyzing an Iranian e-commerce website.");
        sb.AppendLine("Analyze the following HTTP traffic and HTML to determine the optimal crawling strategy.");
        sb.AppendLine();
        sb.AppendLine($"Shop Name: {shopName}");
        sb.AppendLine();

        // Add HAR summary
        sb.AppendLine("=== HTTP TRAFFIC SUMMARY ===");
        sb.AppendLine($"Total requests: {harData.Entries.Count}");
        sb.AppendLine($"API requests (JSON): {harData.ApiRequests.Count}");
        sb.AppendLine($"HTML requests: {harData.HtmlRequests.Count}");
        sb.AppendLine();

        // Add API requests detail
        if (harData.ApiRequests.Count > 0)
        {
            sb.AppendLine("=== API REQUESTS ===");
            foreach (var api in harData.ApiRequests.Take(10))
            {
                sb.AppendLine($"- {api.Method} {api.Url}");
                sb.AppendLine($"  Status: {api.StatusCode}, Size: {api.ContentSize} bytes");
                if (!string.IsNullOrEmpty(api.JsonResponsePreview))
                {
                    sb.AppendLine($"  Response preview: {api.JsonResponsePreview}");
                }
                sb.AppendLine();
            }
        }

        // Add product API candidates
        if (harData.ProductApiCandidates.Count > 0)
        {
            sb.AppendLine("=== POTENTIAL PRODUCT API ENDPOINTS ===");
            foreach (var api in harData.ProductApiCandidates.Take(5))
            {
                sb.AppendLine($"- {api.Method} {api.Url}");
                sb.AppendLine($"  Content-Type: {api.ContentType}");
                if (!string.IsNullOrEmpty(api.ResponseBody))
                {
                    var preview = api.ResponseBody.Length > 2000
                        ? api.ResponseBody.Substring(0, 2000) + "..."
                        : api.ResponseBody;
                    sb.AppendLine($"  Response body:");
                    sb.AppendLine($"  ```json");
                    sb.AppendLine($"  {preview}");
                    sb.AppendLine($"  ```");
                }
                sb.AppendLine();
            }
        }

        // Add HTML content (truncated)
        if (!string.IsNullOrEmpty(htmlContent))
        {
            sb.AppendLine("=== HTML CONTENT (truncated) ===");
            var htmlPreview = htmlContent.Length > 8000
                ? htmlContent.Substring(0, 8000) + "\n... [truncated]"
                : htmlContent;
            sb.AppendLine("```html");
            sb.AppendLine(htmlPreview);
            sb.AppendLine("```");
            sb.AppendLine();
        }

        // Add analysis instructions
        sb.AppendLine("=== ANALYSIS INSTRUCTIONS ===");
        sb.AppendLine("Analyze the above data and provide a JSON response with the following structure:");
        sb.AppendLine();
        sb.AppendLine("```json");
        sb.AppendLine("""
{
  "recommendedMethod": "Api|HtmlAgilityPack|Selenium|JsonInHtml",
  "confidence": 8.5,
  "reasoning": "Explanation of why this method is recommended",
  "requiresJavaScript": false,
  "antiBotNotes": "Any anti-bot detection or rate limiting concerns",
  "requiredHeaders": {
    "Accept": "application/json",
    "X-Custom-Header": "value"
  },
  "apiEndpoint": {
    "endpointPattern": "https://api.shop.com/product/{slug}",
    "method": "GET",
    "exampleUrl": "https://api.shop.com/product/samsung-galaxy-a54",
    "requiresAuth": false,
    "jsonPaths": {
      "title": "$.data.name",
      "price": "$.data.price",
      "originalPrice": "$.data.originalPrice",
      "stock": "$.data.stock",
      "available": "$.data.available",
      "variants": "$.data.variants",
      "variantColor": "$.color",
      "variantPrice": "$.price",
      "variantStock": "$.available"
    }
  },
  "htmlExtraction": {
    "priceSelectors": ["//span[@class='price']", ".product-price"],
    "originalPriceSelectors": ["//del[@class='old-price']"],
    "stockSelectors": ["//span[@class='stock-status']"],
    "titleSelectors": ["//h1[@class='product-title']"],
    "variantContainerSelectors": ["//select[@id='variant']", "//div[@class='color-options']"],
    "variantStructure": "SelectDropdown|RadioButtons|ButtonSwatches|JsonLd|JavaScriptVariable",
    "jsonScriptSelector": "//script[contains(text(), 'var variants')]",
    "jsonExtractionPattern": "var variants = (\\[.*?\\]);"
  },
  "productStructure": {
    "hasVariants": true,
    "variantTypes": ["color", "warranty"],
    "currency": "IRR",
    "priceFormat": "1,234,567",
    "needsPriceDivision": true,
    "priceDivisor": 10,
    "usesPersianDigits": true,
    "sampleData": {
      "title": "گوشی سامسونگ گلکسی A54",
      "price": "12,500,000",
      "color": "مشکی"
    }
  }
}
```
""");
        sb.AppendLine();
        sb.AppendLine("IMPORTANT GUIDELINES:");
        sb.AppendLine("1. If you find a JSON API with product data, prefer 'Api' method");
        sb.AppendLine("2. If product data is in embedded JSON (var variants = [...]), use 'JsonInHtml'");
        sb.AppendLine("3. If prices are in static HTML without JavaScript, use 'HtmlAgilityPack'");
        sb.AppendLine("4. Only recommend 'Selenium' if JavaScript rendering is absolutely required");
        sb.AppendLine("5. For Iranian sites, check for Persian digits (۱۲۳) and Rial/Toman conversion");
        sb.AppendLine("6. Look for JSON-LD structured data in <script type=\"application/ld+json\">");
        sb.AppendLine("7. Identify variant patterns (colors, warranties) common in Iranian mobile shops");
        sb.AppendLine();
        sb.AppendLine("Return ONLY the JSON object, no additional text.");

        return sb.ToString();
    }

    private CrawlerAnalysisResult ParseAnalysisResponse(string response)
    {
        var result = new CrawlerAnalysisResult { Success = true };

        try
        {
            // Try to extract JSON from the response
            var jsonStart = response.IndexOf('{');
            var jsonEnd = response.LastIndexOf('}');

            if (jsonStart < 0 || jsonEnd < 0 || jsonEnd <= jsonStart)
            {
                _logger.LogWarning("Could not find JSON in response, using defaults");
                result.Reasoning = response;
                return result;
            }

            var jsonStr = response.Substring(jsonStart, jsonEnd - jsonStart + 1);
            using var doc = JsonDocument.Parse(jsonStr);
            var root = doc.RootElement;

            // Parse recommended method
            if (root.TryGetProperty("recommendedMethod", out var methodProp))
            {
                result.RecommendedMethod = methodProp.GetString() switch
                {
                    "Api" => RecommendedCrawlMethod.Api,
                    "HtmlAgilityPack" => RecommendedCrawlMethod.HtmlAgilityPack,
                    "Selenium" => RecommendedCrawlMethod.Selenium,
                    "JsonInHtml" => RecommendedCrawlMethod.JsonInHtml,
                    _ => RecommendedCrawlMethod.Unknown
                };
            }

            // Parse confidence
            if (root.TryGetProperty("confidence", out var confProp))
            {
                result.Confidence = confProp.GetDouble();
            }

            // Parse reasoning
            if (root.TryGetProperty("reasoning", out var reasonProp))
            {
                result.Reasoning = reasonProp.GetString();
            }

            // Parse requiresJavaScript
            if (root.TryGetProperty("requiresJavaScript", out var jsProp))
            {
                result.RequiresJavaScript = jsProp.GetBoolean();
            }

            // Parse antiBotNotes
            if (root.TryGetProperty("antiBotNotes", out var botProp))
            {
                result.AntiBotNotes = botProp.GetString();
            }

            // Parse requiredHeaders
            if (root.TryGetProperty("requiredHeaders", out var headersProp))
            {
                foreach (var header in headersProp.EnumerateObject())
                {
                    result.RequiredHeaders[header.Name] = header.Value.GetString() ?? "";
                }
            }

            // Parse apiEndpoint
            if (root.TryGetProperty("apiEndpoint", out var apiProp))
            {
                result.ApiEndpoint = ParseApiEndpoint(apiProp);
            }

            // Parse htmlExtraction
            if (root.TryGetProperty("htmlExtraction", out var htmlProp))
            {
                result.HtmlExtraction = ParseHtmlExtraction(htmlProp);
            }

            // Parse productStructure
            if (root.TryGetProperty("productStructure", out var structProp))
            {
                result.ProductStructure = ParseProductStructure(structProp);
            }
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse JSON response, using raw text");
            result.Reasoning = response;
        }

        return result;
    }

    private ApiEndpointInfo ParseApiEndpoint(JsonElement element)
    {
        var info = new ApiEndpointInfo();

        if (element.TryGetProperty("endpointPattern", out var patternProp))
            info.EndpointPattern = patternProp.GetString();

        if (element.TryGetProperty("method", out var methodProp))
            info.Method = methodProp.GetString() ?? "GET";

        if (element.TryGetProperty("exampleUrl", out var exampleProp))
            info.ExampleUrl = exampleProp.GetString();

        if (element.TryGetProperty("requiresAuth", out var authProp))
            info.RequiresAuth = authProp.GetBoolean();

        if (element.TryGetProperty("authType", out var authTypeProp))
            info.AuthType = authTypeProp.GetString();

        if (element.TryGetProperty("requestBodyTemplate", out var bodyProp))
            info.RequestBodyTemplate = bodyProp.GetString();

        if (element.TryGetProperty("jsonPaths", out var pathsProp))
        {
            info.JsonPaths = new JsonPathMappings();
            if (pathsProp.TryGetProperty("title", out var p)) info.JsonPaths.Title = p.GetString();
            if (pathsProp.TryGetProperty("price", out p)) info.JsonPaths.Price = p.GetString();
            if (pathsProp.TryGetProperty("originalPrice", out p)) info.JsonPaths.OriginalPrice = p.GetString();
            if (pathsProp.TryGetProperty("discount", out p)) info.JsonPaths.Discount = p.GetString();
            if (pathsProp.TryGetProperty("stock", out p)) info.JsonPaths.Stock = p.GetString();
            if (pathsProp.TryGetProperty("available", out p)) info.JsonPaths.Available = p.GetString();
            if (pathsProp.TryGetProperty("sku", out p)) info.JsonPaths.Sku = p.GetString();
            if (pathsProp.TryGetProperty("brand", out p)) info.JsonPaths.Brand = p.GetString();
            if (pathsProp.TryGetProperty("variants", out p)) info.JsonPaths.Variants = p.GetString();
            if (pathsProp.TryGetProperty("variantColor", out p)) info.JsonPaths.VariantColor = p.GetString();
            if (pathsProp.TryGetProperty("variantPrice", out p)) info.JsonPaths.VariantPrice = p.GetString();
            if (pathsProp.TryGetProperty("variantStock", out p)) info.JsonPaths.VariantStock = p.GetString();
            if (pathsProp.TryGetProperty("variantWarranty", out p)) info.JsonPaths.VariantWarranty = p.GetString();
        }

        return info;
    }

    private HtmlExtractionInfo ParseHtmlExtraction(JsonElement element)
    {
        var info = new HtmlExtractionInfo();

        info.PriceSelectors = ParseStringArray(element, "priceSelectors");
        info.OriginalPriceSelectors = ParseStringArray(element, "originalPriceSelectors");
        info.StockSelectors = ParseStringArray(element, "stockSelectors");
        info.TitleSelectors = ParseStringArray(element, "titleSelectors");
        info.VariantContainerSelectors = ParseStringArray(element, "variantContainerSelectors");

        if (element.TryGetProperty("variantStructure", out var structProp))
        {
            info.VariantStructure = structProp.GetString() switch
            {
                "SelectDropdown" => VariantStructure.SelectDropdown,
                "RadioButtons" => VariantStructure.RadioButtons,
                "ButtonSwatches" => VariantStructure.ButtonSwatches,
                "JsonLd" => VariantStructure.JsonLd,
                "JavaScriptVariable" => VariantStructure.JavaScriptVariable,
                "SeparateUrls" => VariantStructure.SeparateUrls,
                _ => VariantStructure.None
            };
        }

        if (element.TryGetProperty("jsonScriptSelector", out var scriptProp))
            info.JsonScriptSelector = scriptProp.GetString();

        if (element.TryGetProperty("jsonExtractionPattern", out var patternProp))
            info.JsonExtractionPattern = patternProp.GetString();

        return info;
    }

    private ProductDataStructure ParseProductStructure(JsonElement element)
    {
        var info = new ProductDataStructure();

        if (element.TryGetProperty("hasVariants", out var varProp))
            info.HasVariants = varProp.GetBoolean();

        info.VariantTypes = ParseStringArray(element, "variantTypes");

        if (element.TryGetProperty("currency", out var currProp))
            info.Currency = currProp.GetString();

        if (element.TryGetProperty("priceFormat", out var formatProp))
            info.PriceFormat = formatProp.GetString();

        if (element.TryGetProperty("needsPriceDivision", out var divProp))
            info.NeedsPriceDivision = divProp.GetBoolean();

        if (element.TryGetProperty("priceDivisor", out var divisorProp))
            info.PriceDivisor = divisorProp.GetInt32();

        if (element.TryGetProperty("usesPersianDigits", out var persianProp))
            info.UsesPersianDigits = persianProp.GetBoolean();

        if (element.TryGetProperty("sampleData", out var sampleProp))
        {
            foreach (var prop in sampleProp.EnumerateObject())
            {
                info.SampleData[prop.Name] = prop.Value.GetString() ?? "";
            }
        }

        return info;
    }

    private List<string> ParseStringArray(JsonElement element, string propertyName)
    {
        var result = new List<string>();

        if (element.TryGetProperty(propertyName, out var arrayProp) &&
            arrayProp.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in arrayProp.EnumerateArray())
            {
                var str = item.GetString();
                if (!string.IsNullOrEmpty(str))
                {
                    result.Add(str);
                }
            }
        }

        return result;
    }
}
