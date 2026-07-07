using Domains.Enums;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Core.AI.Training.Reports;

namespace VWare.Crawler.Service.Core.AI.Training;

/// <summary>
/// Validates link matcher predictions against known good mappings.
/// Used to measure accuracy and find areas for improvement.
/// </summary>
public sealed class ComplianceValidator
{
    private readonly ILogger<ComplianceValidator> _logger;

    public ComplianceValidator(ILogger<ComplianceValidator> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Runs compliance validation for a link matcher against training data.
    /// </summary>
    public async Task<ComplianceReport> ValidateAsync(
        ILinkMatcher matcher,
        TrainingDataSet trainingData,
        Shop targetShop,
        int? maxSamples = null,
        CancellationToken cancellationToken = default)
    {
        var (report, _) = await ValidateWithExplanationsAsync(
            matcher,
            trainingData,
            targetShop,
            maxSamples,
            datasetInfo: null,
            cancellationToken);

        return report;
    }

    /// <summary>
    /// Runs compliance validation with detailed explanations for each result.
    /// </summary>
    public async Task<(ComplianceReport Report, IReadOnlyList<MatchExplanation> Explanations)> ValidateWithExplanationsAsync(
        ILinkMatcher matcher,
        TrainingDataSet trainingData,
        Shop targetShop,
        int? maxSamples = null,
        DatasetInfo? datasetInfo = null,
        CancellationToken cancellationToken = default)
    {
        var mappings = trainingData.GetMappingsForShop(targetShop);

        if (maxSamples.HasValue && maxSamples.Value < mappings.Count)
        {
            // Take a deterministic sample for validation (sorted by row number)
            mappings = mappings
                .OrderBy(m => m.RowNumber)
                .Take(maxSamples.Value)
                .ToList();
        }

        _logger.LogInformation(
            "Starting compliance validation for {Shop} with {Count} samples",
            targetShop, mappings.Count);

        var results = new List<ComplianceResult>();
        var explanations = new List<MatchExplanation>();
        var correct = 0;
        var incorrect = 0;
        var noMatch = 0;
        var errors = 0;

        // Create explanation builder if we have dataset info
        var explanationBuilder = datasetInfo != null
            ? new ExplanationBuilder(targetShop, datasetInfo)
            : null;

        foreach (var mapping in mappings)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            try
            {
                var request = new LinkMatchRequest
                {
                    SourceTitle = mapping.SourceProductName,
                    TargetShop = targetShop,
                    MinConfidence = 5.0, // Lower threshold for testing
                    RowIndex = mapping.RowNumber
                };

                var matchResult = await matcher.FindMatchingLinksAsync(request, cancellationToken);
                var expectedUrl = mapping.VerifiedLinks[targetShop];

                var result = new ComplianceResult
                {
                    Mapping = mapping,
                    PredictedUrl = matchResult.BestMatchUrl,
                    ExpectedUrl = expectedUrl,
                    ConfidenceScore = matchResult.BestMatchScore,
                    MatchMethod = matchResult.DebugInfo,
                    Elapsed = matchResult.Elapsed,
                    Candidates = matchResult.Candidates,
                    SourceFeatures = matchResult.SourceFeatures
                };

                if (!matchResult.Success || string.IsNullOrEmpty(matchResult.BestMatchUrl))
                {
                    result.Outcome = ComplianceOutcome.NoMatch;
                    noMatch++;
                }
                else
                {
                    // Use canonical URL comparison
                    if (UrlCanonicalizer.MatchesAny(matchResult.BestMatchUrl, new[] { expectedUrl }))
                    {
                        result.Outcome = ComplianceOutcome.Correct;
                        correct++;
                    }
                    else
                    {
                        result.Outcome = ComplianceOutcome.Incorrect;
                        incorrect++;
                    }
                }

                results.Add(result);

                // Build explanation if builder is available
                if (explanationBuilder != null)
                {
                    var explanation = explanationBuilder.Build(
                        mapping,
                        matchResult.BestMatchUrl,
                        matchResult.BestMatchScore,
                        matchResult.DebugInfo,
                        matchResult.Candidates,
                        matchResult.SourceFeatures);
                    explanations.Add(explanation);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error validating mapping for row {Row}", mapping.RowNumber);
                results.Add(new ComplianceResult
                {
                    Mapping = mapping,
                    ExpectedUrl = mapping.VerifiedLinks[targetShop],
                    Outcome = ComplianceOutcome.Error,
                    ErrorMessage = ex.Message
                });
                errors++;
            }

            // Log progress every 50 items
            if (results.Count % 50 == 0)
            {
                _logger.LogInformation(
                    "Validation progress: {Count}/{Total} ({Correct} correct, {Incorrect} incorrect, {NoMatch} no match)",
                    results.Count, mappings.Count, correct, incorrect, noMatch);
            }
        }

        var report = new ComplianceReport
        {
            TargetShop = targetShop,
            TotalSamples = results.Count,
            CorrectMatches = correct,
            IncorrectMatches = incorrect,
            NoMatches = noMatch,
            Errors = errors,
            Results = results
        };

        _logger.LogInformation(
            "Compliance validation complete: {Accuracy:P1} accuracy ({Correct}/{Total}), {NoMatch} no match, {Errors} errors",
            report.Accuracy, correct, results.Count, noMatch, errors);

        return (report, explanations);
    }

    /// <summary>
    /// Analyzes compliance results to identify improvement opportunities.
    /// </summary>
    public ComplianceAnalysis AnalyzeResults(ComplianceReport report)
    {
        var incorrectByPattern = new Dictionary<string, List<ComplianceResult>>();
        var noMatchByBrand = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var highConfidenceErrors = new List<ComplianceResult>();

        foreach (var result in report.Results)
        {
            if (result.Outcome == ComplianceOutcome.Incorrect)
            {
                // Group by expected slug pattern
                var expectedSlug = UrlCanonicalizer.ExtractSlug(result.ExpectedUrl) ?? "unknown";
                if (!incorrectByPattern.TryGetValue(expectedSlug, out var list))
                {
                    list = [];
                    incorrectByPattern[expectedSlug] = list;
                }
                list.Add(result);

                // Track high-confidence errors (these are concerning)
                if (result.ConfidenceScore >= 7.0)
                {
                    highConfidenceErrors.Add(result);
                }
            }
            else if (result.Outcome == ComplianceOutcome.NoMatch)
            {
                var brand = result.Mapping.Brand ?? "unknown";
                noMatchByBrand.TryGetValue(brand, out var count);
                noMatchByBrand[brand] = count + 1;
            }
        }

        // Find patterns that need more training data
        var underrepresentedPatterns = incorrectByPattern
            .Where(kv => kv.Value.Count >= 2)
            .OrderByDescending(kv => kv.Value.Count)
            .Take(10)
            .Select(kv => new PatternAnalysis
            {
                Pattern = kv.Key,
                ErrorCount = kv.Value.Count,
                Examples = kv.Value.Take(3).Select(r => r.Mapping.SourceProductName).ToList()
            })
            .ToList();

        return new ComplianceAnalysis
        {
            TotalAccuracy = report.Accuracy,
            HighConfidenceErrors = highConfidenceErrors.Count,
            NoMatchByBrand = noMatchByBrand,
            UnderrepresentedPatterns = underrepresentedPatterns,
            RecommendedActions = GenerateRecommendations(report, underrepresentedPatterns, noMatchByBrand)
        };
    }

    private static List<string> GenerateRecommendations(
        ComplianceReport report,
        IReadOnlyList<PatternAnalysis> underrepresentedPatterns,
        IReadOnlyDictionary<string, int> noMatchByBrand)
    {
        var recommendations = new List<string>();

        if (report.Accuracy < 0.9)
        {
            recommendations.Add($"Accuracy is {report.Accuracy:P1} - consider adding more training data");
        }

        if (underrepresentedPatterns.Count > 0)
        {
            var topPattern = underrepresentedPatterns.First();
            recommendations.Add($"Pattern '{topPattern.Pattern}' has {topPattern.ErrorCount} errors - review and add examples");
        }

        var brandWithMostNoMatch = noMatchByBrand
            .OrderByDescending(kv => kv.Value)
            .FirstOrDefault();

        if (brandWithMostNoMatch.Value > 5)
        {
            recommendations.Add($"Brand '{brandWithMostNoMatch.Key}' has {brandWithMostNoMatch.Value} no-matches - add training data for this brand");
        }

        if (report.NoMatches > report.TotalSamples * 0.2)
        {
            recommendations.Add("Over 20% of products have no match - consider lowering confidence threshold or adding more patterns");
        }

        return recommendations;
    }
}

/// <summary>
/// Outcome of a compliance check.
/// </summary>
public enum ComplianceOutcome
{
    /// <summary>Prediction matched expected URL.</summary>
    Correct,

