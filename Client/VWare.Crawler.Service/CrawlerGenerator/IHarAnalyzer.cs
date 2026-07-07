namespace VWare.Crawler.Service.CrawlerGenerator;

/// <summary>
/// Interface for AI-powered HAR analysis to determine optimal crawling strategy.
/// </summary>
public interface IHarAnalyzer
{
    /// <summary>
    /// Whether the analyzer is available (e.g., API key configured).
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Analyzes HAR data and HTML content to determine optimal crawling strategy.
    /// </summary>
    Task<CrawlerAnalysisResult> AnalyzeAsync(
        HarAnalysisData harData,
        string? htmlContent,
        string shopName,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Result of AI analysis for crawler generation.
/// </summary>
public sealed class CrawlerAnalysisResult
{
    /// <summary>
    /// Whether the analysis was successful.
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Error message if analysis failed.
    /// </summary>
    public string? Error { get; set; }

    /// <summary>
    /// Recommended crawling method.
    /// </summary>
    public RecommendedCrawlMethod RecommendedMethod { get; set; }

    /// <summary>
    /// Confidence level in the recommendation (0-10).
    /// </summary>
    public double Confidence { get; set; }

    /// <summary>
    /// Explanation of why this method was recommended.
    /// </summary>
    public string? Reasoning { get; set; }

    /// <summary>
    /// API endpoint details if API method is recommended.
    /// </summary>
    public ApiEndpointInfo? ApiEndpoint { get; set; }

    /// <summary>
    /// HTML extraction selectors if HTML method is recommended.
    /// </summary>
    public HtmlExtractionInfo? HtmlExtraction { get; set; }

    /// <summary>
    /// Detected product data structure.
    /// </summary>
    public ProductDataStructure? ProductStructure { get; set; }

    /// <summary>
    /// Required HTTP headers for requests.
    /// </summary>
    public Dictionary<string, string> RequiredHeaders { get; set; } = new();

    /// <summary>
    /// Anti-bot detection notes and recommendations.
    /// </summary>
    public string? AntiBotNotes { get; set; }

    /// <summary>
    /// Whether JavaScript rendering is required.
    /// </summary>
    public bool RequiresJavaScript { get; set; }

    /// <summary>
    /// Raw AI response for debugging.
    /// </summary>
    public string? RawResponse { get; set; }
}

/// <summary>
/// Recommended crawling method.
/// </summary>
public enum RecommendedCrawlMethod
{
    /// <summary>
    /// Unknown or could not determine.
    /// </summary>
    Unknown,

    /// <summary>
    /// Use REST API directly.
    /// </summary>
    Api,

    /// <summary>
    /// Parse static HTML with HtmlAgilityPack.
    /// </summary>
    HtmlAgilityPack,

    /// <summary>
    /// Use Selenium for JavaScript-rendered content.
    /// </summary>
    Selenium,

    /// <summary>
    /// Extract JSON from script tags in HTML.
    /// </summary>
    JsonInHtml
}

/// <summary>
/// Information about detected API endpoint.
/// </summary>
public sealed class ApiEndpointInfo
{
    /// <summary>
    /// API endpoint URL pattern (with placeholders like {slug}).
    /// </summary>
    public string? EndpointPattern { get; set; }

    /// <summary>
    /// HTTP method (GET, POST, etc.).
    /// </summary>
    public string Method { get; set; } = "GET";

    /// <summary>
    /// Example endpoint URL.
    /// </summary>
    public string? ExampleUrl { get; set; }

    /// <summary>
    /// JSONPath expressions for extracting data.
    /// </summary>
    public JsonPathMappings? JsonPaths { get; set; }

    /// <summary>
    /// Request body template for POST requests.
    /// </summary>
    public string? RequestBodyTemplate { get; set; }

    /// <summary>
    /// Whether authentication is required.
    /// </summary>
    public bool RequiresAuth { get; set; }

    /// <summary>
    /// Authentication type if required.
    /// </summary>
    public string? AuthType { get; set; }
}

/// <summary>
/// JSONPath mappings for API response extraction.
/// </summary>
public sealed class JsonPathMappings
{
    public string? Title { get; set; }
    public string? Price { get; set; }
    public string? OriginalPrice { get; set; }
    public string? Discount { get; set; }
    public string? Stock { get; set; }
    public string? Available { get; set; }
    public string? Sku { get; set; }
    public string? Brand { get; set; }
    public string? Variants { get; set; }
    public string? VariantColor { get; set; }
    public string? VariantPrice { get; set; }
    public string? VariantStock { get; set; }
    public string? VariantWarranty { get; set; }
}

/// <summary>
/// Information about HTML extraction strategy.
/// </summary>
public sealed class HtmlExtractionInfo
{
    /// <summary>
    /// XPath/CSS selectors for price.
    /// </summary>
    public List<string> PriceSelectors { get; set; } = new();

    /// <summary>
    /// XPath/CSS selectors for original price (before discount).
    /// </summary>
    public List<string> OriginalPriceSelectors { get; set; } = new();

    /// <summary>
    /// XPath/CSS selectors for stock/availability.
    /// </summary>
    public List<string> StockSelectors { get; set; } = new();

    /// <summary>
    /// XPath/CSS selectors for product title.
    /// </summary>
    public List<string> TitleSelectors { get; set; } = new();

    /// <summary>
    /// XPath/CSS selectors for variant container.
    /// </summary>
    public List<string> VariantContainerSelectors { get; set; } = new();

    /// <summary>
    /// How variants are structured in HTML.
    /// </summary>
    public VariantStructure VariantStructure { get; set; }

    /// <summary>
    /// Script tag selector for JSON-LD or embedded JSON.
    /// </summary>
    public string? JsonScriptSelector { get; set; }

    /// <summary>
    /// Regex pattern to extract JSON from script content.
    /// </summary>
    public string? JsonExtractionPattern { get; set; }
}

/// <summary>
/// How variants are structured in the page.
/// </summary>
public enum VariantStructure
{
    /// <summary>
    /// No variants detected.
    /// </summary>
    None,

    /// <summary>
    /// Variants in a &lt;select&gt; dropdown.
    /// </summary>
    SelectDropdown,

    /// <summary>
    /// Variants as radio buttons.
    /// </summary>
    RadioButtons,

    /// <summary>
    /// Variants as clickable buttons/swatches.
    /// </summary>
    ButtonSwatches,

    /// <summary>
    /// Variants in JSON-LD script tag.
    /// </summary>
    JsonLd,

    /// <summary>
    /// Variants in embedded JavaScript variable.
    /// </summary>
    JavaScriptVariable,

    /// <summary>
    /// Separate URLs for each variant.
    /// </summary>
    SeparateUrls
}

/// <summary>
/// Detected product data structure.
/// </summary>
public sealed class ProductDataStructure
{
    /// <summary>
    /// Whether the product has variants (colors, sizes, etc.).
    /// </summary>
    public bool HasVariants { get; set; }

    /// <summary>
    /// Types of variants detected.
    /// </summary>
    public List<string> VariantTypes { get; set; } = new();

    /// <summary>
    /// Currency used for prices.
    /// </summary>
    public string? Currency { get; set; }

    /// <summary>
    /// Price format (e.g., "1,234,567" or "۱,۲۳۴,۵۶۷").
    /// </summary>
    public string? PriceFormat { get; set; }

    /// <summary>
    /// Whether prices need to be divided (Rial to Toman).
    /// </summary>
    public bool NeedsPriceDivision { get; set; }

    /// <summary>
    /// Division factor for price conversion.
    /// </summary>
    public int PriceDivisor { get; set; } = 1;

    /// <summary>
    /// Whether Persian digits are used.
    /// </summary>
    public bool UsesPersianDigits { get; set; }

    /// <summary>
    /// Sample extracted data for verification.
    /// </summary>
    public Dictionary<string, string> SampleData { get; set; } = new();
}
