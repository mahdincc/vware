using System.Globalization;
using Domains.Enums;

namespace VWare.Crawler.Service.Core.AI.Training.Reports;

/// <summary>
/// Builds MatchExplanation objects from compliance validation results.
/// </summary>
public sealed class ExplanationBuilder
{
    private readonly DatasetInfo _datasetInfo;
    private readonly Shop _shop;

    public ExplanationBuilder(Shop shop, DatasetInfo datasetInfo)
    {
        _shop = shop;
        _datasetInfo = datasetInfo;
    }

    /// <summary>
    /// Creates a MatchExplanation from a compliance result.
    /// </summary>
    public MatchExplanation Build(
        VerifiedProductMapping mapping,
        string? predictedUrl,
        double? score,
        string? matchMethod,
        IReadOnlyList<LinkCandidate>? candidates,
        ProductFeatures? sourceFeatures)
    {
        var groundTruthUrls = GetGroundTruthUrls(mapping);
        var groundTruthCanonical = groundTruthUrls
            .Select(UrlCanonicalizer.Canonicalize)
            .Where(u => !string.IsNullOrEmpty(u))
            .Distinct()
            .OrderBy(u => u, StringComparer.Ordinal)
            .ToList();

        var predictedCanonical = UrlCanonicalizer.Canonicalize(predictedUrl);

        var outcome = DetermineOutcome(predictedUrl, groundTruthCanonical, predictedCanonical, candidates);
        var decisionType = DetermineDecisionType(matchMethod, outcome, candidates);

        var reasoning = BuildReasoning(outcome, decisionType, matchMethod, predictedUrl, groundTruthUrls);
        var recommendations = BuildRecommendations(outcome, decisionType, mapping);

        var extractedAttrs = BuildExtractedAttributes(sourceFeatures);
        var hardRejectChecks = BuildHardRejectChecks(sourceFeatures, candidates?.FirstOrDefault());
        var scoreBreakdown = BuildScoreBreakdown(matchMethod, score);

        var topCandidates = BuildTopCandidates(candidates);

        return new MatchExplanation
        {
            Shop = _shop.ToString(),
            Supplier = _shop.ToString(),
            ItemKey = GenerateItemKey(mapping),
            ProductTitle = mapping.SourceProductName,
            GroundTruthUrls = groundTruthUrls,
            GroundTruthCanonical = groundTruthCanonical,
            PredictedUrl = predictedUrl,
            PredictedCanonical = predictedCanonical,
            Outcome = outcome,
            DecisionType = decisionType,
            Score = score,
            ScoreBreakdown = scoreBreakdown,
            ExtractedAttributes = extractedAttrs,
            HardRejectChecks = hardRejectChecks,
            TopCandidates = topCandidates,
            Reasoning = reasoning,
            Recommendations = recommendations,
            DatasetInfo = _datasetInfo,
            RowNumber = mapping.RowNumber
        };
    }

