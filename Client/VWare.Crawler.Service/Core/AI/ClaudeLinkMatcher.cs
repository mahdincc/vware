using System.Diagnostics;
using System.Net;
using Domains.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Configuration;

namespace VWare.Crawler.Service.Core.AI;

/// <summary>
/// AI-powered link matcher using Claude for product matching across shops.
/// </summary>
public sealed class ClaudeLinkMatcher : ILinkMatcher
{
    private readonly IClaudeClient _claudeClient;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ClaudeOptions _options;
    private readonly ILogger<ClaudeLinkMatcher> _logger;

    private static readonly Dictionary<Shop, string> ShopBaseUrls = new()
    {
        [Shop.Kalamik] = "https://www.kalamik.com",
        [Shop.Mobile140] = "https://mobile140.com",
        [Shop.GooshiOnline] = "https://gooshionline.com",
        [Shop.Farnaa] = "https://farnaa.com",
        [Shop.Lipak] = "https://lipak.com",
        [Shop.TechnoLife] = "https://technolife.ir",
        [Shop.SnappShop] = "https://snappshop.ir",
        [Shop.Digikala] = "https://digikala.com",
        [Shop.NineteenKala] = "https://www.19kala.com",
        [Shop.Zitro] = "https://zitro.ir",
        [Shop.Kalatik] = "https://kalatik.com"
    };

    private static readonly Dictionary<Shop, string> ShopSearchPatterns = new()
    {
        [Shop.Kalamik] = "https://www.kalamik.com/fa/search?q={0}",
        [Shop.Mobile140] = "https://mobile140.com/search?q={0}",
        [Shop.GooshiOnline] = "https://gooshionline.com/search?q={0}",
        [Shop.Farnaa] = "https://farnaa.com/search/{0}",
        [Shop.Lipak] = "https://lipak.com/search/?s={0}",
        [Shop.TechnoLife] = "https://technolife.ir/search/{0}",
        [Shop.SnappShop] = "https://snappshop.ir/search?q={0}",
        [Shop.Digikala] = "https://digikala.com/search/?q={0}",
        [Shop.NineteenKala] = "https://www.19kala.com/product/search?search={0}",
        [Shop.Zitro] = "https://zitro.ir/shop?search={0}",
        [Shop.Kalatik] = "https://kalatik.com/?s={0}&post_type=product"
    };

