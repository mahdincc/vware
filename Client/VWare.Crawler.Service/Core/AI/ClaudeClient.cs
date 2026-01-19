using System.Text.Json;
using Anthropic.SDK;
using Anthropic.SDK.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Configuration;

namespace VWare.Crawler.Service.Core.AI;

/// <summary>
/// Claude AI client implementation for product matching and feature extraction.
/// Uses the Anthropic.SDK NuGet package.
/// </summary>
public sealed class ClaudeClient : IClaudeClient
{
    private readonly AnthropicClient? _client;
    private readonly ClaudeOptions _options;
    private readonly ILogger<ClaudeClient> _logger;
    private readonly bool _isAvailable;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public ClaudeClient(
        IOptions<ClaudeOptions> options,
        ILogger<ClaudeClient> logger)
    {
        _options = options.Value;
        _logger = logger;

        var apiKey = !string.IsNullOrWhiteSpace(_options.ApiKey)
            ? _options.ApiKey
            : Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");

        _isAvailable = _options.Enabled && !string.IsNullOrWhiteSpace(apiKey);

        if (_isAvailable)
        {
            _client = new AnthropicClient(apiKey);
            _logger.LogInformation("Claude AI client initialized with model {Model}", _options.Model);
        }
        else
        {
            _logger.LogWarning("Claude AI client is disabled or API key not configured");
        }
    }

    public bool IsAvailable => _isAvailable;

    public async Task<string> SendPromptAsync(
        string prompt,
        CancellationToken cancellationToken = default)
    {
        if (!_isAvailable || _client is null)
        {
            throw new InvalidOperationException("Claude client is not available");
        }

        return await SendMessageAsync(prompt, cancellationToken);
    }

    public async Task<ProductFeatures> ExtractFeaturesAsync(
        string title,
        IDictionary<string, string>? metadata = null,
        CancellationToken cancellationToken = default)
    {
        if (!_isAvailable || _client is null)
        {
            _logger.LogDebug("Claude not available, returning basic features from title");
            return new ProductFeatures { Title = title };
        }

        var metadataText = metadata is not null && metadata.Count > 0
            ? $"\n\nAdditional metadata:\n{string.Join("\n", metadata.Select(kv => $"- {kv.Key}: {kv.Value}"))}"
            : "";

        var prompt = $$"""
            Extract product features from this Iranian e-commerce product listing.

            Product title: {{title}}{{metadataText}}

            Return a JSON object with these fields (use null for unknown values):
            {
                "brand": "canonical brand name (Samsung, Xiaomi, Apple, Huawei, etc.)",
                "model": "base model name without brand (e.g., 'Redmi Note 13', 'Galaxy A54')",
                "modelNumber": "model code if present (e.g., 'SM-A546B')",
                "variants": ["Pro", "Plus", "Ultra", "Max", "Lite", "Mini", "SE", "FE"],
                "storageGb": 128,
                "ramGb": 8,
                "network": "4G" or "5G",
                "colors": ["color names found"],
                "countryToken": "country of origin if mentioned",
                "category": "Mobile/Tablet/Smartwatch/Headphone/etc."
            }

            Important:
            - Parse Persian/Farsi text correctly
            - Convert Persian digits (۱۲۳) to standard digits
            - Recognize common Persian brand names (شیائومی=Xiaomi, سامسونگ=Samsung, etc.)
            - Only include variants that are explicitly mentioned

            Return only the JSON object, no other text.
            """;

        try
        {
            var response = await SendMessageAsync(prompt, cancellationToken);
            return ParseFeaturesResponse(response, title);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to extract features with Claude, returning basic features");
            return new ProductFeatures { Title = title };
        }
    }