    /// <summary>Prediction did not match expected URL.</summary>
    Incorrect,

    /// <summary>No match was found.</summary>
    NoMatch,

    /// <summary>Error during validation.</summary>
    Error
}

/// <summary>
/// Result of validating a single mapping.
/// </summary>
public sealed record ComplianceResult
{
    public required VerifiedProductMapping Mapping { get; init; }
    public string? PredictedUrl { get; init; }
    public required string ExpectedUrl { get; init; }
    public ComplianceOutcome Outcome { get; set; }
    public double ConfidenceScore { get; init; }
    public string? MatchMethod { get; init; }
    public TimeSpan Elapsed { get; init; }
    public string? ErrorMessage { get; init; }

    /// <summary>
    /// All candidates evaluated during matching.
    /// </summary>
    public IReadOnlyList<LinkCandidate> Candidates { get; init; } = [];

    /// <summary>
    /// Extracted features from the source product.
    /// </summary>
    public ProductFeatures? SourceFeatures { get; init; }
}

/// <summary>
/// Full compliance validation report.
/// </summary>
public sealed record ComplianceReport
{
    public Shop TargetShop { get; init; }
    public int TotalSamples { get; init; }
    public int CorrectMatches { get; init; }
    public int IncorrectMatches { get; init; }
    public int NoMatches { get; init; }
    public int Errors { get; init; }
    public IReadOnlyList<ComplianceResult> Results { get; init; } = [];

