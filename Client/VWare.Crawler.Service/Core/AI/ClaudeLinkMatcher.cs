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
        [Shop.Kalatik] = "https://kalatik.com",
        [Shop.Moboniaz] = "https://moboniaz.com"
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
        [Shop.Kalatik] = "https://kalatik.com/?s={0}&post_type=product",
        [Shop.Moboniaz] = "https://moboniaz.com/?s={0}&post_type=product"
    };

    /// <summary>
    /// Category-specific browse URLs for shops that organize products by category pages.
    /// Used as fallback when search doesn't return results (e.g., non-mobile categories).
    /// Key: (Shop, Category) → browse URL pattern with {0} = search query for page search.
    /// </summary>
    private static readonly Dictionary<(Shop, string), string[]> ShopCategoryBrowseUrls = new()
    {
        // Farnaa category browse pages
        [(Shop.Farnaa, "Smartwatch")] = ["https://farnaa.com/category/smartwatch?q={0}"],
        [(Shop.Farnaa, "Headphone")] = ["https://farnaa.com/category/handsfree?q={0}", "https://farnaa.com/category/headphone?q={0}"],
        [(Shop.Farnaa, "Tablet")] = ["https://farnaa.com/category/tablet?q={0}"],
        [(Shop.Farnaa, "Laptop")] = ["https://farnaa.com/category/laptop?q={0}"],

        // Lipak category browse pages
        [(Shop.Lipak, "Headphone")] = ["https://lipak.com/categories/hands-free/?s={0}"],
        [(Shop.Lipak, "Smartwatch")] = ["https://lipak.com/categories/smart-watch/?s={0}"],
        [(Shop.Lipak, "Tablet")] = ["https://lipak.com/categories/tablet/?s={0}"],
        [(Shop.Lipak, "Laptop")] = ["https://lipak.com/categories/laptop/?s={0}"],
        [(Shop.Lipak, "Speaker")] = ["https://lipak.com/categories/speaker/?s={0}"],
        [(Shop.Lipak, "PowerBank")] = ["https://lipak.com/categories/power-bank/?s={0}"],
        [(Shop.Lipak, "Console")] = ["https://lipak.com/categories/console/?s={0}"],
    };

    /// <summary>
    /// Maps product categories to shop-specific search term adjustments.
    /// Some shops use different terminology (e.g., "handsfree" instead of "headphone").
    /// </summary>
    private static readonly Dictionary<(Shop, string), string[]> ShopCategorySearchTerms = new()
    {
        [(Shop.Lipak, "Headphone")] = ["handsfree", "هندزفری"],
        [(Shop.Farnaa, "Headphone")] = ["handsfree", "هدفون"],
        [(Shop.Lipak, "Smartwatch")] = ["smart watch", "ساعت هوشمند"],
        [(Shop.Farnaa, "Smartwatch")] = ["smartwatch", "ساعت هوشمند"],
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

    // Always available: ClaudeClient has local deterministic fallbacks
    // for all methods (feature extraction, comparison, search queries)
    public bool IsAvailable => true;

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
                    sourceFeatures,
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
        ProductFeatures sourceFeatures,
        CancellationToken cancellationToken)
    {
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!ShopSearchPatterns.TryGetValue(shop, out var searchPattern))
        {
            _logger.LogWarning("No search pattern configured for shop: {Shop}", shop);
            return [];
        }

        var httpClient = _httpClientFactory.CreateClient("CrawlerClient");
        var category = sourceFeatures.Category ?? "Mobile";

        // Phase 1: Standard search with generated queries
        foreach (var query in queries.Take(3))
        {
            await SearchAndExtractAsync(
                httpClient, string.Format(searchPattern, WebUtility.UrlEncode(query)),
                shop, candidates, cancellationToken);

            if (candidates.Count >= _options.MaxCandidatesPerProduct)
                return candidates.Take(_options.MaxCandidatesPerProduct).ToList();
        }

        // Phase 2: Category-specific browse pages (fallback for non-mobile categories
        // or when standard search returns no results)
        if (candidates.Count == 0 || !category.Equals("Mobile", StringComparison.OrdinalIgnoreCase))
        {
            if (ShopCategoryBrowseUrls.TryGetValue((shop, category), out var browsePatterns))
            {
                // Use the first/most specific search query for category browse
                var browseQuery = queries.FirstOrDefault() ?? sourceFeatures.Model ?? "";
                foreach (var browsePattern in browsePatterns)
                {
                    var browseUrl = string.Format(browsePattern, WebUtility.UrlEncode(browseQuery));

                    _logger.LogDebug(
                        "Trying category browse URL for {Shop}/{Category}: {Url}",
                        shop, category, browseUrl);

                    await SearchAndExtractAsync(
                        httpClient, browseUrl, shop, candidates, cancellationToken);

                    if (candidates.Count >= _options.MaxCandidatesPerProduct)
                        return candidates.Take(_options.MaxCandidatesPerProduct).ToList();
                }
            }
        }

        // Phase 3: Shop-specific category search terms (fallback for shops that use
        // different terminology, e.g., "handsfree" instead of "headphone")
        if (candidates.Count == 0)
        {
            if (ShopCategorySearchTerms.TryGetValue((shop, category), out var categoryTerms))
            {
                var brand = sourceFeatures.Brand ?? "";
                var model = sourceFeatures.Model ?? "";

                foreach (var term in categoryTerms)
                {
                    var categoryQuery = $"{brand} {model} {term}".Trim();
                    var searchUrl = string.Format(searchPattern, WebUtility.UrlEncode(categoryQuery));

                    _logger.LogDebug(
                        "Trying category-term search for {Shop}: {Query}",
                        shop, categoryQuery);

                    await SearchAndExtractAsync(
                        httpClient, searchUrl, shop, candidates, cancellationToken);

                    if (candidates.Count >= _options.MaxCandidatesPerProduct)
                        break;
                }
            }
        }

        return candidates.Take(_options.MaxCandidatesPerProduct).ToList();
    }

    private async Task SearchAndExtractAsync(
        HttpClient httpClient,
        string searchUrl,
        Shop shop,
        HashSet<string> candidates,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await httpClient.GetAsync(searchUrl, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogDebug(
                    "Search request failed for {Shop}: {Status} ({Url})",
                    shop, response.StatusCode, searchUrl);
                return;
            }

            var html = await response.Content.ReadAsStringAsync(cancellationToken);
            var urls = ExtractProductUrls(html, shop);
            foreach (var url in urls)
            {
                candidates.Add(url);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Search failed for URL: {Url}", searchUrl);
        }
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
            // Farnaa: /product/{id}/{category}/{slug}
            Shop.Farnaa => new[] { @"href=""(/product/\d+/[^""]+)""", @"href=""(https://farnaa\.com/product/\d+/[^""]+)""" },
            // Lipak: /categories/{category}/lp-{slug}/ - handles both English and Persian (URL-encoded) slugs
            Shop.Lipak => new[]
            {
                @"href=""(/categories/[^/]+/lp-[^""]+)""",
                @"href=""(https://lipak\.com/categories/[^/]+/lp-[^""]+)""",
                // Persian/URL-encoded slugs (e.g., %D9%87%D8%AF%D9%81%D9%88%D9%86)
                @"href=""(/categories/[^/]+/[^""]*lp-[^""]+)""",
                // Match Lipak product URLs with non-ASCII (Persian) characters directly
                @"href=[""'](/categories/[^/]+/lp-[^""']+)[""']",
                @"href=[""'](https://lipak\.com/categories/[^/]+/lp-[^""']+)[""']"
            },
            Shop.TechnoLife => new[] { @"href=""(/product/[^""]+)""" },
            Shop.SnappShop => new[] { @"href=""(/product/[^""]+)""" },
            Shop.Digikala => new[] { @"href=""(/product/dkp-[^""]+)""" },
            // 19kala: /{slug}.html or /{slug}
            Shop.NineteenKala => new[] { @"href=""(/[^""]+\.html)""", @"href=""(https://www\.19kala\.com/[^""]+\.html)""" },
            // Zitro: /products/{id}/{slug}
            Shop.Zitro => new[] { @"href=""(/products/\d+/[^""]+)""" },
            // Kalatik: /product/{id}/{slug}
            Shop.Kalatik => new[] { @"href=""(/product/\d+/[^""]+)""", @"href=""(https://kalatik\.com/product/\d+/[^""]+)""" },
            // Moboniaz: /product/{slug}
            Shop.Moboniaz => new[] { @"href=""(/product/[^""]+)""", @"href=""(https://moboniaz\.com/product/[^""]+)""" },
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
                    string fullUrl;
                    if (path.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    {
                        fullUrl = path;
                    }
                    else
                    {
                        fullUrl = baseUrl.TrimEnd('/') + path;
                    }

                    // Normalize: decode any URL-encoded Persian characters for deduplication
                    var decodedUrl = WebUtility.UrlDecode(fullUrl);
                    if (!urls.Contains(fullUrl) && !urls.Contains(decodedUrl))
                        urls.Add(fullUrl);
                }
            }
        }

        return urls;
    }
}