    public async Task<FeatureMatchResult> CompareProductsAsync(
        ProductFeatures source,
        ProductFeatures candidate,
        CancellationToken cancellationToken = default)
    {
        if (!_isAvailable || _client is null)
        {
            return CompareProductsLocally(source, candidate);
        }

        var sourceVariants = source.Variants.Count > 0 ? string.Join(", ", source.Variants) : "none";
        var sourceStorage = source.StorageGb.HasValue ? $"{source.StorageGb}GB" : "unknown";
        var sourceRam = source.RamGb.HasValue ? $"{source.RamGb}GB" : "unknown";
        var sourceNetwork = source.Network?.ToString() ?? "unknown";
        var candidateVariants = candidate.Variants.Count > 0 ? string.Join(", ", candidate.Variants) : "none";
        var candidateStorage = candidate.StorageGb.HasValue ? $"{candidate.StorageGb}GB" : "unknown";
        var candidateRam = candidate.RamGb.HasValue ? $"{candidate.RamGb}GB" : "unknown";
        var candidateNetwork = candidate.Network?.ToString() ?? "unknown";

        var prompt = $$"""
            Compare these two product listings and determine if they are the same product.

            SOURCE PRODUCT:
            - Title: {{source.Title}}
            - Brand: {{source.Brand ?? "unknown"}}
            - Model: {{source.Model ?? "unknown"}}
            - Variants: {{sourceVariants}}
            - Storage: {{sourceStorage}}
            - RAM: {{sourceRam}}
            - Network: {{sourceNetwork}}

            CANDIDATE PRODUCT:
            - Title: {{candidate.Title}}
            - Brand: {{candidate.Brand ?? "unknown"}}
            - Model: {{candidate.Model ?? "unknown"}}
            - Variants: {{candidateVariants}}
            - Storage: {{candidateStorage}}
            - RAM: {{candidateRam}}
            - Network: {{candidateNetwork}}

            Return a JSON object:
            {
                "score": 0-10 (10 = exact match, 0 = completely different),
                "passesHardChecks": true/false (false if definitely different products),
                "reasons": ["list of reasons for score adjustments"],
                "brandMatch": 0-2,
                "modelMatch": 0-3,
                "variantMatch": 0-1,
                "storageMatch": 0-1,
                "ramMatch": 0-1,
                "networkMatch": 0-0.5
            }

            Hard rejection rules (passesHardChecks = false):
            - Different brands (when both are known)
            - Different base model numbers
            - Different variants (Pro vs non-Pro)
            - Different storage/RAM when both known
            - Different network type (4G vs 5G)

            Return only the JSON object.
            """;

        try
        {
            var response = await SendMessageAsync(prompt, cancellationToken);
            return ParseMatchResponse(response);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to compare products with Claude, using local comparison");
            return CompareProductsLocally(source, candidate);
        }
    }

    public async Task<IReadOnlyList<string>> GenerateSearchQueriesAsync(
        ProductFeatures features,
        string targetShop,
        CancellationToken cancellationToken = default)
    {
        if (!_isAvailable || _client is null)
        {
            return GenerateSearchQueriesLocally(features);
        }

        var featVariants = features.Variants.Count > 0 ? string.Join(", ", features.Variants) : "none";
        var featStorage = features.StorageGb.HasValue ? $"{features.StorageGb}GB" : "unknown";
        var featRam = features.RamGb.HasValue ? $"{features.RamGb}GB" : "unknown";

        var prompt = $"""
            Generate search queries to find this product on {targetShop} (Iranian e-commerce site).

            Product:
            - Brand: {features.Brand ?? "unknown"}
            - Model: {features.Model ?? "unknown"}
            - Variants: {featVariants}
            - Storage: {featStorage}
            - RAM: {featRam}

            Return a JSON array of 3-5 search queries, ordered from most specific to most general.
            Each query should be optimized for Iranian e-commerce search (can use Persian or English).

            Example: ["Samsung Galaxy A54 256GB", "Galaxy A54 256", "Samsung A54", "A54 5G"]

            Return only the JSON array.
            """;

        try
        {
            var response = await SendMessageAsync(prompt, cancellationToken);
            var queries = JsonSerializer.Deserialize<List<string>>(response, JsonOptions);
            return queries ?? GenerateSearchQueriesLocally(features);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to generate search queries with Claude, using local generation");
            return GenerateSearchQueriesLocally(features);
        }
    }

    public async Task<ProductFeatures> ExtractFromHtmlAsync(
        string html,
        string url,
        CancellationToken cancellationToken = default)
    {
        if (!_isAvailable || _client is null)
        {
            return new ProductFeatures { SourceUrl = url };
        }

        // Truncate HTML to avoid token limits
        var truncatedHtml = html.Length > 15000 ? html[..15000] + "..." : html;

        var prompt = $$"""
            Extract product information from this Iranian e-commerce product page HTML.

            URL: {{url}}

            HTML (truncated):
            {{truncatedHtml}}

            Return a JSON object with product features:
            {
                "title": "product title",
                "brand": "brand name",
                "model": "model name",
                "modelNumber": "model code",
                "variants": ["Pro", "Plus", etc.],
                "storageGb": 128,
                "ramGb": 8,
                "network": "4G" or "5G",
                "colors": ["available colors"],
                "category": "product category",
                "partNumber": "SKU or part number if found"
            }

            Focus on structured data (JSON-LD, meta tags, data attributes) first.
            Parse Persian text correctly.

            Return only the JSON object.
            """;

        try
        {
            var response = await SendMessageAsync(prompt, cancellationToken);
            var features = ParseFeaturesResponse(response, "");
            return features with { SourceUrl = url };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to extract features from HTML with Claude");
            return new ProductFeatures { SourceUrl = url };
        }
    }

