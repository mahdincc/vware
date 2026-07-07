using System.Text.RegularExpressions;
using Domains.Enums;
using Microsoft.Extensions.Logging;

namespace VWare.Crawler.Service.Core.AI.Training;

/// <summary>
/// Link matcher that uses trained patterns from verified data.
/// Falls back to AI-based matching when no pattern match is found.
/// </summary>
public sealed class TrainedLinkMatcher : ILinkMatcher
{
    private readonly ILinkMatcher? _fallbackMatcher;
    private readonly ILogger<TrainedLinkMatcher> _logger;
    private readonly Dictionary<Shop, TrainedLinkModel> _models = new();

    private static readonly Dictionary<Shop, string> ShopBaseUrls = new()
    {
        [Shop.Mobile140] = "https://mobile140.com/product-single/",
        [Shop.GooshiOnline] = "https://gooshi.online/",
        [Shop.Farnaa] = "https://farnaa.com/product/",
        [Shop.TechnoLife] = "https://www.technolife.com/product-",
        [Shop.Kalamik] = "https://kalamik.com/product/",
        [Shop.Digikala] = "https://digikala.com/product/"
    };

    public TrainedLinkMatcher(
        ILogger<TrainedLinkMatcher> logger,
        ILinkMatcher? fallbackMatcher = null)
    {
        _logger = logger;
        _fallbackMatcher = fallbackMatcher;
    }

    /// <summary>
    /// Loads a trained model for a shop.
    /// </summary>
    public void LoadModel(TrainedLinkModel model)
    {
        _models[model.Shop] = model;
        _logger.LogInformation(
            "Loaded trained model for {Shop}: {Stats}",
            model.Shop, model.GetStats());
    }

    public bool IsAvailable => _models.Count > 0 || (_fallbackMatcher?.IsAvailable ?? false);

    public async Task<LinkMatchResult> FindMatchingLinksAsync(
        LinkMatchRequest request,
        CancellationToken cancellationToken = default)
    {
        var startTime = DateTime.UtcNow;

        // Try pattern-based matching first
        var patternResult = TryPatternMatch(request);

        if (patternResult.Success)
        {
            _logger.LogInformation(
                "[TRAINED] Match found for '{Title}' -> {Url} (method: {Method})",
                request.SourceTitle,
                patternResult.BestMatchUrl,
                patternResult.DebugInfo);

            return patternResult with { Elapsed = DateTime.UtcNow - startTime };
        }

        // Fall back to AI matcher if available
        if (_fallbackMatcher?.IsAvailable == true)
        {
            _logger.LogDebug(
                "[TRAINED] No pattern match for '{Title}', falling back to AI",
                request.SourceTitle);

            return await _fallbackMatcher.FindMatchingLinksAsync(request, cancellationToken);
        }

        _logger.LogDebug(
            "[TRAINED] No match found for '{Title}' (no patterns, no fallback)",
            request.SourceTitle);

        return LinkMatchResult.NoMatch(
            LinkMatchStatus.NoMatch,
            debugInfo: "No pattern match and no AI fallback available")
            with { Elapsed = DateTime.UtcNow - startTime };
    }

    public async Task<LinkValidationResult> ValidateCandidateAsync(
        ProductFeatures sourceFeatures,
        string candidateUrl,
        string candidateHtml,
        CancellationToken cancellationToken = default)
    {
        // Delegate to fallback matcher for validation
        if (_fallbackMatcher != null)
        {
            return await _fallbackMatcher.ValidateCandidateAsync(
                sourceFeatures, candidateUrl, candidateHtml, cancellationToken);
        }

        return new LinkValidationResult
        {
            IsValid = false,
            Score = 0,
            Reasons = ["no_validator_available"]
        };
    }