    public ClaudeLinkMatcher(
        IClaudeClient claudeClient,
        IHttpClientFactory httpClientFactory,
        IOptions<ClaudeOptions> options,
        ILogger<ClaudeLinkMatcher> logger)
    {
        _claudeClient = claudeClient;
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    public bool IsAvailable => _options.Enabled && _claudeClient.IsAvailable;

    public async Task<LinkMatchResult> FindMatchingLinksAsync(
        LinkMatchRequest request,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();

        if (!IsAvailable)
        {
            _logger.LogDebug("Link matcher not available, returning service unavailable");
            return LinkMatchResult.NoMatch(LinkMatchStatus.ServiceUnavailable);
        }

        try
        {
            // Step 1: Extract features from source product
            var sourceFeatures = request.SourceFeatures
                ?? await _claudeClient.ExtractFeaturesAsync(
                    request.SourceTitle,
                    request.SourceMetadata,
                    cancellationToken);

            if (string.IsNullOrEmpty(sourceFeatures.Brand) && string.IsNullOrEmpty(sourceFeatures.Model))
            {
                _logger.LogWarning(
                    "Failed to extract meaningful features from source: {Title}",
                    request.SourceTitle);
                return LinkMatchResult.NoMatch(
                    LinkMatchStatus.ExtractionFailed,
                    debugInfo: "Could not extract brand or model from source");
            }

            _logger.LogDebug(
                "Extracted source features: {Signature}",
                sourceFeatures.ToSignature());

            // Step 2: Generate search queries
            var shopName = request.TargetShop.ToString();
            var searchQueries = await _claudeClient.GenerateSearchQueriesAsync(
                sourceFeatures,
                shopName,
                cancellationToken);

            _logger.LogDebug(
                "Generated {Count} search queries for {Shop}",
                searchQueries.Count,
                shopName);

            // Step 3: Find candidates (use provided or search)
            var candidateUrls = request.CandidateUrls?.ToList()
                ?? await SearchForCandidatesAsync(
                    request.TargetShop,
                    searchQueries,
                    cancellationToken);

            if (candidateUrls.Count == 0)
            {
                _logger.LogDebug("No candidates found for {Shop}", shopName);
                return LinkMatchResult.NoMatch(
                    LinkMatchStatus.NoSearchResults,
                    debugInfo: $"No candidates found with queries: {string.Join(", ", searchQueries)}");
            }

            // Step 4: Evaluate candidates
            var candidates = new List<LinkCandidate>();
            var httpClient = _httpClientFactory.CreateClient("CrawlerClient");

            foreach (var url in candidateUrls.Take(request.MaxCandidates))
            {
                try
                {
                    var candidate = await EvaluateCandidateAsync(
                        sourceFeatures,
                        url,
                        httpClient,
                        cancellationToken);

                    candidates.Add(candidate);

                    // Early exit if we find a high-confidence match
                    if (candidate.Score >= 9.0 && candidate.PassesHardChecks)
                    {
                        _logger.LogDebug(
                            "Found high-confidence match: {Url} (score: {Score})",
                            url,
                            candidate.Score);
                        break;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to evaluate candidate: {Url}", url);
                    candidates.Add(new LinkCandidate
                    {
                        Url = url,
                        Score = 0,
                        PassesHardChecks = false,
                        Reasons = [$"evaluation_error: {ex.Message}"]
                    });
                }
            }

            // Step 5: Select best match
            var bestCandidate = candidates
                .Where(c => c.PassesHardChecks && c.Score >= request.MinConfidence)
                .OrderByDescending(c => c.Score)
                .FirstOrDefault();

            stopwatch.Stop();

            if (bestCandidate is not null)
            {
                _logger.LogInformation(
                    "Found matching link for {Source}: {Url} (score: {Score:F1}) in {Elapsed}ms",
                    sourceFeatures.ToSignature(),
                    bestCandidate.Url,
                    bestCandidate.Score,
                    stopwatch.ElapsedMilliseconds);

                return LinkMatchResult.Found(
                    bestCandidate.Url,
                    bestCandidate.Score,
                    candidates,
                    sourceFeatures,
                    searchQueries) with { Elapsed = stopwatch.Elapsed };
            }

            // Check if we have candidates but they're below threshold
            var bestBelow = candidates
                .Where(c => c.PassesHardChecks)
                .OrderByDescending(c => c.Score)
                .FirstOrDefault();

            if (bestBelow is not null)
            {
                _logger.LogDebug(
                    "Best candidate below threshold: {Url} (score: {Score:F1}, min: {Min})",
                    bestBelow.Url,
                    bestBelow.Score,
                    request.MinConfidence);

                return LinkMatchResult.NoMatch(
                    LinkMatchStatus.LowConfidence,
                    candidates,
                    $"Best score {bestBelow.Score:F1} below threshold {request.MinConfidence}") with
                {
                    SourceFeatures = sourceFeatures,
                    SearchQueries = searchQueries,
                    Elapsed = stopwatch.Elapsed
                };
            }

            return LinkMatchResult.NoMatch(
                LinkMatchStatus.NoMatch,
                candidates,
                "All candidates failed hard checks") with
            {
                SourceFeatures = sourceFeatures,
                SearchQueries = searchQueries,
                Elapsed = stopwatch.Elapsed
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during link matching for: {Title}", request.SourceTitle);
            return LinkMatchResult.NoMatch(
                LinkMatchStatus.Error,
                debugInfo: ex.Message) with { Elapsed = stopwatch.Elapsed };
        }
    }

    public async Task<LinkValidationResult> ValidateCandidateAsync(
        ProductFeatures sourceFeatures,
        string candidateUrl,
        string candidateHtml,
        CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            return new LinkValidationResult
            {
                IsValid = false,
                Score = 0,
                Reasons = ["service_unavailable"]
            };
        }

        try
        {
            // Extract features from candidate HTML
            var candidateFeatures = await _claudeClient.ExtractFromHtmlAsync(
                candidateHtml,
                candidateUrl,
                cancellationToken);

            // Compare features
            var matchResult = await _claudeClient.CompareProductsAsync(
                sourceFeatures,
                candidateFeatures,
                cancellationToken);

            var isValid = matchResult.PassesHardChecks && matchResult.Score >= _options.MinMatchConfidence;

            return new LinkValidationResult
            {
                IsValid = isValid,
                Score = matchResult.Score,
                CandidateFeatures = candidateFeatures,
                MatchResult = matchResult,
                Reasons = matchResult.Reasons
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to validate candidate: {Url}", candidateUrl);
            return new LinkValidationResult
            {
                IsValid = false,
                Score = 0,
                Reasons = [$"validation_error: {ex.Message}"]
            };
        }
    }

    private async Task<List<string>> SearchForCandidatesAsync(
        Shop shop,
        IReadOnlyList<string> queries,
        CancellationToken cancellationToken)
    {
        var candidates = new HashSet<string>();

        if (!ShopSearchPatterns.TryGetValue(shop, out var searchPattern))
        {
            _logger.LogWarning("No search pattern configured for shop: {Shop}", shop);
            return [];
        }

        var httpClient = _httpClientFactory.CreateClient("CrawlerClient");

        foreach (var query in queries.Take(3)) // Limit search queries
        {
            try
            {
                var searchUrl = string.Format(searchPattern, WebUtility.UrlEncode(query));

                var response = await httpClient.GetAsync(searchUrl, cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogDebug(
                        "Search request failed for {Shop}: {Status}",
                        shop,
                        response.StatusCode);
                    continue;
                }

                var html = await response.Content.ReadAsStringAsync(cancellationToken);

                // Extract product URLs from search results
                var urls = ExtractProductUrls(html, shop);
                foreach (var url in urls)
                {
                    candidates.Add(url);
                }

                if (candidates.Count >= _options.MaxCandidatesPerProduct)
                    break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Search failed for query: {Query}", query);
            }
        }

        return candidates.Take(_options.MaxCandidatesPerProduct).ToList();
    }

    private async Task<LinkCandidate> EvaluateCandidateAsync(
        ProductFeatures sourceFeatures,
        string candidateUrl,
        HttpClient httpClient,
        CancellationToken cancellationToken)
    {
        // Fetch candidate page
        var response = await httpClient.GetAsync(candidateUrl, cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            return new LinkCandidate
            {
                Url = candidateUrl,
                Score = 0,
                PassesHardChecks = false,
                Reasons = [$"http_error: {response.StatusCode}"]
            };
        }

        var html = await response.Content.ReadAsStringAsync(cancellationToken);

        // Extract features from candidate
        var candidateFeatures = await _claudeClient.ExtractFromHtmlAsync(
            html,
            candidateUrl,
            cancellationToken);

        // Compare with source
        var matchResult = await _claudeClient.CompareProductsAsync(
            sourceFeatures,
            candidateFeatures,
            cancellationToken);

        return new LinkCandidate
        {
            Url = candidateUrl,
            Title = candidateFeatures.Title,
            Score = matchResult.Score,
            PassesHardChecks = matchResult.PassesHardChecks,
            Features = candidateFeatures,
            Reasons = matchResult.Reasons,
            DiscoveryMethod = "search"
        };
    }

    private static List<string> ExtractProductUrls(string html, Shop shop)
    {
        var urls = new List<string>();

        if (!ShopBaseUrls.TryGetValue(shop, out var baseUrl))
            return urls;

        // Simple regex-based URL extraction
        // In production, this would use HtmlAgilityPack with shop-specific selectors
        var patterns = shop switch
        {
            // Kalamik: /fa/product/{persian-slug}
            Shop.Kalamik => new[] { @"href=""(/fa/product/[^""]+)""", @"href=""(https://www\.kalamik\.com/fa/product/[^""]+)""" },
            // Mobile140: /product-single/{slug} or /p/{slug}
            Shop.Mobile140 => new[] { @"href=""(/product-single/[^""]+)""", @"href=""(/p/[^""]+)""" },
            Shop.GooshiOnline => new[] { @"href=""(/product/[^""]+)""" },
            // Farnaa: /product/{id}/{slug}
            Shop.Farnaa => new[] { @"href=""(/product/\d+/[^""]+)""" },
            // Lipak: /categories/{category}/{lp-slug}/
            Shop.Lipak => new[] { @"href=""(/categories/[^/]+/lp-[^""]+)""", @"href=""(https://lipak\.com/categories/[^/]+/lp-[^""]+)""" },
            Shop.TechnoLife => new[] { @"href=""(/product/[^""]+)""" },
            Shop.SnappShop => new[] { @"href=""(/product/[^""]+)""" },
            Shop.Digikala => new[] { @"href=""(/product/dkp-[^""]+)""" },
            // 19kala: /{slug}.html or /{slug}
            Shop.NineteenKala => new[] { @"href=""(/[^""]+\.html)""", @"href=""(https://www\.19kala\.com/[^""]+\.html)""" },
            // Zitro: /products/{id}/{slug}
            Shop.Zitro => new[] { @"href=""(/products/\d+/[^""]+)""" },
            // Kalatik: /product/{id}/{slug}
            Shop.Kalatik => new[] { @"href=""(/product/\d+/[^""]+)""", @"href=""(https://kalatik\.com/product/\d+/[^""]+)""" },
            _ => Array.Empty<string>()
        };

        foreach (var pattern in patterns)
        {
            var matches = System.Text.RegularExpressions.Regex.Matches(html, pattern);
            foreach (System.Text.RegularExpressions.Match match in matches)
            {
                if (match.Groups.Count > 1)
                {
                    var path = match.Groups[1].Value;
                    var fullUrl = baseUrl.TrimEnd('/') + path;
                    if (!urls.Contains(fullUrl))
                        urls.Add(fullUrl);
                }
            }
        }

        return urls;
    }
}