    private List<string> GetGroundTruthUrls(VerifiedProductMapping mapping)
    {
        if (!mapping.VerifiedLinks.TryGetValue(_shop, out var link))
            return new List<string>();

        // Handle multiple URLs separated by comma or newline
        var urls = link
            .Split(new[] { ',', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(u => u.Trim())
            .Where(u => !string.IsNullOrEmpty(u) && u != "-")
            .OrderBy(u => u, StringComparer.Ordinal)
            .ToList();

        return urls;
    }

    private static string GenerateItemKey(VerifiedProductMapping mapping)
    {
        // Use row number as stable key
        return $"row_{mapping.RowNumber:D5}";
    }

    private static MatchOutcome DetermineOutcome(
        string? predictedUrl,
        IReadOnlyList<string> groundTruthCanonical,
        string? predictedCanonical,
        IReadOnlyList<LinkCandidate>? candidates)
    {
        // No prediction made
        if (string.IsNullOrEmpty(predictedUrl) || string.IsNullOrEmpty(predictedCanonical))
        {
            return MatchOutcome.Missing;
        }

        // No ground truth to compare
        if (groundTruthCanonical.Count == 0)
        {
            return MatchOutcome.Missing;
        }

        // Check if prediction matches any ground truth
        if (groundTruthCanonical.Contains(predictedCanonical, StringComparer.Ordinal))
        {
            return MatchOutcome.Match;
        }

        // Check for ambiguous case (multiple high-scoring candidates)
        if (candidates != null && candidates.Count >= 2)
        {
            var topScore = candidates[0].Score;
            var secondScore = candidates.Count > 1 ? candidates[1].Score : 0;

            // If scores are very close, it's ambiguous
            if (topScore > 0 && secondScore > 0 && Math.Abs(topScore - secondScore) < 0.5)
            {
                return MatchOutcome.Ambiguous;
            }
        }

        return MatchOutcome.Mismatch;
    }

    private static DecisionType DetermineDecisionType(
        string? matchMethod,
        MatchOutcome outcome,
        IReadOnlyList<LinkCandidate>? candidates)
    {
        if (string.IsNullOrEmpty(matchMethod))
        {
            return outcome == MatchOutcome.Missing
                ? DecisionType.NoCandidateFound
                : DecisionType.TokenScoringMatch;
        }

        var method = matchMethod.ToLowerInvariant();

        if (method.Contains("exact_match"))
            return DecisionType.ExactMatch;

        if (method.Contains("pattern_match"))
            return DecisionType.PatternMatch;

        if (method.Contains("token_score"))
            return DecisionType.TokenScoringMatch;

        if (method.Contains("ai") || method.Contains("claude"))
            return DecisionType.AIUsedFallback;

        if (method.Contains("reject") || method.Contains("hard"))
            return DecisionType.HardRejectTriggered;

        if (method.Contains("no_") || method.Contains("missing"))
            return DecisionType.NoCandidateFound;

        if (outcome == MatchOutcome.Ambiguous)
            return DecisionType.AmbiguousCandidates;

        if (outcome == MatchOutcome.Missing)
            return DecisionType.NoCandidateFound;

        return DecisionType.TokenScoringMatch;
    }

    private static List<string> BuildReasoning(
        MatchOutcome outcome,
        DecisionType decisionType,
        string? matchMethod,
        string? predictedUrl,
        IReadOnlyList<string> groundTruthUrls)
    {
        var reasons = new List<string>();

        switch (outcome)
        {
            case MatchOutcome.Match:
                reasons.Add("Predicted URL matches ground truth");
                reasons.Add($"Decision type: {decisionType}");
                if (!string.IsNullOrEmpty(matchMethod))
                    reasons.Add($"Method: {matchMethod}");
                break;

            case MatchOutcome.Mismatch:
                reasons.Add("Predicted URL does not match any ground truth URL");
                if (!string.IsNullOrEmpty(predictedUrl))
                    reasons.Add($"Predicted: {UrlCanonicalizer.ExtractSlug(predictedUrl)}");
                if (groundTruthUrls.Count > 0)
                    reasons.Add($"Expected: {UrlCanonicalizer.ExtractSlug(groundTruthUrls[0])}");

                // Check for slug similarity
                if (!string.IsNullOrEmpty(predictedUrl) && groundTruthUrls.Count > 0)
                {
                    var predSlug = UrlCanonicalizer.ExtractSlug(predictedUrl);
                    var gtSlug = UrlCanonicalizer.ExtractSlug(groundTruthUrls[0]);
                    if (!string.IsNullOrEmpty(predSlug) && !string.IsNullOrEmpty(gtSlug))
                    {
                        if (predSlug.Contains(gtSlug) || gtSlug.Contains(predSlug))
                            reasons.Add("Slugs are similar but not exact match");
                    }
                }
                break;

            case MatchOutcome.Missing:
                reasons.Add("No prediction was made");
                if (decisionType == DecisionType.NoCandidateFound)
                    reasons.Add("No suitable candidates found during search");
                else if (decisionType == DecisionType.HardRejectTriggered)
                    reasons.Add("All candidates rejected by hard rejection rules");
                break;

            case MatchOutcome.Ambiguous:
                reasons.Add("Multiple candidates with similar scores");
                reasons.Add("Unable to determine best match with confidence");
                break;
        }

        return reasons;
    }

    private static List<string> BuildRecommendations(
        MatchOutcome outcome,
        DecisionType decisionType,
        VerifiedProductMapping mapping)
    {
        var recs = new List<string>();

        switch (outcome)
        {
            case MatchOutcome.Match:
                // No recommendations needed
                break;

            case MatchOutcome.Mismatch:
                recs.Add("Review the predicted vs expected URL for pattern differences");
                if (decisionType == DecisionType.TokenScoringMatch)
                    recs.Add("Consider adding more token patterns for this product type");
                if (decisionType == DecisionType.PatternMatch)
                    recs.Add("Review slug pattern rules for this product category");
                recs.Add($"Add this mapping as a training example (row {mapping.RowNumber})");
                break;

            case MatchOutcome.Missing:
                recs.Add("Add more training data for this product type");
                if (decisionType == DecisionType.NoCandidateFound)
                    recs.Add("Review search query generation for this product");
                if (decisionType == DecisionType.HardRejectTriggered)
                    recs.Add("Review hard rejection rules - may be too strict");
                recs.Add("Consider adding this as an exact match mapping");
                break;

            case MatchOutcome.Ambiguous:
                recs.Add("Add more distinguishing patterns for similar products");
                recs.Add("Consider using variant/spec attributes for disambiguation");
                recs.Add("Add this product as an explicit mapping");
                break;
        }

        return recs;
    }

    private static ExtractedAttributes? BuildExtractedAttributes(ProductFeatures? features)
    {
        if (features == null)
            return null;

        return new ExtractedAttributes
        {
            Brand = features.Brand,
            Model = features.Model,
            Network = features.Network?.ToString(),
            RamGb = features.RamGb,
            StorageGb = features.StorageGb,
            Variants = features.Variants.OrderBy(v => v, StringComparer.Ordinal).ToList(),
            Category = features.Category,
            Colors = features.Colors.OrderBy(c => c, StringComparer.Ordinal).ToList()
        };
    }

    private static HardRejectChecks? BuildHardRejectChecks(
        ProductFeatures? source,
        LinkCandidate? topCandidate)
    {
        if (source == null)
            return null;

        var candidateFeatures = topCandidate?.Features;

        string? triggeredBy = null;

        var brandCheck = BuildAttributeCheck(
            source.Brand,
            candidateFeatures?.Brand,
            ref triggeredBy,
            "Brand");

        var modelCheck = BuildAttributeCheck(
            source.Model,
            candidateFeatures?.Model,
            ref triggeredBy,
            "Model");

        var networkCheck = BuildAttributeCheck(
            source.Network?.ToString(),
            candidateFeatures?.Network?.ToString(),
            ref triggeredBy,
            "Network");

        var ramCheck = BuildAttributeCheck(
            source.RamGb?.ToString(CultureInfo.InvariantCulture),
            candidateFeatures?.RamGb?.ToString(CultureInfo.InvariantCulture),
            ref triggeredBy,
            "RAM");

        var storageCheck = BuildAttributeCheck(
            source.StorageGb?.ToString(CultureInfo.InvariantCulture),
            candidateFeatures?.StorageGb?.ToString(CultureInfo.InvariantCulture),
            ref triggeredBy,
            "Storage");

        var sourceVariants = source.Variants.Count > 0 ? string.Join(",", source.Variants.OrderBy(v => v)) : null;
        var candidateVariants = candidateFeatures?.Variants.Count > 0
            ? string.Join(",", candidateFeatures.Variants.OrderBy(v => v))
            : null;
        var variantCheck = BuildAttributeCheck(sourceVariants, candidateVariants, ref triggeredBy, "Variant");

        return new HardRejectChecks
        {
            Brand = brandCheck,
            Model = modelCheck,
            Network = networkCheck,
            Ram = ramCheck,
            Storage = storageCheck,
            Variant = variantCheck,
            TriggeredBy = triggeredBy
        };
    }

    private static AttributeCheck BuildAttributeCheck(
        string? sourceValue,
        string? candidateValue,
        ref string? triggeredBy,
        string attributeName)
    {
        var bothKnown = !string.IsNullOrEmpty(sourceValue) && !string.IsNullOrEmpty(candidateValue);
        var equal = bothKnown &&
            string.Equals(sourceValue, candidateValue, StringComparison.OrdinalIgnoreCase);

        // Mark as triggered if both known and not equal
        if (bothKnown && !equal && triggeredBy == null)
        {
            triggeredBy = attributeName;
        }

        return new AttributeCheck
        {
            SourceValue = sourceValue,
            CandidateValue = candidateValue,
            Equal = equal || !bothKnown, // Consider equal if either is unknown
            BothKnown = bothKnown
        };
    }

    private static Dictionary<string, double> BuildScoreBreakdown(string? matchMethod, double? score)
    {
        var breakdown = new Dictionary<string, double>();

        if (!score.HasValue)
            return breakdown;

        if (string.IsNullOrEmpty(matchMethod))
        {
            breakdown["totalScore"] = score.Value;
            return breakdown;
        }

        var method = matchMethod.ToLowerInvariant();

        if (method.Contains("exact_match"))
        {
            breakdown["exactMatch"] = 10.0;
        }
        else if (method.Contains("pattern_match"))
        {
            breakdown["patternMatch"] = 9.0;
        }
        else if (method.Contains("token_score"))
        {
            // Try to extract token score from method string
            var parts = matchMethod.Split(':');
            if (parts.Length > 1 && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var tokenScore))
            {
                breakdown["tokenScore"] = tokenScore;
                breakdown["baseScore"] = 5.0;
            }
        }

        breakdown["totalScore"] = score.Value;

        return breakdown;
    }

    private static List<CandidateInfo> BuildTopCandidates(IReadOnlyList<LinkCandidate>? candidates)
    {
        if (candidates == null || candidates.Count == 0)
            return new List<CandidateInfo>();

        return candidates
            .OrderByDescending(c => c.Score)
            .ThenBy(c => UrlCanonicalizer.Canonicalize(c.Url), StringComparer.Ordinal)
            .Take(5)
            .Select(c => new CandidateInfo
            {
                Url = c.Url,
                Canonical = UrlCanonicalizer.Canonicalize(c.Url),
                Score = c.Score,
                Notes = c.DiscoveryMethod ?? (c.PassesHardChecks ? "Passed hard checks" : "Failed hard checks")
            })
            .ToList();
    }
}
