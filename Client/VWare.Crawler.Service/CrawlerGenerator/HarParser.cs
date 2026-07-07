using HarSharp;
using Microsoft.Extensions.Logging;

namespace VWare.Crawler.Service.CrawlerGenerator;

/// <summary>
/// Parses HAR files and extracts relevant information for crawler generation.
/// </summary>
public sealed class HarParser
{
    private readonly ILogger<HarParser> _logger;

    public HarParser(ILogger<HarParser> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Parses a HAR file and extracts analysis data.
    /// </summary>
    public HarAnalysisData ParseHarFile(string harPath)
    {
        if (!File.Exists(harPath))
        {
            throw new FileNotFoundException($"HAR file not found: {harPath}");
        }

        _logger.LogInformation("Parsing HAR file: {Path}", harPath);

        var har = HarConvert.DeserializeFromFile(harPath);
        var analysis = new HarAnalysisData
        {
            HarPath = harPath,
            ParsedAt = DateTime.UtcNow
        };

        if (har?.Log?.Entries == null)
        {
            _logger.LogWarning("HAR file contains no entries");
            return analysis;
        }

        foreach (var entry in har.Log.Entries)
        {
            var parsedEntry = ParseEntry(entry);
            if (parsedEntry != null)
            {
                analysis.Entries.Add(parsedEntry);
            }
        }

        // Categorize entries
        CategorizEntries(analysis);

        _logger.LogInformation(
            "Parsed {Total} entries: {Api} API, {Html} HTML, {Static} static",
            analysis.Entries.Count,
            analysis.ApiRequests.Count,
            analysis.HtmlRequests.Count,
            analysis.StaticResources.Count);

        return analysis;
    }

    private ParsedHarEntry? ParseEntry(Entry entry)
    {
        try
        {
            var request = entry.Request;
            var response = entry.Response;

            if (request == null || response == null)
                return null;

            var parsedEntry = new ParsedHarEntry
            {
                Method = request.Method ?? "GET",
                Url = request.Url?.ToString() ?? string.Empty,
                StatusCode = response.Status,
                StatusText = response.StatusText ?? string.Empty,
                Time = entry.Time ?? 0,
                RequestHeaders = ExtractHeaders(request.Headers),
                ResponseHeaders = ExtractHeaders(response.Headers)
            };

            // Determine content type
            var contentType = response.Content?.MimeType ?? string.Empty;
            parsedEntry.ContentType = contentType;
            parsedEntry.ContentSize = response.Content?.Size ?? 0;

            // Categorize by content type
            parsedEntry.Category = CategorizeByContentType(contentType, parsedEntry.Url);

            // Extract response body if it's text-based
            if (IsTextContent(contentType))
            {
                parsedEntry.ResponseBody = response.Content?.Text;
                parsedEntry.HasResponseBody = !string.IsNullOrEmpty(parsedEntry.ResponseBody);
            }

            // Extract request body for POST/PUT
            if (request.PostData != null)
            {
                parsedEntry.RequestBody = request.PostData.Text;
                parsedEntry.PostDataMimeType = request.PostData.MimeType;
            }

            // Extract query parameters
            if (request.QueryString != null)
            {
                foreach (var param in request.QueryString)
                {
                    if (param.Name != null)
                    {
                        parsedEntry.QueryParameters[param.Name] = param.Value ?? string.Empty;
                    }
                }
            }

            // Check for JSON response
            if (contentType.Contains("json", StringComparison.OrdinalIgnoreCase))
            {
                parsedEntry.IsJsonResponse = true;
                parsedEntry.JsonResponsePreview = TruncateJson(parsedEntry.ResponseBody);
            }

            return parsedEntry;
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Failed to parse entry: {Message}", ex.Message);
            return null;
        }
    }

    private Dictionary<string, string> ExtractHeaders(IEnumerable<Header>? headers)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (headers == null)
            return result;

        foreach (var header in headers)
        {
            if (!string.IsNullOrEmpty(header.Name) && !string.IsNullOrEmpty(header.Value))
            {
                result[header.Name] = header.Value;
            }
        }

        return result;
    }

    private EntryCategory CategorizeByContentType(string contentType, string url)
    {
        if (contentType.Contains("json", StringComparison.OrdinalIgnoreCase))
            return EntryCategory.Api;

        if (contentType.Contains("html", StringComparison.OrdinalIgnoreCase))
            return EntryCategory.Html;

        if (contentType.Contains("javascript", StringComparison.OrdinalIgnoreCase))
            return EntryCategory.Script;

        if (contentType.Contains("css", StringComparison.OrdinalIgnoreCase))
            return EntryCategory.Style;

        if (contentType.Contains("image", StringComparison.OrdinalIgnoreCase))
            return EntryCategory.Image;

        if (contentType.Contains("font", StringComparison.OrdinalIgnoreCase))
            return EntryCategory.Font;

        // Check URL patterns for API detection
        if (url.Contains("/api/", StringComparison.OrdinalIgnoreCase) ||
            url.Contains("/v1/", StringComparison.OrdinalIgnoreCase) ||
            url.Contains("/v2/", StringComparison.OrdinalIgnoreCase) ||
            url.Contains("graphql", StringComparison.OrdinalIgnoreCase))
        {
            return EntryCategory.Api;
        }

        return EntryCategory.Other;
    }