    /// <summary>
    /// Accuracy as a ratio of correct matches to total samples with a result.
    /// </summary>
    public double Accuracy => TotalSamples > 0
        ? (double)CorrectMatches / (CorrectMatches + IncorrectMatches + NoMatches)
        : 0;

    /// <summary>
    /// Precision as a ratio of correct matches to total predictions.
    /// </summary>
    public double Precision => (CorrectMatches + IncorrectMatches) > 0
        ? (double)CorrectMatches / (CorrectMatches + IncorrectMatches)
        : 0;

    /// <summary>
    /// Recall as a ratio of correct matches to expected matches.
    /// </summary>
    public double Recall => TotalSamples > 0
        ? (double)CorrectMatches / TotalSamples
        : 0;

    /// <summary>
    /// Gets incorrect results for review.
    /// </summary>
    public IReadOnlyList<ComplianceResult> GetIncorrectResults() =>
        Results.Where(r => r.Outcome == ComplianceOutcome.Incorrect).ToList();

    /// <summary>
    /// Gets no-match results for review.
    /// </summary>
    public IReadOnlyList<ComplianceResult> GetNoMatchResults() =>
        Results.Where(r => r.Outcome == ComplianceOutcome.NoMatch).ToList();
}

/// <summary>
/// Analysis of compliance results.
/// </summary>
public sealed record ComplianceAnalysis
{
    public double TotalAccuracy { get; init; }
    public int HighConfidenceErrors { get; init; }
    public IReadOnlyDictionary<string, int> NoMatchByBrand { get; init; } = new Dictionary<string, int>();
    public IReadOnlyList<PatternAnalysis> UnderrepresentedPatterns { get; init; } = [];
    public IReadOnlyList<string> RecommendedActions { get; init; } = [];
}

/// <summary>
/// Analysis of a specific pattern.
/// </summary>
public sealed record PatternAnalysis
{
    public required string Pattern { get; init; }
    public int ErrorCount { get; init; }
    public IReadOnlyList<string> Examples { get; init; } = [];
}