    private async Task<string> SendMessageAsync(string prompt, CancellationToken cancellationToken)
    {
        if (_client is null)
            throw new InvalidOperationException("Claude client not initialized");

        var parameters = new MessageParameters
        {
            MaxTokens = _options.MaxTokens,
            Model = _options.Model,
            Messages = new List<Message>
            {
                new Message(RoleType.User, prompt)
            }
        };

        var response = await _client.Messages.GetClaudeMessageAsync(parameters, cancellationToken);

        if (response.Content == null || response.Content.Count == 0)
            throw new InvalidOperationException("Empty response from Claude");

        // Extract text from the first text content block
        var textContent = response.Content.OfType<TextContent>().FirstOrDefault();
        if (textContent is null)
            throw new InvalidOperationException("No text content in Claude response");

        return textContent.Text;
    }

    private ProductFeatures ParseFeaturesResponse(string response, string originalTitle)
    {
        try
        {
            // Clean up response (remove markdown code blocks if present)
            var json = response.Trim();
            if (json.StartsWith("```", StringComparison.Ordinal))
            {
                var lines = json.Split('\n');
                json = string.Join('\n', lines.Skip(1).Take(lines.Length - 2));
            }

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            return new ProductFeatures
            {
                Title = originalTitle,
                Brand = GetStringOrNull(root, "brand"),
                Model = GetStringOrNull(root, "model"),
                ModelNumber = GetStringOrNull(root, "modelNumber"),
                Variants = GetStringSet(root, "variants"),
                StorageGb = GetIntOrNull(root, "storageGb"),
                RamGb = GetIntOrNull(root, "ramGb"),
                Network = ParseNetwork(GetStringOrNull(root, "network")),
                Colors = GetStringList(root, "colors"),
                CountryToken = GetStringOrNull(root, "countryToken"),
                Category = GetStringOrNull(root, "category"),
                PartNumber = GetStringOrNull(root, "partNumber")
            };
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse Claude response as JSON");
            return new ProductFeatures { Title = originalTitle };
        }
    }

    private FeatureMatchResult ParseMatchResponse(string response)
    {
        try
        {
            var json = response.Trim();
            if (json.StartsWith("```", StringComparison.Ordinal))
            {
                var lines = json.Split('\n');
                json = string.Join('\n', lines.Skip(1).Take(lines.Length - 2));
            }

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var score = root.TryGetProperty("score", out var scoreProp) ? scoreProp.GetDouble() : 0;
            var passesHardChecks = root.TryGetProperty("passesHardChecks", out var passesProp) && passesProp.GetBoolean();
            var reasons = GetStringList(root, "reasons");

            var featureScores = new FeatureScores
            {
                Brand = root.TryGetProperty("brandMatch", out var brandProp) ? brandProp.GetDouble() : 0,
                Model = root.TryGetProperty("modelMatch", out var modelProp) ? modelProp.GetDouble() : 0,
                Variant = root.TryGetProperty("variantMatch", out var variantProp) ? variantProp.GetDouble() : 0,
                Storage = root.TryGetProperty("storageMatch", out var storageProp) ? storageProp.GetDouble() : 0,
                Ram = root.TryGetProperty("ramMatch", out var ramProp) ? ramProp.GetDouble() : 0,
                Network = root.TryGetProperty("networkMatch", out var networkProp) ? networkProp.GetDouble() : 0
            };

            return new FeatureMatchResult
            {
                Score = score,
                PassesHardChecks = passesHardChecks,
                Reasons = reasons,
                FeatureScores = featureScores
            };
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse match response");
            return FeatureMatchResult.Reject("parse_error");
        }
    }

