using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace VWare.Crawler.Service.Core.AI;

/// <summary>
/// Service for loading and querying the VWare AI knowledge base.
/// Provides FAQ matching, competitor information, and comparison data.
/// </summary>
public interface IKnowledgeBaseService
{
    /// <summary>
    /// Whether the knowledge base has been loaded successfully.
    /// </summary>
    bool IsLoaded { get; }

    /// <summary>
    /// Search FAQ for relevant answers based on user message.
    /// </summary>
    List<FaqMatch> SearchFaq(string userMessage, int maxResults = 3);

    /// <summary>
    /// Get competitor information by name (English or Farsi).
    /// </summary>
    CompetitorInfo? GetCompetitor(string name);

    /// <summary>
    /// Get all competitors mentioned in the user message.
    /// </summary>
    List<CompetitorInfo> GetMentionedCompetitors(string userMessage);

    /// <summary>
    /// Get VWare advantages summary.
    /// </summary>
    VWareAdvantages? GetAdvantages();

    /// <summary>
    /// Get comparison matrix as formatted text.
    /// </summary>
    string GetComparisonTable();

    /// <summary>
    /// Detect if user is asking about competitors.
    /// </summary>
    bool IsCompetitorQuestion(string userMessage);

    /// <summary>
    /// Detect if user is asking "why VWare" type questions.
    /// </summary>
    bool IsWhyVWareQuestion(string userMessage);

    /// <summary>
    /// Detect if user wants a comparison.
    /// </summary>
    bool IsComparisonQuestion(string userMessage);

    /// <summary>
    /// Build contextual knowledge to inject into system prompt based on user message.
    /// </summary>
    string BuildContextualKnowledge(string userMessage);
}

public class KnowledgeBaseService : IKnowledgeBaseService
{
    private readonly ILogger<KnowledgeBaseService> _logger;
    private readonly string _knowledgeBasePath;

    private FaqData? _faqData;
    private CompetitorData? _competitorData;
    private VWareAdvantages? _advantagesData;
    private ComparisonMatrix? _comparisonData;

    // Keywords for detection
    private static readonly string[] CompetitorNames =
    {
        "استاربات", "starbot", "star bot",
        "مارکیتو", "markito",
        "موبیشا", "mobisha",
        "زیترون", "zitron", "زیترو",
        "سیگی‌کالا", "sigikala", "سیگی کالا",
        "ابریران", "abriron"
    };

    private static readonly string[] ComparisonKeywords =
    {
        "فرق", "مقایسه", "تفاوت", "بهتر", "برتر",
        "compare", "comparison", "difference", "versus", "vs"
    };

    private static readonly string[] WhyVWareKeywords =
    {
        "چرا", "مزیت", "برتری", "انتخاب", "دلیل",
        "why", "advantage", "benefit", "choose"
    };

    private static readonly string[] FeatureKeywords =
    {
        "اسنپ شاپ", "اسنپ‌شاپ", "snappshop", "snapp shop",
        "قیمت", "کراول", "crawl", "price",
        "buybox", "بای باکس", "باکس فروش",
        "نصب", "install", "هزینه", "ماهانه"
    };

    public bool IsLoaded { get; private set; }

    public KnowledgeBaseService(ILogger<KnowledgeBaseService> logger)
    {
        _logger = logger;

        // Try to find knowledge base path
        var baseDir = AppContext.BaseDirectory;
        var possiblePaths = new[]
        {
            Path.Combine(baseDir, "ai-knowledge"),
            Path.Combine(baseDir, "..", "..", "..", "..", "Presentation", "ai-knowledge"),
            Path.Combine(baseDir, "..", "..", "..", "..", "..", "Presentation", "ai-knowledge"),
            Path.Combine(Directory.GetCurrentDirectory(), "Presentation", "ai-knowledge"),
            @"D:\Games\V Ware\codex\VWare\Presentation\ai-knowledge" // Fallback absolute path
        };

        _knowledgeBasePath = possiblePaths.FirstOrDefault(Directory.Exists) ?? possiblePaths.Last();

        LoadKnowledgeBase();
    }