    /// <summary>
    /// Attempts to match using trained patterns.
    /// </summary>
    private LinkMatchResult TryPatternMatch(LinkMatchRequest request)
    {
        if (!_models.TryGetValue(request.TargetShop, out var model))
        {
            return LinkMatchResult.NoMatch(LinkMatchStatus.NoMatch, debugInfo: "no_model");
        }

        var normalizedTitle = NormalizeProductName(request.SourceTitle);

        // 1. Try exact match first
        if (model.ExactMatches.TryGetValue(normalizedTitle, out var exactUrl))
        {
            return CreateSuccessResult(exactUrl, 10.0, "exact_match");
        }

        // 2. Try slug pattern matching
        var tokens = ExtractKeyTokens(normalizedTitle);
        var bestPattern = FindBestSlugPattern(model.SlugPatterns, tokens);

        if (bestPattern != null)
        {
            return CreateSuccessResult(bestPattern.ExampleUrl, 9.0, $"pattern_match:{bestPattern.Slug}");
        }

        // 3. Try token-based slug scoring
        var scoredSlugs = ScoreSlugsFromTokens(model.TokenToSlugMap, tokens);

        if (scoredSlugs.Count > 0 && scoredSlugs[0].Score >= 3)
        {
            var bestScored = scoredSlugs[0];
            var url = BuildUrlFromSlug(request.TargetShop, bestScored.Slug);
            if (url != null)
            {
                var confidence = Math.Min(8.0, 5.0 + bestScored.Score);
                return CreateSuccessResult(url, confidence, $"token_score:{bestScored.Score}");
            }
        }

        return LinkMatchResult.NoMatch(LinkMatchStatus.NoMatch, debugInfo: "no_pattern_match");
    }

    /// <summary>
    /// Finds the best matching slug pattern for a set of tokens.
    /// </summary>
    private static LearnedSlugPattern? FindBestSlugPattern(
        IReadOnlyList<LearnedSlugPattern> patterns,
        IReadOnlySet<string> tokens)
    {
        LearnedSlugPattern? bestMatch = null;
        var bestMatchCount = 0;

        foreach (var pattern in patterns)
        {
            // Check if all required tokens are present
            var matchCount = pattern.RequiredTokens.Count(t => tokens.Contains(t));

            // Must match all required tokens
            if (matchCount == pattern.RequiredTokens.Count && matchCount > bestMatchCount)
            {
                bestMatch = pattern;
                bestMatchCount = matchCount;
            }
        }

        return bestMatchCount >= 2 ? bestMatch : null;
    }

    /// <summary>
    /// Scores slugs based on token matches.
    /// </summary>
    private static List<(string Slug, int Score)> ScoreSlugsFromTokens(
        IReadOnlyDictionary<string, List<SlugScore>> tokenToSlugMap,
        IReadOnlySet<string> tokens)
    {
        var slugScores = new Dictionary<string, int>();

        foreach (var token in tokens)
        {
            if (!tokenToSlugMap.TryGetValue(token, out var slugList))
                continue;

            foreach (var slugScore in slugList)
            {
                slugScores.TryGetValue(slugScore.Slug, out var current);
                slugScores[slugScore.Slug] = current + slugScore.Count;
            }
        }

        return slugScores
            .OrderByDescending(kv => kv.Value)
            .Select(kv => (kv.Key, kv.Value))
            .ToList();
    }

    /// <summary>
    /// Builds a full URL from a slug.
    /// </summary>
    private static string? BuildUrlFromSlug(Shop shop, string slug)
    {
        if (!ShopBaseUrls.TryGetValue(shop, out var baseUrl))
            return null;

        return baseUrl + slug;
    }

    private static LinkMatchResult CreateSuccessResult(string url, double score, string method)
    {
        return new LinkMatchResult
        {
            Success = true,
            BestMatchUrl = url,
            BestMatchScore = score,
            Status = LinkMatchStatus.Matched,
            Candidates =
            [
                new LinkCandidate
                {
                    Url = url,
                    Score = score,
                    PassesHardChecks = true,
                    DiscoveryMethod = method
                }
            ],
            DebugInfo = method
        };
    }

    private static HashSet<string> ExtractKeyTokens(string name)
    {
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Extract model patterns
        ExtractModelTokens(name, tokens);
        ExtractSpecTokens(name, tokens);

        return tokens;
    }

