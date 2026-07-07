using System.Text.Json;
using Anthropic.SDK;
using Anthropic.SDK.Messaging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Configuration;

namespace VWare.Crawler.Service.Core.AI;

/// <summary>
/// Claude AI client implementation for product matching and feature extraction.
/// Uses Anthropic.SDK directly when configured, or falls back to GapGPT as a backend.
/// </summary>
public sealed class ClaudeClient : IClaudeClient
{
    private readonly AnthropicClient? _client;
    private readonly IGapGptClient? _gapGptClient;
    private readonly IOllamaClient? _ollamaClient;
    private readonly ClaudeOptions _options;
    private readonly ILogger<ClaudeClient> _logger;
    private readonly bool _isAvailable;
    private readonly bool _useGapGptBackend;
    private readonly bool _useOllamaBackend;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public ClaudeClient(
        IOptions<ClaudeOptions> options,
        ILogger<ClaudeClient> logger,
        IGapGptClient? gapGptClient = null,
        IOllamaClient? ollamaClient = null)
    {
        _options = options.Value;
        _logger = logger;
        _gapGptClient = gapGptClient;
        _ollamaClient = ollamaClient;

        var apiKey = !string.IsNullOrWhiteSpace(_options.ApiKey)
            ? _options.ApiKey
            : Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");

        var directAvailable = _options.Enabled && !string.IsNullOrWhiteSpace(apiKey);

        if (directAvailable)
        {
            _client = new AnthropicClient(apiKey);
            _logger.LogInformation("Claude AI client initialized with model {Model} (direct Anthropic API)", _options.Model);
        }

        _useGapGptBackend = !directAvailable && (_gapGptClient?.IsConfigured == true);
        _useOllamaBackend = !directAvailable && !_useGapGptBackend && (_ollamaClient?.IsConfigured == true);
        _isAvailable = directAvailable || _useGapGptBackend || _useOllamaBackend;

        if (_useGapGptBackend)
        {
            _logger.LogInformation("Claude AI client using GapGPT backend with model {Model}", _options.Model);
        }
        else if (_useOllamaBackend)
        {
            _logger.LogInformation("Claude AI client using Ollama backend (local)");
        }
        else if (!_isAvailable)
        {
            _logger.LogWarning("Claude AI client is disabled - no backend available (direct API / GapGPT / Ollama)");
        }
    }

    public bool IsAvailable => _isAvailable;