    private void LoadKnowledgeBase()
    {
        try
        {
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                ReadCommentHandling = JsonCommentHandling.Skip
            };

            // Load FAQ
            var faqPath = Path.Combine(_knowledgeBasePath, "faq.json");
            if (File.Exists(faqPath))
            {
                var faqJson = File.ReadAllText(faqPath);
                _faqData = JsonSerializer.Deserialize<FaqData>(faqJson, options);
                _logger.LogInformation("Loaded FAQ with {Count} categories", _faqData?.Categories?.Count ?? 0);
            }

            // Load Competitors
            var competitorsPath = Path.Combine(_knowledgeBasePath, "competitors.json");
            if (File.Exists(competitorsPath))
            {
                var competitorsJson = File.ReadAllText(competitorsPath);
                _competitorData = JsonSerializer.Deserialize<CompetitorData>(competitorsJson, options);
                _logger.LogInformation("Loaded {Count} competitors", _competitorData?.Competitors?.Count ?? 0);
            }

            // Load VWare Advantages
            var advantagesPath = Path.Combine(_knowledgeBasePath, "vware-advantages.json");
            if (File.Exists(advantagesPath))
            {
                var advantagesJson = File.ReadAllText(advantagesPath);
                _advantagesData = JsonSerializer.Deserialize<VWareAdvantages>(advantagesJson, options);
                _logger.LogInformation("Loaded VWare advantages");
            }

            // Load Comparison Matrix
            var comparisonPath = Path.Combine(_knowledgeBasePath, "comparison-matrix.json");
            if (File.Exists(comparisonPath))
            {
                var comparisonJson = File.ReadAllText(comparisonPath);
                _comparisonData = JsonSerializer.Deserialize<ComparisonMatrix>(comparisonJson, options);
                _logger.LogInformation("Loaded comparison matrix");
            }

            IsLoaded = _faqData != null || _competitorData != null || _advantagesData != null;
            _logger.LogInformation("Knowledge base loaded: {Status}, Path: {Path}", IsLoaded, _knowledgeBasePath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load knowledge base from {Path}", _knowledgeBasePath);
            IsLoaded = false;
        }
    }

    public List<FaqMatch> SearchFaq(string userMessage, int maxResults = 3)
    {
        var matches = new List<FaqMatch>();
        if (_faqData?.Categories == null || string.IsNullOrWhiteSpace(userMessage))
            return matches;

        var messageLower = userMessage.ToLowerInvariant();

        foreach (var category in _faqData.Categories)
        {
            foreach (var question in category.Questions ?? Enumerable.Empty<FaqQuestion>())
            {
                var score = CalculateKeywordScore(messageLower, question.Keywords);
                if (score > 0)
                {
                    matches.Add(new FaqMatch
                    {
                        Question = question.Q,
                        Answer = question.Answer,
                        Category = category.Category,
                        Score = score
                    });
                }
            }
        }

        return matches
            .OrderByDescending(m => m.Score)
            .Take(maxResults)
            .ToList();
    }

    public CompetitorInfo? GetCompetitor(string name)
    {
        if (_competitorData?.Competitors == null)
            return null;

        var nameLower = name.ToLowerInvariant();
        return _competitorData.Competitors.FirstOrDefault(c =>
            c.Name?.Equals(name, StringComparison.OrdinalIgnoreCase) == true ||
            c.NameFa?.Contains(name) == true ||
            c.Name?.ToLowerInvariant().Contains(nameLower) == true);
    }

    public List<CompetitorInfo> GetMentionedCompetitors(string userMessage)
    {
        var competitors = new List<CompetitorInfo>();
        if (_competitorData?.Competitors == null)
            return competitors;

        var messageLower = userMessage.ToLowerInvariant();

        foreach (var competitor in _competitorData.Competitors)
        {
            if (messageLower.Contains(competitor.Name?.ToLowerInvariant() ?? "") ||
                userMessage.Contains(competitor.NameFa ?? ""))
            {
                competitors.Add(competitor);
            }
        }

        return competitors;
    }

    public VWareAdvantages? GetAdvantages() => _advantagesData;

    public string GetComparisonTable()
    {
        if (_comparisonData?.ComparisonTable == null)
            return "";

        var table = _comparisonData.ComparisonTable;
        var sb = new System.Text.StringBuilder();

        // Header
        sb.AppendLine("| " + string.Join(" | ", table.Headers ?? new List<string>()) + " |");
        sb.AppendLine("|" + string.Join("|", table.Headers?.Select(_ => "---") ?? Enumerable.Empty<string>()) + "|");

        // Rows
        foreach (var row in table.Rows ?? Enumerable.Empty<ComparisonRow>())
        {
            var values = new List<string> { row.Feature ?? "" };
            values.AddRange(row.Values ?? Enumerable.Empty<string>());
            sb.AppendLine("| " + string.Join(" | ", values) + " |");
        }

        return sb.ToString();
    }

    public bool IsCompetitorQuestion(string userMessage)
    {
        var messageLower = userMessage.ToLowerInvariant();
        return CompetitorNames.Any(name =>
            messageLower.Contains(name.ToLowerInvariant()) ||
            userMessage.Contains(name));
    }

    public bool IsWhyVWareQuestion(string userMessage)
    {
        var messageLower = userMessage.ToLowerInvariant();
        return WhyVWareKeywords.Any(kw =>
            messageLower.Contains(kw.ToLowerInvariant()) ||
            userMessage.Contains(kw));
    }

