using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TapsiShop.ItemCreator.Models;

namespace TapsiShop.ItemCreator.Services
{
    public class TapsiShopSearchClient : ITapsiShopSearchClient
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<TapsiShopSearchClient> _logger;
        private readonly TapsiShopOptions _options;
        private readonly string _searchPath;
        private readonly JsonSerializerOptions _serializerOptions;

        private const string DefaultPublicClientName = "qcommerce.tapsi.shop";
        private const string DefaultPublicClientVersion = "0.1.38";

        private static readonly string[] ProductArrayPropertyNames = { "data", "items", "products", "results", "productSearchViewModels" };
        private static readonly string[] ProductIdPropertyNames = { "id", "hsin", "productId", "simpleProductId" };

        public TapsiShopSearchClient(
            HttpClient httpClient,
            IOptions<TapsiShopOptions> options,
            ILogger<TapsiShopSearchClient> logger)
        {
            _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _options = options?.Value ?? throw new ArgumentNullException(nameof(options));

            var baseUrl = ResolvePublicBaseAddress(_options);
            _httpClient.BaseAddress = new Uri(baseUrl);

            _searchPath = string.IsNullOrWhiteSpace(_options.PublicSearchPath)
                ? "/View/v3/SearchView"
                : EnsureLeadingSlash(_options.PublicSearchPath);

            if (!_httpClient.DefaultRequestHeaders.Accept.Contains(MediaTypeWithQualityHeaderValue.Parse("application/json")))
            {
                _httpClient.DefaultRequestHeaders.Accept.Add(MediaTypeWithQualityHeaderValue.Parse("application/json"));
            }

            _serializerOptions = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            };
        }

        public async Task<IReadOnlyList<TapsiShopSearchProduct>> SearchAsync(
            TapsiShopSearchRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            var requestJson = JsonSerializer.Serialize(request, _serializerOptions);
            var baseAddress = (_httpClient.BaseAddress?.ToString() ?? string.Empty).TrimEnd('/');
            _logger.LogInformation(
                "Sending search request to {BaseAddress}{Path}. Categories={CategoryCount}, Brands={BrandCount}, Term=\"{Term}\"",
                baseAddress,
                _searchPath,
                request.CategoryIds?.Count ?? 0,
                request.BrandIds?.Count ?? 0,
                request.Term ?? string.Empty);
            _logger.LogDebug("SearchView request payload: {Payload}", Truncate(requestJson, 500));

            HttpResponseMessage? response = null;
            string responseBody = string.Empty;

            try
            {
                var initialResult = await SendSearchRequestAsync(requestJson, cancellationToken);
                response = initialResult.Response;
                responseBody = initialResult.Body;
            }
            catch (HttpRequestException ex)
            {
                if (ex.StatusCode.HasValue && IsServerError(ex.StatusCode.Value))
                {
                    _logger.LogWarning(
                        ex,
                        "SearchView request failed with status {Status}. Falling back to HTML scraping. Body snippet: {Body}",
                        (int)ex.StatusCode.Value,
                        Truncate(responseBody));

                    return await HandleFallbackAsync(request, responseBody, cancellationToken);
                }

                throw;
            }

            if (response != null && response.IsSuccessStatusCode)
            {
                try
                {
                    var products = ParseProducts(responseBody);
                    if (products.Count > 0)
                    {
                        _logger.LogInformation("Parsed {Count} product(s) from search response.", products.Count);
                        return products;
                    }

                    _logger.LogWarning(
                        "SearchView returned success but no products. Falling back to HTML scraping. Body snippet: {Body}",
                        Truncate(responseBody));

                    return await HandleFallbackAsync(request, responseBody, cancellationToken);
                }
                catch (Exception ex) when (ex is JsonException || ex is InvalidOperationException || ex is NotSupportedException)
                {
                    _logger.LogError(ex, "Failed to parse search response. Body: {Body}", Truncate(responseBody));
                    throw;
                }
            }

            if (response != null && IsServerError(response.StatusCode))
            {
                _logger.LogWarning(
                    "SearchView request failed with status {Status} ({StatusName}). Falling back to HTML scraping. Body snippet: {Body}",
                    (int)response.StatusCode,
                    response.StatusCode,
                    Truncate(responseBody));

                return await HandleFallbackAsync(request, responseBody, cancellationToken);
            }

            if (response == null)
            {
                _logger.LogWarning("SearchView response was null. Falling back to HTML scraping.");
                return await HandleFallbackAsync(request, responseBody, cancellationToken);
            }

            var status = (int)response.StatusCode;
            throw new HttpRequestException(
                $"TapsiShop search request failed. Status={status} ({response.StatusCode}). Body: {Truncate(responseBody)}",
                inner: null,
                statusCode: response.StatusCode);
        }

        private async Task<IReadOnlyList<TapsiShopSearchProduct>> HandleFallbackAsync(
            TapsiShopSearchRequest request,
            string responseBody,
            CancellationToken cancellationToken)
        {
            var fallbackProducts = await ScrapeFromSearchPageAsync(request, cancellationToken);
            if (fallbackProducts.Count > 0)
            {
                var sample = string.Join(", ", fallbackProducts
                    .Select(p => p.SimpleProductId)
                    .Where(id => !string.IsNullOrWhiteSpace(id))
                    .Take(5));

                _logger.LogInformation(
                    "Using {Count} product(s) from HTML fallback. Sample ids: {Sample}",
                    fallbackProducts.Count,
                    string.IsNullOrWhiteSpace(sample) ? "(none)" : sample);
            }
            else
            {
                _logger.LogWarning(
                    "Both SearchView and HTML fallback returned no products. SearchView body snippet: {Body}",
                    Truncate(responseBody));
            }

            return fallbackProducts;
        }

        private async Task<(HttpResponseMessage Response, string Body)> SendSearchRequestAsync(
            string payload,
            CancellationToken cancellationToken)
        {
            using var httpRequest = CreateSearchRequestMessage(payload);
            var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return (response, body);
        }

        private HttpRequestMessage CreateSearchRequestMessage(string payload)
        {
            var httpRequest = new HttpRequestMessage(HttpMethod.Post, _searchPath)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json-patch+json")
            };

            var clientName = string.IsNullOrWhiteSpace(_options.PublicSearchClientName)
                ? DefaultPublicClientName
                : _options.PublicSearchClientName.Trim();
            var clientVersion = string.IsNullOrWhiteSpace(_options.PublicSearchClientVersion)
                ? DefaultPublicClientVersion
                : _options.PublicSearchClientVersion.Trim();

            httpRequest.Headers.TryAddWithoutValidation("client-name", clientName);
            httpRequest.Headers.TryAddWithoutValidation("client-version", clientVersion);

            if (!httpRequest.Headers.Accept.Contains(MediaTypeWithQualityHeaderValue.Parse("application/json")))
            {
                httpRequest.Headers.Accept.Add(MediaTypeWithQualityHeaderValue.Parse("application/json"));
            }

            return httpRequest;
        }

        private async Task<IReadOnlyList<TapsiShopSearchProduct>> ScrapeFromSearchPageAsync(
            TapsiShopSearchRequest request,
            CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            var requestUrl = BuildSearchPageUrl(request);
            if (string.IsNullOrWhiteSpace(requestUrl))
            {
                _logger.LogWarning("Cannot scrape search page because OriginalSearchUrl is missing.");
                return Array.Empty<TapsiShopSearchProduct>();
            }

            using var httpRequest = new HttpRequestMessage(HttpMethod.Get, requestUrl);
            string body;

            try
            {
                using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
                body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning(
                    "Search page HTML request returned status {Status} for {Url}.",
                    $"{(int)response.StatusCode} ({response.StatusCode})",
                    requestUrl);
                    return Array.Empty<TapsiShopSearchProduct>();
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to fetch search page HTML from {Url}.", requestUrl);
                return Array.Empty<TapsiShopSearchProduct>();
            }

            var nextDataIds = ExtractSimpleProductIdsFromNextData(body);
            if (nextDataIds.Count > 0)
            {
                _logger.LogInformation(
                    "HTML fallback scraping {Url} discovered {Count} simpleProductIds via __NEXT_DATA__.",
                    requestUrl,
                    nextDataIds.Count);

                return nextDataIds.Select(id => new TapsiShopSearchProduct
                {
                    SimpleProductId = id
                }).ToList();
            }

            var regexResults = ExtractSimpleProductIdsWithRegex(body, requestUrl);
            return regexResults;
        }

        private List<TapsiShopSearchProduct> ExtractSimpleProductIdsWithRegex(string body, string requestUrl)
        {
            var matches = Regex.Matches(
                body,
                @"https?://[^""']*/product/\d+/\d+|/product/\d+/\d+",
                RegexOptions.IgnoreCase);

            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match match in matches)
            {
                var path = match.Value;
                if (string.IsNullOrWhiteSpace(path))
                {
                    continue;
                }

                var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
                var candidate = segments.Length == 0 ? null : segments[^1];
                if (string.IsNullOrWhiteSpace(candidate))
                {
                    continue;
                }

                if (!long.TryParse(candidate, out _))
                {
                    continue;
                }

                ids.Add(candidate);
            }

            var results = ids.Select(id => new TapsiShopSearchProduct { SimpleProductId = id }).ToList();

            if (results.Count > 0)
            {
                var sample = string.Join(", ", ids.Take(5));
                _logger.LogInformation(
                    "HTML fallback extracted {Count} distinct simpleProductId(s) from search page. Sample: {Sample}",
                    results.Count,
                    string.IsNullOrEmpty(sample) ? "(none)" : sample);
            }
            else
            {
                _logger.LogWarning("HTML fallback found no simpleProductIds for {Url}.", requestUrl);
            }

            return results;
        }

        private static HashSet<string> ExtractSimpleProductIdsFromNextData(string html)
        {
            if (string.IsNullOrWhiteSpace(html))
            {
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }

            const string marker = "<script id=\"__NEXT_DATA__\" type=\"application/json\">";
            var startIndex = html.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (startIndex < 0)
            {
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }

            startIndex += marker.Length;
            var endTag = "</script>";
            var endIndex = html.IndexOf(endTag, startIndex, StringComparison.OrdinalIgnoreCase);
            if (endIndex < 0)
            {
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            }

            var json = html.Substring(startIndex, endIndex - startIndex);
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                using var document = JsonDocument.Parse(json);
                CollectSimpleProductIds(document.RootElement, ids);
            }
            catch (JsonException)
            {
                // Parsing failed; fall back to regex.
            }

            return ids;
        }

        private static void CollectSimpleProductIds(JsonElement element, ISet<string> ids)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in element.EnumerateObject())
                {
                    if (string.Equals(property.Name, "simpleProductId", StringComparison.OrdinalIgnoreCase))
                    {
                        if (property.Value.ValueKind == JsonValueKind.String)
                        {
                            var value = property.Value.GetString();
                            if (!string.IsNullOrWhiteSpace(value))
                            {
                                ids.Add(value);
                            }
                        }
                    }

                    if (string.Equals(property.Name, "simpleProductIds", StringComparison.OrdinalIgnoreCase)
                        && property.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in property.Value.EnumerateArray())
                        {
                            if (item.ValueKind == JsonValueKind.String)
                            {
                                var value = item.GetString();
                                if (!string.IsNullOrWhiteSpace(value))
                                {
                                    ids.Add(value);
                                }
                            }
                        }
                    }

                    CollectSimpleProductIds(property.Value, ids);
                }
            }
            else if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in element.EnumerateArray())
                {
                    CollectSimpleProductIds(item, ids);
                }
            }
        }

        private List<TapsiShopSearchProduct> ParseProducts(string body)
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;

            var results = new List<TapsiShopSearchProduct>();
            foreach (var element in EnumerateProductElements(root))
            {
                var candidates = GetCandidateElements(element);
                var id = ReadFirstString(candidates, ProductIdPropertyNames);
                if (string.IsNullOrWhiteSpace(id))
                {
                    _logger.LogDebug("Skipping search item with no id. Payload={Payload}", Truncate(element.GetRawText(), 500));
                    continue;
                }

                var name = ReadFirstString(candidates, "name", "productName", "title");
                var finalPrice = ReadFirstLong(candidates, "finalPrice", "final_price_toman", "finalPriceToman", "minimumPrice", "maximumPrice");

                string? categoryId = null;
                string? categoryName = null;
                var categoryElement = GetCategoryElement(candidates);
                if (categoryElement.HasValue)
                {
                    categoryId = ReadString(categoryElement.Value, "id", "categoryId");
                    categoryName = ReadString(categoryElement.Value, "name", "title");
                }

                results.Add(new TapsiShopSearchProduct
                {
                    SimpleProductId = id!,
                    Name = name,
                    FinalPrice = finalPrice,
                    CategoryId = categoryId,
                    CategoryName = categoryName
                });
            }

            return results;
        }

        private static bool IsServerError(HttpStatusCode statusCode)
        {
            var code = (int)statusCode;
            return code >= 500 && code <= 599;
        }

        private IEnumerable<JsonElement> EnumerateProductElements(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in element.EnumerateArray())
                {
                    yield return item;
                }
                yield break;
            }

            if (element.ValueKind != JsonValueKind.Object)
            {
                yield break;
            }

            var yielded = false;
            foreach (var propertyName in ProductArrayPropertyNames)
            {
                if (!element.TryGetProperty(propertyName, out var property))
                {
                    continue;
                }

                foreach (var child in EnumerateProductElements(property))
                {
                    yielded = true;
                    yield return child;
                }
            }

            if (!yielded)
            {
                yield return element;
            }
        }

        private static IEnumerable<JsonElement> GetCandidateElements(JsonElement element)
        {
            yield return element;

            if (element.ValueKind != JsonValueKind.Object)
            {
                yield break;
            }

            if (element.TryGetProperty("simpleProduct", out var nestedSimpleProduct) && nestedSimpleProduct.ValueKind == JsonValueKind.Object)
            {
                yield return nestedSimpleProduct;
            }

            if (element.TryGetProperty("product", out var nestedProduct) && nestedProduct.ValueKind == JsonValueKind.Object)
            {
                yield return nestedProduct;
            }
        }

        private static JsonElement? GetCategoryElement(IEnumerable<JsonElement> candidates)
        {
            foreach (var candidate in candidates)
            {
                if (candidate.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                if (candidate.TryGetProperty("category", out var category) && category.ValueKind == JsonValueKind.Object)
                {
                    return category;
                }
            }

            return null;
        }

        private static string? ReadString(JsonElement element, params string[] propertyNames)
        {
            foreach (var name in propertyNames)
            {
                if (!element.TryGetProperty(name, out var property))
                {
                    continue;
                }

                switch (property.ValueKind)
                {
                    case JsonValueKind.String:
                        return property.GetString();
                    case JsonValueKind.Number:
                        return property.ToString();
                }
            }

            return null;
        }

        private static long? ReadLong(JsonElement element, params string[] propertyNames)
        {
            foreach (var name in propertyNames)
            {
                if (!element.TryGetProperty(name, out var property))
                {
                    continue;
                }

                if (property.ValueKind == JsonValueKind.Number)
                {
                    if (property.TryGetInt64(out var longValue))
                    {
                        return longValue;
                    }

                    if (property.TryGetDecimal(out var decimalValue))
                    {
                        return (long)decimalValue;
                    }
                }
                else if (property.ValueKind == JsonValueKind.String)
                {
                    var raw = property.GetString();
                    if (long.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedLong))
                    {
                        return parsedLong;
                    }
                }
            }

            return null;
        }

        private static string? ReadFirstString(IEnumerable<JsonElement> candidates, params string[] propertyNames)
        {
            foreach (var candidate in candidates)
            {
                var value = ReadString(candidate, propertyNames);
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }

            return null;
        }

        private static long? ReadFirstLong(IEnumerable<JsonElement> candidates, params string[] propertyNames)
        {
            foreach (var candidate in candidates)
            {
                var value = ReadLong(candidate, propertyNames);
                if (value.HasValue)
                {
                    return value;
                }
            }

            return null;
        }

        private static string EnsureLeadingSlash(string path)
        {
            return string.IsNullOrWhiteSpace(path) ? "/" : path.StartsWith('/') ? path : "/" + path;
        }

        private static string? BuildSearchPageUrl(TapsiShopSearchRequest request)
        {
            if (!string.IsNullOrWhiteSpace(request.OriginalSearchUrl))
            {
                return request.OriginalSearchUrl;
            }

            var queryParts = new List<string>();
            if (request.CategoryIds?.Count > 0)
            {
                queryParts.Add($"categories={Uri.EscapeDataString(string.Join(",", request.CategoryIds))}__h");
            }

            if (request.BrandIds?.Count > 0)
            {
                queryParts.Add($"brands={Uri.EscapeDataString(string.Join(",", request.BrandIds))}");
            }

            if (!string.IsNullOrWhiteSpace(request.Term))
            {
                queryParts.Add($"title={Uri.EscapeDataString(request.Term)}");
            }

            if (queryParts.Count == 0)
            {
                return null;
            }

            return $"https://tapsi.shop/search?{string.Join("&", queryParts)}";
        }

        private static string ResolvePublicBaseAddress(TapsiShopOptions options)
        {
            var configuredBase = !string.IsNullOrWhiteSpace(options.PublicBaseAddress)
                ? options.PublicBaseAddress
                : options.PublicBaseUrl;

            var baseValue = string.IsNullOrWhiteSpace(configuredBase)
                ? "https://qcommercegw.tapsi.shop"
                : configuredBase.TrimEnd('/');

            return baseValue;
        }

        private static string Truncate(string? value, int maxLength = 300)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value.Length <= maxLength ? value : value.Substring(0, maxLength) + "...";
        }
    }
}