    private static FeatureMatchResult CompareProductsLocally(ProductFeatures source, ProductFeatures candidate)
    {
        var reasons = new List<string>();
        double score = 10.0;

        // Hard rejection checks
        if (!string.IsNullOrEmpty(source.Brand) && !string.IsNullOrEmpty(candidate.Brand))
        {
            if (!string.Equals(source.Brand, candidate.Brand, StringComparison.OrdinalIgnoreCase))
            {
                return FeatureMatchResult.Reject("brand_mismatch");
            }
        }
        else
        {
            score -= 1.0;
            reasons.Add("brand_unknown");
        }

        if (!string.IsNullOrEmpty(source.Model) && !string.IsNullOrEmpty(candidate.Model))
        {
            if (!ModelsMatch(source.Model, candidate.Model))
            {
                return FeatureMatchResult.Reject("model_mismatch");
            }
        }
        else
        {
            score -= 2.0;
            reasons.Add("model_unknown");
        }

        // Variant check
        if (source.Variants.Count > 0 && candidate.Variants.Count > 0)
        {
            if (!source.Variants.SetEquals(candidate.Variants))
            {
                return FeatureMatchResult.Reject("variant_mismatch");
            }
        }
        else if (source.Variants.Count != candidate.Variants.Count)
        {
            score -= 1.5;
            reasons.Add("variant_count_mismatch");
        }

        // Storage check
        if (source.StorageGb.HasValue && candidate.StorageGb.HasValue)
        {
            if (source.StorageGb != candidate.StorageGb)
            {
                return FeatureMatchResult.Reject("storage_mismatch");
            }
        }
        else
        {
            score -= 0.5;
            reasons.Add("storage_unknown");
        }

        // RAM check
        if (source.RamGb.HasValue && candidate.RamGb.HasValue)
        {
            if (source.RamGb != candidate.RamGb)
            {
                return FeatureMatchResult.Reject("ram_mismatch");
            }
        }
        else
        {
            score -= 0.5;
            reasons.Add("ram_unknown");
        }

        // Network check
        if (source.Network.HasValue && candidate.Network.HasValue)
        {
            if (source.Network != candidate.Network)
            {
                return FeatureMatchResult.Reject("network_mismatch");
            }
        }

        score = Math.Max(0, Math.Min(10, score));

        return FeatureMatchResult.Match(score, new FeatureScores(), reasons);
    }

    private static bool ModelsMatch(string model1, string model2)
    {
        var normalized1 = NormalizeModelName(model1);
        var normalized2 = NormalizeModelName(model2);
        return normalized1.Equals(normalized2, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeModelName(string model)
    {
        return model
            .ToLowerInvariant()
            .Replace("-", " ", StringComparison.Ordinal)
            .Replace("_", " ", StringComparison.Ordinal)
            .Trim();
    }

    private static IReadOnlyList<string> GenerateSearchQueriesLocally(ProductFeatures features)
    {
        var queries = new List<string>();

        // Most specific: brand + model + specs
        if (!string.IsNullOrEmpty(features.Brand) && !string.IsNullOrEmpty(features.Model))
        {
            var specific = $"{features.Brand} {features.Model}";
            if (features.Variants.Count > 0)
                specific += $" {string.Join(" ", features.Variants)}";
            if (features.StorageGb.HasValue)
                specific += $" {features.StorageGb}GB";
            queries.Add(specific);
        }

        // Brand + model only
        if (!string.IsNullOrEmpty(features.Brand) && !string.IsNullOrEmpty(features.Model))
        {
            queries.Add($"{features.Brand} {features.Model}");
        }

        // Model only
        if (!string.IsNullOrEmpty(features.Model))
        {
            queries.Add(features.Model);
        }

        // Fallback to title keywords
        if (queries.Count == 0 && !string.IsNullOrEmpty(features.Title))
        {
            queries.Add(features.Title);
        }

        return queries;
    }

    private static string? GetStringOrNull(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String)
        {
            var value = prop.GetString();
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
        return null;
    }

    private static int? GetIntOrNull(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var prop))
        {
            if (prop.ValueKind == JsonValueKind.Number)
                return prop.GetInt32();
            if (prop.ValueKind == JsonValueKind.String && int.TryParse(prop.GetString(), out var parsed))
                return parsed;
        }
        return null;
    }

    private static HashSet<string> GetStringSet(JsonElement element, string propertyName)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (element.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in prop.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    var value = item.GetString();
                    if (!string.IsNullOrWhiteSpace(value))
                        set.Add(value);
                }
            }
        }
        return set;
    }

    private static List<string> GetStringList(JsonElement element, string propertyName)
    {
        var list = new List<string>();
        if (element.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in prop.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    var value = item.GetString();
                    if (!string.IsNullOrWhiteSpace(value))
                        list.Add(value);
                }
            }
        }
        return list;
    }

    private static NetworkType? ParseNetwork(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return value.ToUpperInvariant() switch
        {
            "5G" => NetworkType.FiveG,
            "4G" or "LTE" => NetworkType.FourG,
            _ => null
        };
    }
}