    public bool IsComparisonQuestion(string userMessage)
    {
        var messageLower = userMessage.ToLowerInvariant();
        return ComparisonKeywords.Any(kw =>
            messageLower.Contains(kw.ToLowerInvariant()) ||
            userMessage.Contains(kw));
    }

    public string BuildContextualKnowledge(string userMessage)
    {
        var sb = new System.Text.StringBuilder();
        var addedContext = false;

        // Check for competitor questions
        if (IsCompetitorQuestion(userMessage))
        {
            var mentionedCompetitors = GetMentionedCompetitors(userMessage);
            if (mentionedCompetitors.Count > 0)
            {
                sb.AppendLine("\n## COMPETITOR INFORMATION (use this to answer):");
                foreach (var comp in mentionedCompetitors)
                {
                    sb.AppendLine($"\n### {comp.NameFa} ({comp.Name})");
                    sb.AppendLine($"- Website: {comp.Website}");
                    sb.AppendLine($"- Target: {comp.TargetMarket}");
                    sb.AppendLine($"- Platforms: {string.Join(", ", comp.SupportedPlatforms ?? Enumerable.Empty<string>())}");
                    sb.AppendLine($"- Weaknesses: {string.Join(", ", comp.Weaknesses ?? Enumerable.Empty<string>())}");
                }
                addedContext = true;
            }

            // Add VWare advantages for comparison
            if (_advantagesData?.UniqueSellingPoints != null)
            {
                sb.AppendLine("\n## VWARE ADVANTAGES TO HIGHLIGHT:");
                foreach (var usp in _advantagesData.UniqueSellingPoints.Take(4))
                {
                    sb.AppendLine($"- **{usp.TitleFa}**: {usp.Description}");
                    if (!string.IsNullOrEmpty(usp.CompetitorComparison))
                        sb.AppendLine($"  (vs competitors: {usp.CompetitorComparison})");
                }
                addedContext = true;
            }
        }

        // Check for comparison questions
        if (IsComparisonQuestion(userMessage))
        {
            sb.AppendLine("\n## COMPARISON TABLE:");
            sb.AppendLine(GetComparisonTable());

            if (_comparisonData?.Summary != null)
            {
                sb.AppendLine($"\n**Summary**: {_comparisonData.Summary.Conclusion}");
            }
            addedContext = true;
        }

        // Check for "why VWare" questions
        if (IsWhyVWareQuestion(userMessage) && _advantagesData != null)
        {
            sb.AppendLine("\n## WHY CHOOSE VWARE:");
            if (_advantagesData.UniqueSellingPoints != null)
            {
                foreach (var usp in _advantagesData.UniqueSellingPoints)
                {
                    sb.AppendLine($"- **{usp.TitleFa}**: {usp.Description}");
                }
            }

            if (_comparisonData?.VWareExclusiveFeatures != null)
            {
                sb.AppendLine("\n**Exclusive Features:**");
                foreach (var feature in _comparisonData.VWareExclusiveFeatures)
                {
                    sb.AppendLine($"- {feature}");
                }
            }
            addedContext = true;
        }

        // Search FAQ for relevant answers
        var faqMatches = SearchFaq(userMessage, 2);
        if (faqMatches.Count > 0)
        {
            sb.AppendLine("\n## RELEVANT FAQ ANSWERS (use these as reference):");
            foreach (var match in faqMatches)
            {
                sb.AppendLine($"\n**Q: {match.Question}**");
                sb.AppendLine($"A: {match.Answer}");
            }
            addedContext = true;
        }

        if (addedContext)
        {
            sb.AppendLine("\n---");
            sb.AppendLine("Use the above knowledge to answer. Respond in Persian (Farsi) if user wrote in Persian. Always highlight VWare's unique SnappShop support.");
        }

        return sb.ToString();
    }

    private static int CalculateKeywordScore(string message, List<string>? keywords)
    {
        if (keywords == null || keywords.Count == 0)
            return 0;

        return keywords.Count(kw =>
            message.Contains(kw.ToLowerInvariant()) ||
            message.Contains(kw));
    }
}

#region Data Models

public class FaqData
{
    [JsonPropertyName("categories")]
    public List<FaqCategory>? Categories { get; set; }
}

public class FaqCategory
{
    [JsonPropertyName("category")]
    public string? Category { get; set; }

    [JsonPropertyName("categoryEn")]
    public string? CategoryEn { get; set; }

    [JsonPropertyName("questions")]
    public List<FaqQuestion>? Questions { get; set; }
}

public class FaqQuestion
{
    [JsonPropertyName("q")]
    public string? Q { get; set; }