    private bool IsTextContent(string contentType)
    {
        return contentType.Contains("text", StringComparison.OrdinalIgnoreCase) ||
               contentType.Contains("json", StringComparison.OrdinalIgnoreCase) ||
               contentType.Contains("xml", StringComparison.OrdinalIgnoreCase) ||
               contentType.Contains("html", StringComparison.OrdinalIgnoreCase) ||
               contentType.Contains("javascript", StringComparison.OrdinalIgnoreCase);
    }

    private string? TruncateJson(string? json)
    {
        if (string.IsNullOrEmpty(json))
            return null;

        const int maxLength = 1000;
        if (json.Length <= maxLength)
            return json;

        return json.Substring(0, maxLength) + "... [truncated]";
    }

    private void CategorizEntries(HarAnalysisData analysis)
    {
        foreach (var entry in analysis.Entries)
        {
            switch (entry.Category)
            {
                case EntryCategory.Api:
                    analysis.ApiRequests.Add(entry);
                    break;
                case EntryCategory.Html:
                    analysis.HtmlRequests.Add(entry);
                    break;
                case EntryCategory.Script:
                case EntryCategory.Style:
                case EntryCategory.Image:
                case EntryCategory.Font:
                    analysis.StaticResources.Add(entry);
                    break;
                default:
                    analysis.OtherRequests.Add(entry);
                    break;
            }
        }

        // Find the main document request (usually the first HTML request)
        analysis.MainDocument = analysis.HtmlRequests
            .OrderBy(e => e.Time)
            .FirstOrDefault();

        // Find potential product API endpoints
        analysis.ProductApiCandidates = analysis.ApiRequests
            .Where(e => e.IsJsonResponse && e.HasResponseBody)
            .Where(e => ContainsProductData(e.ResponseBody))
            .ToList();
    }

    private bool ContainsProductData(string? json)
    {
        if (string.IsNullOrEmpty(json))
            return false;

        // Look for common product-related keywords
        var productKeywords = new[]
        {
            "price", "قیمت",
            "product", "محصول",
            "variant", "تنوع",
            "stock", "موجودی",
            "color", "رنگ",
            "warranty", "گارانتی",
            "sku", "available"
        };

        var jsonLower = json.ToLowerInvariant();
        return productKeywords.Any(k => jsonLower.Contains(k.ToLowerInvariant()));
    }
}

/// <summary>
/// Analyzed data from a HAR file.
/// </summary>
public sealed class HarAnalysisData
{
    public string HarPath { get; set; } = string.Empty;
    public DateTime ParsedAt { get; set; }
    public List<ParsedHarEntry> Entries { get; } = new();
    public List<ParsedHarEntry> ApiRequests { get; } = new();
    public List<ParsedHarEntry> HtmlRequests { get; } = new();
    public List<ParsedHarEntry> StaticResources { get; } = new();
    public List<ParsedHarEntry> OtherRequests { get; } = new();
    public ParsedHarEntry? MainDocument { get; set; }
    public List<ParsedHarEntry> ProductApiCandidates { get; set; } = new();
}

/// <summary>
/// A parsed entry from the HAR file.
/// </summary>
public sealed class ParsedHarEntry
{
    public string Method { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string StatusText { get; set; } = string.Empty;
    public double Time { get; set; }
    public string ContentType { get; set; } = string.Empty;
    public long ContentSize { get; set; }
    public EntryCategory Category { get; set; }
    public Dictionary<string, string> RequestHeaders { get; set; } = new();
    public Dictionary<string, string> ResponseHeaders { get; set; } = new();
    public Dictionary<string, string> QueryParameters { get; set; } = new();
    public string? RequestBody { get; set; }
    public string? PostDataMimeType { get; set; }
    public string? ResponseBody { get; set; }
    public bool HasResponseBody { get; set; }
    public bool IsJsonResponse { get; set; }
    public string? JsonResponsePreview { get; set; }

    /// <summary>
    /// Gets the host from the URL.
    /// </summary>
    public string? Host => Uri.TryCreate(Url, UriKind.Absolute, out var uri) ? uri.Host : null;

    /// <summary>
    /// Gets the path from the URL.
    /// </summary>
    public string? Path => Uri.TryCreate(Url, UriKind.Absolute, out var uri) ? uri.AbsolutePath : null;
}

/// <summary>
/// Category of HAR entry.
/// </summary>
public enum EntryCategory
{
    Html,
    Api,
    Script,
    Style,
    Image,
    Font,
    Other
}