    public async Task<string> SendPromptAsync(
        string prompt,
        CancellationToken cancellationToken = default)
    {
        if (!_isAvailable)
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
        if (!_isAvailable)
        {
            _logger.LogDebug("Claude not available, extracting features locally from title");
            return ExtractFeaturesFromTitle(title);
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
                "model": "full model name without brand, INCLUDING alphanumeric suffixes",
                "modelNumber": "model code if present (e.g., 'SM-A546B')",
                "variants": ["Pro", "Plus", "Ultra", "Max", "Lite", "Mini", "SE", "FE"],
                "storageGb": 128,
                "ramGb": 8,
                "network": "4G" or "5G",
                "colors": ["color names found"],
                "countryToken": "region/pack version if mentioned",
                "category": "Mobile/Tablet/Smartwatch/Headphone/etc."
            }

            CRITICAL rules:
            - Model suffixes are ESSENTIAL. "Redmi 13C" model is "Redmi 13C" (NOT "Redmi 13").
              "14C", "14T", "A5", "13C" are distinct model identifiers, not variants.
              Examples: "Xiaomi 14C" → model: "14C", "Redmi A5" → model: "Redmi A5"
            - Parse Persian/Farsi text correctly
            - Convert Persian digits (۱۲۳) to standard digits
            - Recognize common Persian brand names (شیائومی=Xiaomi, سامسونگ=Samsung, etc.)
            - Only include variants that are explicitly mentioned (Pro, Plus, Ultra etc.)
            - Do NOT put model suffixes like "C", "T", "S" into variants
            - For "رم" (RAM), extract the number: "رم 8 گیگابایت" → ramGb: 8
            - For region/pack: detect "گلوبال"=Global, "چین"=China, "ویتنام"=Vietnam,
              "هند"=India, "نسخه گلوبال"=Global, "پک چین"=China pack
            - For category: "ساعت هوشمند"=Smartwatch, "هدفون"/"ایرفون"/"هندزفری"=Headphone,
              "گوشی"/"موبایل"=Mobile, "تبلت"=Tablet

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
        if (!_isAvailable)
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

        var sourceRegion = source.CountryToken ?? "unknown";
        var candidateRegion = candidate.CountryToken ?? "unknown";

        var prompt = $$"""
            Compare these two product listings and determine if they are the EXACT same product (same SKU).

            SOURCE PRODUCT:
            - Title: {{source.Title}}
            - Brand: {{source.Brand ?? "unknown"}}
            - Model: {{source.Model ?? "unknown"}}
            - Variants: {{sourceVariants}}
            - Storage: {{sourceStorage}}
            - RAM: {{sourceRam}}
            - Network: {{sourceNetwork}}
            - Region/Pack: {{sourceRegion}}

            CANDIDATE PRODUCT:
            - Title: {{candidate.Title}}
            - Brand: {{candidate.Brand ?? "unknown"}}
            - Model: {{candidate.Model ?? "unknown"}}
            - Variants: {{candidateVariants}}
            - Storage: {{candidateStorage}}
            - RAM: {{candidateRam}}
            - Network: {{candidateNetwork}}
            - Region/Pack: {{candidateRegion}}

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
                "networkMatch": 0-0.5,
                "regionMatch": 0-0.5
            }

            Hard rejection rules - passesHardChecks MUST be false if ANY of these apply:
            1. Different brands (when both are known)
            2. Different base model identifiers. CRITICAL: Model suffixes matter!
               "Redmi 13" and "Redmi 13C" are DIFFERENT products.
               "Galaxy A54" and "Galaxy A55" are DIFFERENT products.
               "14C" and "14T" are DIFFERENT products.
            3. Different variant designations (Pro vs non-Pro, Plus vs non-Plus, Ultra vs non-Ultra)
            4. Different storage capacity (e.g., 128GB vs 256GB) when both are known
            5. Different RAM capacity (e.g., 8GB vs 12GB) when both are known
            6. Different network type (4G vs 5G)
            7. Different region/pack (Global vs China pack, Vietnam vs India) when both are known

            Return only the JSON object.
            """;

        try
        {
            var response = await SendMessageAsync(prompt, cancellationToken);
            var claudeResult = ParseMatchResponse(response);

            // Trust-but-verify: run deterministic hard checks on structured data
            // to catch cases where Claude's natural language interpretation is too lenient
            var localResult = CompareProductsLocally(source, candidate);

            if (!localResult.PassesHardChecks)
            {
                // Local deterministic check found a hard rejection that Claude missed
                _logger.LogDebug(
                    "Post-validation rejected Claude match: {Reasons}",
                    string.Join(", ", localResult.Reasons));
                return localResult;
            }

            return claudeResult;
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
        if (!_isAvailable)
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
        if (!_isAvailable)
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
                "model": "full model name INCLUDING alphanumeric suffixes (13C, 14T, A5, etc.)",
                "modelNumber": "model code",
                "variants": ["Pro", "Plus", etc.],
                "storageGb": 128,
                "ramGb": 8,
                "network": "4G" or "5G",
                "colors": ["available colors"],
                "countryToken": "region/pack if mentioned (Global, China, Vietnam, etc.)",
                "category": "product category",
                "partNumber": "SKU or part number if found"
            }

            CRITICAL rules:
            - Model suffixes matter: "Redmi 13C" → model: "Redmi 13C", "14C" → model: "14C"
            - Do NOT put model suffixes like "C", "T", "S" into variants
            - Extract region/pack info: "گلوبال"=Global, "پک چین"=China
            - Also extract from URL slug if title doesn't have enough info
            - Focus on structured data (JSON-LD, meta tags, data attributes) first
            - Parse Persian text correctly

            Return only the JSON object.
            """;

        try
        {
            var response = await SendMessageAsync(prompt, cancellationToken);
            var features = ParseFeaturesResponse(response, "");
            features = features with { SourceUrl = url };

            // Fallback: if model extraction failed, try to extract from URL slug
            if (string.IsNullOrEmpty(features.Model) && !string.IsNullOrEmpty(url))
            {
                var slugFeatures = ExtractFeaturesFromSlug(url);
                features = features with
                {
                    Brand = features.Brand ?? slugFeatures.Brand,
                    Model = features.Model ?? slugFeatures.Model,
                    StorageGb = features.StorageGb ?? slugFeatures.StorageGb,
                    RamGb = features.RamGb ?? slugFeatures.RamGb,
                    ExtractionConfidence = features.ExtractionConfidence * 0.8
                };
                _logger.LogDebug("Applied slug-based model fallback for {Url}: {Model}", url, features.Model);
            }

            return features;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to extract features from HTML with Claude");
            // Last resort: try slug extraction
            return ExtractFeaturesFromSlug(url) with { SourceUrl = url };
        }
    }

    private async Task<string> SendMessageAsync(string prompt, CancellationToken cancellationToken)
    {
        // Route 1: Direct Anthropic API
        if (_client is not null)
        {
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

            var textContent = response.Content.OfType<TextContent>().FirstOrDefault();
            if (textContent is null)
                throw new InvalidOperationException("No text content in Claude response");

            return textContent.Text;
        }

        // Route 2: GapGPT backend (OpenAI-compatible proxy supporting Claude models)
        if (_useGapGptBackend && _gapGptClient is not null)
        {
            return await _gapGptClient.SendChatAsync(
                prompt,
                model: _options.Model,
                temperature: _options.Temperature,
                maxTokens: _options.MaxTokens,
                cancellationToken: cancellationToken);
        }

        // Route 3: Local Ollama backend
        if (_useOllamaBackend && _ollamaClient is not null)
        {
            return await _ollamaClient.SendChatAsync(
                prompt,
                _options.Temperature,
                _options.MaxTokens,
                cancellationToken);
        }

        throw new InvalidOperationException(
            "Claude client not initialized - no backend available (direct API / GapGPT / Ollama)");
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

        // Region/pack check - Global vs China pack are different products
        if (!string.IsNullOrEmpty(source.CountryToken) && !string.IsNullOrEmpty(candidate.CountryToken))
        {
            var sourceRegionNorm = NormalizeRegion(source.CountryToken);
            var candidateRegionNorm = NormalizeRegion(candidate.CountryToken);
            if (!string.IsNullOrEmpty(sourceRegionNorm) && !string.IsNullOrEmpty(candidateRegionNorm))
            {
                if (!string.Equals(sourceRegionNorm, candidateRegionNorm, StringComparison.OrdinalIgnoreCase))
                {
                    return FeatureMatchResult.Reject("region_mismatch");
                }
            }
        }
        else if (!string.IsNullOrEmpty(source.CountryToken) || !string.IsNullOrEmpty(candidate.CountryToken))
        {
            score -= 0.5;
            reasons.Add("region_unknown");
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

    /// <summary>
    /// Normalizes region/country tokens for comparison.
    /// Maps Persian and English variants to canonical region names.
    /// </summary>
    private static string? NormalizeRegion(string region)
    {
        if (string.IsNullOrWhiteSpace(region))
            return null;

        var lower = region.Trim().ToLowerInvariant();

        // Map common Persian and English region names to canonical forms
        return lower switch
        {
            "global" or "گلوبال" or "جهانی" or "international" => "global",
            "china" or "چین" or "china pack" or "china version" or "cn" or "پک چین" => "china",
            "vietnam" or "ویتنام" or "vn" or "پک ویتنام" => "vietnam",
            "india" or "هند" or "in" or "پک هند" => "india",
            "korea" or "کره" or "kr" => "korea",
            "eu" or "europe" or "اروپا" => "europe",
            _ => lower
        };
    }

    /// <summary>
    /// Extracts product features from a Persian/English product title using regex patterns.
    /// Handles titles like "ایرفون بلوتوثی اپل مدل AirPods Pro 2nd Gen 2023 Type-C سفید"
    /// or "گوشی موبایل سامسونگ مدل Galaxy A54 5G دو سیم‌کارت ظرفیت 128 گیگابایت رم 8"
    /// </summary>
    private static ProductFeatures ExtractFeaturesFromTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
            return new ProductFeatures { Title = title };

        // Known brands: Persian → canonical English
        var brandMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["samsung"] = "Samsung", ["سامسونگ"] = "Samsung",
            ["apple"] = "Apple", ["اپل"] = "Apple",
            ["xiaomi"] = "Xiaomi", ["شیائومی"] = "Xiaomi",
            ["huawei"] = "Huawei", ["هوآوی"] = "Huawei", ["هواوی"] = "Huawei",
            ["honor"] = "Honor", ["آنر"] = "Honor",
            ["nokia"] = "Nokia", ["نوکیا"] = "Nokia",
            ["sony"] = "Sony", ["سونی"] = "Sony",
            ["lg"] = "LG", ["ال‌جی"] = "LG",
            ["oppo"] = "OPPO", ["اوپو"] = "OPPO",
            ["realme"] = "Realme", ["ریلمی"] = "Realme",
            ["motorola"] = "Motorola", ["موتورولا"] = "Motorola",
            ["google"] = "Google", ["گوگل"] = "Google",
            ["oneplus"] = "OnePlus", ["وان‌پلاس"] = "OnePlus",
            ["nothing"] = "Nothing", ["ناتینگ"] = "Nothing",
            ["asus"] = "ASUS", ["ایسوس"] = "ASUS",
            ["lenovo"] = "Lenovo", ["لنوو"] = "Lenovo",
            ["jbl"] = "JBL", ["جی‌بی‌ال"] = "JBL",
            ["beats"] = "Beats", ["بیتس"] = "Beats",
            ["anker"] = "Anker", ["انکر"] = "Anker",
            ["amazfit"] = "Amazfit", ["امیزفیت"] = "Amazfit",
            ["garmin"] = "Garmin", ["گارمین"] = "Garmin",
        };

        string? brand = null;
        int brandIndex = -1;

        // Tokenize by whitespace
        var tokens = title.Split(new[] { ' ', '\t', '\u200C' }, StringSplitOptions.RemoveEmptyEntries);

        // Find brand
        for (int i = 0; i < tokens.Length; i++)
        {
            if (brandMap.TryGetValue(tokens[i], out var canonical))
            {
                brand = canonical;
                brandIndex = i;
                break;
            }
        }

        // Extract model: look for "مدل" keyword or take English tokens after brand
        string? model = null;
        var modelKeywordIndex = Array.FindIndex(tokens, t =>
            t.Equals("مدل", StringComparison.Ordinal) || t.Equals("model", StringComparison.OrdinalIgnoreCase));

        if (modelKeywordIndex >= 0 && modelKeywordIndex + 1 < tokens.Length)
        {
            // Collect English/alphanumeric tokens after "مدل"
            var modelParts = new List<string>();
            for (int i = modelKeywordIndex + 1; i < tokens.Length; i++)
            {
                var t = tokens[i];
                // Stop at Persian words (warranty, color, etc.) or known stop words
                if (IsPersianStopWord(t) || IsWarrantyToken(t))
                    break;
                // Include English/alphanumeric tokens and short connectors
                if (System.Text.RegularExpressions.Regex.IsMatch(t, @"^[A-Za-z0-9\.\-\+]+$") ||
                    t.Equals("Pro", StringComparison.OrdinalIgnoreCase) ||
                    t.Equals("Plus", StringComparison.OrdinalIgnoreCase) ||
                    t.Equals("Ultra", StringComparison.OrdinalIgnoreCase) ||
                    t.Equals("Max", StringComparison.OrdinalIgnoreCase) ||
                    t.Equals("Mini", StringComparison.OrdinalIgnoreCase) ||
                    t.Equals("Lite", StringComparison.OrdinalIgnoreCase) ||
                    t.Equals("SE", StringComparison.OrdinalIgnoreCase) ||
                    t.Equals("FE", StringComparison.OrdinalIgnoreCase))
                {
                    modelParts.Add(t);
                }
                else
                    break;
            }
            if (modelParts.Count > 0)
                model = string.Join(" ", modelParts);
        }

        // Extract storage: "128 گیگابایت" or "128GB" or "128gb"
        int? storageGb = null;
        var storageMatch = System.Text.RegularExpressions.Regex.Match(
            title, @"(\d+)\s*(?:GB|گیگابایت|گیگ)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (storageMatch.Success && int.TryParse(storageMatch.Groups[1].Value, out var storage))
        {
            // Common storage values
            if (storage is 32 or 64 or 128 or 256 or 512 or 1024)
                storageGb = storage;
        }

        // Extract RAM: "رم 8" or "ram 8" or "8GB RAM"
        int? ramGb = null;
        var ramMatch = System.Text.RegularExpressions.Regex.Match(
            title, @"(?:رم|RAM)\s*(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (ramMatch.Success && int.TryParse(ramMatch.Groups[1].Value, out var ram))
        {
            if (ram is >= 1 and <= 32)
                ramGb = ram;
        }

        // Extract network: 5G or 4G
        NetworkType? network = null;
        if (System.Text.RegularExpressions.Regex.IsMatch(title, @"\b5G\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            network = NetworkType.FiveG;
        else if (System.Text.RegularExpressions.Regex.IsMatch(title, @"\b4G\b|\bLTE\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            network = NetworkType.FourG;

        // Extract region
        string? region = null;
        if (title.Contains("گلوبال") || title.Contains("Global", StringComparison.OrdinalIgnoreCase))
            region = "Global";
        else if (title.Contains("ویتنام") || title.Contains("Vietnam", StringComparison.OrdinalIgnoreCase))
            region = "Vietnam";
        else if (title.Contains("پک چین") || title.Contains("China", StringComparison.OrdinalIgnoreCase))
            region = "China";
        else if (title.Contains("هند") || title.Contains("India", StringComparison.OrdinalIgnoreCase))
            region = "India";

        // Detect category from Persian keywords
        string? category = null;
        if (title.Contains("گوشی") || title.Contains("موبایل"))
            category = "Mobile";
        else if (title.Contains("ایرفون") || title.Contains("هدفون") || title.Contains("هندزفری") || title.Contains("ایرباد"))
            category = "Headphone";
        else if (title.Contains("ساعت هوشمند") || title.Contains("اسمارت واچ"))
            category = "Smartwatch";
        else if (title.Contains("قاب") || title.Contains("کاور"))
            category = "Cover";
        else if (title.Contains("گلس") || title.Contains("محافظ صفحه"))
            category = "ScreenProtector";
        else if (title.Contains("تبلت"))
            category = "Tablet";

        // Extract variants from model
        var variants = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (model != null)
        {
            foreach (var v in new[] { "Pro", "Plus", "Ultra", "Max", "Mini", "Lite", "SE", "FE" })
            {
                if (model.Contains(v, StringComparison.OrdinalIgnoreCase))
                    variants.Add(v);
            }
        }

        return new ProductFeatures
        {
            Title = title,
            Brand = brand,
            Model = model,
            Variants = variants,
            StorageGb = storageGb,
            RamGb = ramGb,
            Network = network,
            CountryToken = region,
            Category = category,
            ExtractionConfidence = brand != null && model != null ? 6.0 : 3.0
        };
    }

    private static bool IsPersianStopWord(string token)
    {
        // Common Persian words that end model names
        return token is "سفید" or "مشکی" or "سبز" or "آبی" or "قرمز" or "بنفش" or "طوسی"
            or "صورتی" or "نارنجی" or "طلایی" or "نقره‌ای" or "کرم" or "بژ"
            or "دو" or "سه" or "دوسیم" or "سیم‌کارت" or "سیمکارت"
            or "نسخه" or "پک" or "ظرفیت" or "رنگ"
            or "گارانتی" or "ماهه" or "شرکتی" or "ماه";
    }

    private static bool IsWarrantyToken(string token)
    {
        return System.Text.RegularExpressions.Regex.IsMatch(token, @"^\d+$") &&
               int.TryParse(token, out var n) && n is >= 1 and <= 36;
    }

    /// <summary>
    /// Extracts basic product features from a URL slug as a fallback when AI extraction fails.
    /// Handles patterns like "/product/43078/mobile/xiaomi-14c-128gb-and-4gb-ram-mobile-phone"
    /// or "/categories/mobile/lp-xiaomi-redmi-a5-4g-3-64gb/"
    /// </summary>
    private static ProductFeatures ExtractFeaturesFromSlug(string url)
    {
        if (string.IsNullOrEmpty(url))
            return new ProductFeatures();

        try
        {
            var uri = new Uri(url);
            var path = Uri.UnescapeDataString(uri.AbsolutePath);

            // Get the slug portion (last meaningful segment)
            var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            var slug = segments.Length > 0 ? segments[^1] : "";

            // Remove common prefixes like "lp-"
            if (slug.StartsWith("lp-", StringComparison.OrdinalIgnoreCase))
                slug = slug[3..];

            // Remove common suffixes
            slug = System.Text.RegularExpressions.Regex.Replace(
                slug, @"-mobile-phone$|-tablet$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            // Tokenize
            var tokens = slug.Split('-', StringSplitOptions.RemoveEmptyEntries)
                .Select(t => t.Trim())
                .Where(t => t.Length > 0)
                .ToList();

            // Extract brand
            string? brand = null;
            var knownBrands = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["samsung"] = "Samsung", ["xiaomi"] = "Xiaomi", ["apple"] = "Apple",
                ["huawei"] = "Huawei", ["honor"] = "Honor", ["nokia"] = "Nokia",
                ["sony"] = "Sony", ["lg"] = "LG", ["oppo"] = "OPPO", ["realme"] = "Realme",
                ["motorola"] = "Motorola", ["google"] = "Google", ["oneplus"] = "OnePlus",
                ["nothing"] = "Nothing", ["asus"] = "ASUS", ["lenovo"] = "Lenovo"
            };

            foreach (var token in tokens)
            {
                if (knownBrands.TryGetValue(token, out var canonical))
                {
                    brand = canonical;
                    break;
                }
            }

            // Extract storage/RAM from slug patterns like "128gb", "and-4gb-ram"
            int? storageGb = null, ramGb = null;
            var storageMatch = System.Text.RegularExpressions.Regex.Match(
                slug, @"(\d+)gb(?:-and-(\d+)gb)?", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (storageMatch.Success)
            {
                storageGb = int.TryParse(storageMatch.Groups[1].Value, out var s) ? s : null;
                if (storageMatch.Groups[2].Success)
                    ramGb = int.TryParse(storageMatch.Groups[2].Value, out var r) ? r : null;
            }

            // Also try pattern like "3-64gb" (ram-storage) used by Lipak
            if (!storageGb.HasValue)
            {
                var lipakMatch = System.Text.RegularExpressions.Regex.Match(
                    slug, @"(\d+)-(\d+)gb", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (lipakMatch.Success)
                {
                    ramGb = int.TryParse(lipakMatch.Groups[1].Value, out var r) ? r : null;
                    storageGb = int.TryParse(lipakMatch.Groups[2].Value, out var s) ? s : null;
                }
            }

            // Build model from remaining tokens (exclude brand, storage/ram tokens, generic words)
            var excludeTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "mobile", "phone", "tablet", "laptop", "and", "ram", "dual", "sim",
                "gb", "4g", "5g", "lte", "handsfree", "headphone"
            };

            var modelTokens = tokens
                .Where(t => !excludeTokens.Contains(t))
                .Where(t => brand == null || !t.Equals(brand, StringComparison.OrdinalIgnoreCase))
                .Where(t => !System.Text.RegularExpressions.Regex.IsMatch(t, @"^\d+gb$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                .Where(t => !System.Text.RegularExpressions.Regex.IsMatch(t, @"^\d+$") || t.Length <= 3) // Keep short numbers like "13", "14c"
                .ToList();

            var model = modelTokens.Count > 0 ? string.Join(" ", modelTokens) : null;

            return new ProductFeatures
            {
                Brand = brand,
                Model = model,
                StorageGb = storageGb,
                RamGb = ramGb,
                ExtractionConfidence = 4.0 // Low confidence for slug-based extraction
            };
        }
        catch
        {
            return new ProductFeatures();
        }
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