    private static void ExtractModelTokens(string name, HashSet<string> tokens)
    {
        // Samsung Galaxy patterns
        var galaxyMatch = Regex.Match(name, @"galaxy\s*([a-z]?\d+\s*(?:ultra|plus|\+|pro|fe|lite|max)?)", RegexOptions.IgnoreCase);
        if (galaxyMatch.Success)
        {
            tokens.Add("galaxy");
            tokens.Add(galaxyMatch.Groups[1].Value.Replace(" ", "").ToLowerInvariant());
        }

        // iPhone patterns
        var iphoneMatch = Regex.Match(name, @"iphone\s*(\d+\s*(?:pro\s*max|pro|plus|mini)?)", RegexOptions.IgnoreCase);
        if (iphoneMatch.Success)
        {
            tokens.Add("iphone");
            tokens.Add(iphoneMatch.Groups[1].Value.Replace(" ", "").ToLowerInvariant());
        }

        // Redmi patterns
        var redmiMatch = Regex.Match(name, @"redmi\s*(note\s*)?\d+\s*[a-z]?\s*(pro|plus|\+|ultra)?", RegexOptions.IgnoreCase);
        if (redmiMatch.Success)
        {
            tokens.Add("redmi");
            tokens.Add(redmiMatch.Value.Replace(" ", "").ToLowerInvariant());
        }

        // AirPods patterns
        var airpodsMatch = Regex.Match(name, @"airpods?\s*(pro\s*\d*|max|\d+)?", RegexOptions.IgnoreCase);
        if (airpodsMatch.Success)
        {
            tokens.Add("airpods");
            if (!string.IsNullOrWhiteSpace(airpodsMatch.Groups[1].Value))
            {
                tokens.Add(airpodsMatch.Groups[1].Value.Replace(" ", "").ToLowerInvariant());
            }
        }

        // Galaxy Buds patterns
        var budsMatch = Regex.Match(name, @"buds\s*(\d*\s*(pro|fe|plus|\+)?)", RegexOptions.IgnoreCase);
        if (budsMatch.Success)
        {
            tokens.Add("buds");
            if (!string.IsNullOrWhiteSpace(budsMatch.Groups[1].Value))
            {
                tokens.Add(budsMatch.Groups[1].Value.Replace(" ", "").ToLowerInvariant());
            }
        }

        // Brand tokens
        if (name.Contains("samsung", StringComparison.OrdinalIgnoreCase)) tokens.Add("samsung");
        if (name.Contains("apple", StringComparison.OrdinalIgnoreCase)) tokens.Add("apple");
        if (name.Contains("xiaomi", StringComparison.OrdinalIgnoreCase)) tokens.Add("xiaomi");

        // Variant tokens
        if (name.Contains("pro", StringComparison.OrdinalIgnoreCase)) tokens.Add("pro");
        if (name.Contains("plus", StringComparison.OrdinalIgnoreCase)) tokens.Add("plus");
        if (name.Contains("ultra", StringComparison.OrdinalIgnoreCase)) tokens.Add("ultra");
        if (name.Contains("max", StringComparison.OrdinalIgnoreCase)) tokens.Add("max");
        if (name.Contains("fe", StringComparison.OrdinalIgnoreCase)) tokens.Add("fe");
    }

    private static void ExtractSpecTokens(string name, HashSet<string> tokens)
    {
        // Storage
        var storageMatch = Regex.Match(name, @"(\d+)\s*(gb|گیگ)", RegexOptions.IgnoreCase);
        if (storageMatch.Success)
        {
            var value = int.Parse(storageMatch.Groups[1].Value);
            if (value is 32 or 64 or 128 or 256 or 512 or 1024)
            {
                tokens.Add($"{value}gb");
            }
        }

        // RAM
        var ramMatch = Regex.Match(name, @"(\d+)\s*(gb)?\s*ram", RegexOptions.IgnoreCase);
        if (ramMatch.Success)
        {
            tokens.Add($"{ramMatch.Groups[1].Value}ram");
        }

        // Network
        if (name.Contains("5g", StringComparison.OrdinalIgnoreCase))
            tokens.Add("5g");
        else if (name.Contains("4g", StringComparison.OrdinalIgnoreCase))
            tokens.Add("4g");
    }

    private static string NormalizeProductName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return string.Empty;

        var result = ConvertPersianDigits(name);
        result = Regex.Replace(result, @"\s+", " ").Trim().ToLowerInvariant();
        return result;
    }

    private static string ConvertPersianDigits(string text)
    {
        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = chars[i] switch
            {
                '۰' or '٠' => '0',
                '۱' or '١' => '1',
                '۲' or '٢' => '2',
                '۳' or '٣' => '3',
                '۴' or '٤' => '4',
                '۵' or '٥' => '5',
                '۶' or '٦' => '6',
                '۷' or '٧' => '7',
                '۸' or '٨' => '8',
                '۹' or '٩' => '9',
                _ => chars[i]
            };
        }
        return new string(chars);
    }
}