    [JsonPropertyName("keywords")]
    public List<string>? Keywords { get; set; }

    [JsonPropertyName("answer")]
    public string? Answer { get; set; }
}

public class FaqMatch
{
    public string? Question { get; set; }
    public string? Answer { get; set; }
    public string? Category { get; set; }
    public int Score { get; set; }
}

public class CompetitorData
{
    [JsonPropertyName("lastUpdated")]
    public string? LastUpdated { get; set; }

    [JsonPropertyName("competitors")]
    public List<CompetitorInfo>? Competitors { get; set; }
}

public class CompetitorInfo
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("nameFa")]
    public string? NameFa { get; set; }

    [JsonPropertyName("website")]
    public string? Website { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("targetMarket")]
    public string? TargetMarket { get; set; }

    [JsonPropertyName("features")]
    public List<string>? Features { get; set; }

    [JsonPropertyName("supportedPlatforms")]
    public List<string>? SupportedPlatforms { get; set; }

    [JsonPropertyName("pricingModel")]
    public string? PricingModel { get; set; }

    [JsonPropertyName("strengths")]
    public List<string>? Strengths { get; set; }

    [JsonPropertyName("weaknesses")]
    public List<string>? Weaknesses { get; set; }
}

public class VWareAdvantages
{
    [JsonPropertyName("productName")]
    public string? ProductName { get; set; }

    [JsonPropertyName("nameFa")]
    public string? NameFa { get; set; }

    [JsonPropertyName("tagline")]
    public string? Tagline { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("uniqueSellingPoints")]
    public List<UniqueSellingPoint>? UniqueSellingPoints { get; set; }

    [JsonPropertyName("supportedPlatforms")]
    public SupportedPlatforms? SupportedPlatforms { get; set; }

    [JsonPropertyName("pricingAdvantage")]
    public PricingAdvantage? PricingAdvantage { get; set; }
}

public class UniqueSellingPoint
{
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("titleFa")]
    public string? TitleFa { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("competitorComparison")]
    public string? CompetitorComparison { get; set; }
}

public class SupportedPlatforms
{
    [JsonPropertyName("marketplaces")]
    public List<PlatformInfo>? Marketplaces { get; set; }

    [JsonPropertyName("crawlSources")]
    public List<CrawlSource>? CrawlSources { get; set; }
}

public class PlatformInfo
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("nameFa")]
    public string? NameFa { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("uniqueToVWare")]
    public bool UniqueToVWare { get; set; }
}

public class CrawlSource
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("nameFa")]
    public string? NameFa { get; set; }

    [JsonPropertyName("website")]
    public string? Website { get; set; }

    [JsonPropertyName("active")]
    public bool Active { get; set; }
}

public class PricingAdvantage
{
    [JsonPropertyName("vware")]
    public PricingModel? VWare { get; set; }

    [JsonPropertyName("competitorAverage")]
    public PricingModel? CompetitorAverage { get; set; }
}

public class PricingModel
{
    [JsonPropertyName("model")]
    public string? Model { get; set; }

    [JsonPropertyName("monthlyEquivalent")]
    public int MonthlyEquivalent { get; set; }

    [JsonPropertyName("totalCostYear1")]
    public string? TotalCostYear1 { get; set; }

    [JsonPropertyName("monthlyRange")]
    public string? MonthlyRange { get; set; }
}

public class ComparisonMatrix
{
    [JsonPropertyName("comparisonTable")]
    public ComparisonTable? ComparisonTable { get; set; }

    [JsonPropertyName("summary")]
    public ComparisonSummary? Summary { get; set; }

    [JsonPropertyName("competitorWeaknesses")]
    public Dictionary<string, List<string>>? CompetitorWeaknesses { get; set; }

    [JsonPropertyName("vwareExclusiveFeatures")]
    public List<string>? VWareExclusiveFeatures { get; set; }
}

public class ComparisonTable
{
    [JsonPropertyName("headers")]
    public List<string>? Headers { get; set; }

    [JsonPropertyName("rows")]
    public List<ComparisonRow>? Rows { get; set; }
}

public class ComparisonRow
{
    [JsonPropertyName("feature")]
    public string? Feature { get; set; }

    [JsonPropertyName("featureEn")]
    public string? FeatureEn { get; set; }

    [JsonPropertyName("values")]
    public List<string>? Values { get; set; }

    [JsonPropertyName("vwareAdvantage")]
    public bool VWareAdvantage { get; set; }
}

public class ComparisonSummary
{
    [JsonPropertyName("vwareWins")]
    public int VWareWins { get; set; }

    [JsonPropertyName("competitorWins")]
    public int CompetitorWins { get; set; }

    [JsonPropertyName("conclusion")]
    public string? Conclusion { get; set; }
}

#endregion
