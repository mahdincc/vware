using System.Text.RegularExpressions;

namespace VWare.Crawler.Service.Core.AI.Indexing.FeaturePacks;

/// <summary>
/// Result of matching a supplier product to a reference product.
/// </summary>
public class MatchResult
{
    /// <summary>Match confidence level.</summary>
    public MatchConfidence Confidence { get; set; }

    /// <summary>Overall match score (0-100).</summary>
    public int Score { get; set; }

    /// <summary>Base layer score (brand + model identity).</summary>
    public int BaseScore { get; set; }

    /// <summary>Variant layer score (specs configuration).</summary>
    public int VariantScore { get; set; }

    /// <summary>Matched reference product.</summary>
    public BaseFeaturePack? MatchedProduct { get; set; }

    /// <summary>List of hard reject reasons if any.</summary>
    public List<string> HardRejectReasons { get; set; } = new();

    /// <summary>List of soft field matches.</summary>
    public List<string> SoftMatches { get; set; } = new();

    /// <summary>Detailed explanation of the match.</summary>
    public string? Explanation { get; set; }

    /// <summary>Is this a confident match (high confidence with good score)?</summary>
    public bool IsConfidentMatch => Confidence >= MatchConfidence.High && Score >= 70;

    /// <summary>Is this a probable match (medium+ confidence)?</summary>
    public bool IsProbableMatch => Confidence >= MatchConfidence.Medium && Score >= 50;
}

/// <summary>
/// Match confidence levels.
/// </summary>
public enum MatchConfidence
{
    /// <summary>No match found.</summary>
    None = 0,
    /// <summary>Some fields match but significant differences.</summary>
    Low = 1,
    /// <summary>Good match on base fields, some variant differences.</summary>
    Medium = 2,
    /// <summary>Strong match on both base and variant layers.</summary>
    High = 3,
    /// <summary>Perfect match on all hard reject fields.</summary>
    Exact = 4
}

/// <summary>
/// Two-layer product matcher using feature packs for strong matching.
/// Layer 1 (BaseMatch): Same product identity (Brand + Model/PartNumber + Discriminator)
/// Layer 2 (VariantMatch): Same SKU configuration (Storage, RAM, Color, etc.)
/// </summary>
public class ProductMatcher
{
    private readonly List<BaseFeaturePack> _referenceProducts;
    private readonly Dictionary<string, List<BaseFeaturePack>> _byBrandIndex;
    private readonly Dictionary<string, List<BaseFeaturePack>> _byPartNumberIndex;
    private readonly Dictionary<string, List<BaseFeaturePack>> _byModelTokenIndex;

    public ProductMatcher(IEnumerable<BaseFeaturePack> referenceProducts)
    {
        _referenceProducts = referenceProducts.ToList();
        _byBrandIndex = new Dictionary<string, List<BaseFeaturePack>>(StringComparer.OrdinalIgnoreCase);
        _byPartNumberIndex = new Dictionary<string, List<BaseFeaturePack>>(StringComparer.OrdinalIgnoreCase);
        _byModelTokenIndex = new Dictionary<string, List<BaseFeaturePack>>(StringComparer.OrdinalIgnoreCase);

        BuildIndexes();
    }

    private void BuildIndexes()
    {
        foreach (var product in _referenceProducts)
        {
            // Index by brand
            if (!string.IsNullOrEmpty(product.BrandCode))
            {
                if (!_byBrandIndex.TryGetValue(product.BrandCode, out var brandList))
                {
                    brandList = new List<BaseFeaturePack>();
                    _byBrandIndex[product.BrandCode] = brandList;
                }
                brandList.Add(product);
            }

            // Index by part number
            if (!string.IsNullOrEmpty(product.PartNumber))
            {
                var pnKey = NormalizePartNumber(product.PartNumber);
                if (!_byPartNumberIndex.TryGetValue(pnKey, out var pnList))
                {
                    pnList = new List<BaseFeaturePack>();
                    _byPartNumberIndex[pnKey] = pnList;
                }
                pnList.Add(product);
            }

            // Index by model tokens
            var tokens = ExtractModelTokens(product.Model);
            foreach (var token in tokens)
            {
                if (!_byModelTokenIndex.TryGetValue(token, out var tokenList))
                {
                    tokenList = new List<BaseFeaturePack>();
                    _byModelTokenIndex[token] = tokenList;
                }
                tokenList.Add(product);
            }
        }
    }

    /// <summary>
    /// Find the best match for a supplier product.
    /// </summary>
    public MatchResult FindBestMatch(BaseFeaturePack supplierProduct)
    {
        var candidates = GetCandidates(supplierProduct);
        if (candidates.Count == 0)
        {
            return new MatchResult
            {
                Confidence = MatchConfidence.None,
                Score = 0,
                Explanation = "No candidates found for matching"
            };
        }

        MatchResult? bestResult = null;

        foreach (var candidate in candidates)
        {
            // Skip category mismatch
            if (!string.IsNullOrEmpty(supplierProduct.CategoryCode) &&
                !string.IsNullOrEmpty(candidate.CategoryCode) &&
                !supplierProduct.CategoryCode.Equals(candidate.CategoryCode, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var result = CalculateMatch(supplierProduct, candidate);
            if (bestResult == null || result.Score > bestResult.Score)
            {
                bestResult = result;
            }
        }

        return bestResult ?? new MatchResult
        {
            Confidence = MatchConfidence.None,
            Score = 0,
            Explanation = "No matching candidates after filtering"
        };
    }

    /// <summary>
    /// Find all potential matches sorted by score.
    /// </summary>
    public List<MatchResult> FindAllMatches(BaseFeaturePack supplierProduct, int maxResults = 10)
    {
        var candidates = GetCandidates(supplierProduct);
        var results = new List<MatchResult>();

        foreach (var candidate in candidates)
        {
            if (!string.IsNullOrEmpty(supplierProduct.CategoryCode) &&
                !string.IsNullOrEmpty(candidate.CategoryCode) &&
                !supplierProduct.CategoryCode.Equals(candidate.CategoryCode, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var result = CalculateMatch(supplierProduct, candidate);
            if (result.Score > 0)
            {
                results.Add(result);
            }
        }

        return results
            .OrderByDescending(r => r.Score)
            .Take(maxResults)
            .ToList();
    }

    private List<BaseFeaturePack> GetCandidates(BaseFeaturePack supplierProduct)
    {
        var candidates = new HashSet<BaseFeaturePack>();

        // Priority 1: Match by part number (strongest identifier)
        if (!string.IsNullOrEmpty(supplierProduct.PartNumber))
        {
            var pnKey = NormalizePartNumber(supplierProduct.PartNumber);
            if (_byPartNumberIndex.TryGetValue(pnKey, out var pnMatches))
            {
                foreach (var m in pnMatches)
                    candidates.Add(m);
            }
        }

        // Priority 2: Match by brand
        if (!string.IsNullOrEmpty(supplierProduct.BrandCode) &&
            _byBrandIndex.TryGetValue(supplierProduct.BrandCode, out var brandMatches))
        {
            foreach (var m in brandMatches.Take(100))
                candidates.Add(m);
        }

        // Priority 3: Match by model tokens
        var tokens = ExtractModelTokens(supplierProduct.Model);
        foreach (var token in tokens.Take(5))
        {
            if (_byModelTokenIndex.TryGetValue(token, out var tokenMatches))
            {
                foreach (var m in tokenMatches.Take(50))
                    candidates.Add(m);
            }
        }

        // Also search in titles
        var titleTokens = ExtractModelTokens(supplierProduct.TitleEn + " " + supplierProduct.TitleFa);
        foreach (var token in titleTokens.Take(5))
        {
            if (_byModelTokenIndex.TryGetValue(token, out var tokenMatches))
            {
                foreach (var m in tokenMatches.Take(30))
                    candidates.Add(m);
            }
        }

        return candidates.ToList();
    }

    private MatchResult CalculateMatch(BaseFeaturePack supplier, BaseFeaturePack reference)
    {
        var result = new MatchResult { MatchedProduct = reference };

        // Layer 1: Base Match (Hard Reject Fields)
        var baseResult = CalculateBaseLayerMatch(supplier, reference);
        result.BaseScore = baseResult.score;
        result.HardRejectReasons = baseResult.rejectReasons;

        if (baseResult.rejectReasons.Count > 0 && baseResult.score < 30)
        {
            result.Confidence = MatchConfidence.None;
            result.Score = baseResult.score;
            result.Explanation = $"Hard reject: {string.Join(", ", baseResult.rejectReasons)}";
            return result;
        }

        // Layer 2: Variant Match (Soft Fields + Variant Hard Fields)
        var variantResult = CalculateVariantLayerMatch(supplier, reference);
        result.VariantScore = variantResult.score;
        result.SoftMatches = variantResult.softMatches;

        // Calculate overall score
        // Base layer is more important (60% weight)
        result.Score = (int)(result.BaseScore * 0.6 + result.VariantScore * 0.4);

        // Determine confidence
        result.Confidence = DetermineConfidence(result);

        // Build explanation
        result.Explanation = BuildExplanation(result, supplier, reference);

        return result;
    }

    private (int score, List<string> rejectReasons) CalculateBaseLayerMatch(
        BaseFeaturePack supplier, BaseFeaturePack reference)
    {
        var reasons = new List<string>();
        int score = 0;
        int maxScore = 100;
        int fieldCount = 0;

        var supplierHard = supplier.GetHardRejectFields();
        var refHard = reference.GetHardRejectFields();

        foreach (var (key, supplierValue) in supplierHard)
        {
            if (supplierValue == null) continue;
            fieldCount++;

            if (!refHard.TryGetValue(key, out var refValue) || refValue == null)
            {
                // Reference doesn't have this field - neutral
                continue;
            }

            // If reference value is empty string, treat as neutral (not a rejection)
            if (refValue is string refStr && string.IsNullOrWhiteSpace(refStr))
            {
                continue;
            }

            if (FieldsMatch(key, supplierValue, refValue))
            {
                // Weight different fields differently
                var weight = GetFieldWeight(key);
                score += weight;
            }
            else
            {
                reasons.Add($"{key}: '{supplierValue}' != '{refValue}'");
                // Penalize hard mismatches
                score -= GetFieldWeight(key) / 2;
            }
        }

        // Normalize score to 0-100 based on non-null fields only
        if (fieldCount > 0)
        {
            // Only count weights for fields that have non-null supplier values
            int totalWeight = supplierHard
                .Where(kv => kv.Value != null)
                .Sum(kv => GetFieldWeight(kv.Key));
            if (totalWeight > 0)
                score = Math.Max(0, Math.Min(100, (int)((score / (double)totalWeight) * 100)));
        }

        return (score, reasons);
    }

    private (int score, List<string> softMatches) CalculateVariantLayerMatch(
        BaseFeaturePack supplier, BaseFeaturePack reference)
    {
        var softMatches = new List<string>();
        int score = 0;
        int possibleScore = 0;

        var supplierSoft = supplier.GetSoftFields();
        var refSoft = reference.GetSoftFields();

        foreach (var (key, supplierValue) in supplierSoft)
        {
            if (supplierValue == null) continue;
            possibleScore += 10;

            if (!refSoft.TryGetValue(key, out var refValue) || refValue == null)
            {
                // Reference doesn't have this field - slight penalty
                score += 5;
                continue;
            }

            if (FieldsMatch(key, supplierValue, refValue))
            {
                score += 10;
                softMatches.Add($"{key}: {supplierValue}");
            }
            else
            {
                // Soft mismatch - small penalty
                score += 2;
            }
        }

        // Also compare variant signatures
        var supplierVariant = supplier.GetVariantMatchSignature();
        var refVariant = reference.GetVariantMatchSignature();
        if (!string.IsNullOrEmpty(supplierVariant) && !string.IsNullOrEmpty(refVariant))
        {
            possibleScore += 30;
            var similarity = CalculateStringSimilarity(supplierVariant, refVariant);
            score += (int)(similarity * 30);
        }

        // Normalize to 0-100
        return possibleScore > 0
            ? ((int)((score / (double)possibleScore) * 100), softMatches)
            : (50, softMatches); // Neutral if no soft fields
    }

    private bool FieldsMatch(string fieldName, object supplierValue, object refValue)
    {
        // String comparison (case-insensitive, normalized)
        if (supplierValue is string s1 && refValue is string s2)
        {
            // Special handling for Model field - use fuzzy model matching
            if (fieldName.Equals("Model", StringComparison.OrdinalIgnoreCase))
            {
                return ModelsMatch(s1, s2);
            }
            return NormalizeForComparison(s1).Equals(NormalizeForComparison(s2), StringComparison.OrdinalIgnoreCase);
        }

        // Numeric comparison with tolerance
        if (supplierValue is int i1 && refValue is int i2)
        {
            // Allow small variance for some fields
            if (fieldName.Contains("Gb", StringComparison.OrdinalIgnoreCase) ||
                fieldName.Contains("Mah", StringComparison.OrdinalIgnoreCase))
            {
                return Math.Abs(i1 - i2) <= Math.Max(1, i1 / 20); // 5% tolerance
            }
            return i1 == i2;
        }

        if (supplierValue is double d1 && refValue is double d2)
        {
            return Math.Abs(d1 - d2) < 0.1;
        }

        if (supplierValue is bool b1 && refValue is bool b2)
        {
            return b1 == b2;
        }

        // Default: string comparison
        return supplierValue.ToString()?.Equals(refValue.ToString(), StringComparison.OrdinalIgnoreCase) ?? false;
    }

    private static int GetFieldWeight(string fieldName)
    {
        return fieldName.ToLowerInvariant() switch
        {
            "brandcode" => 25,
            "partnumber" => 30,
            "model" => 20,
            "storagegb" or "capacitygb" => 15,
            "ramgb" => 12,
            "network" => 10,
            "drivetype" => 10,
            "edition" => 10,
            "cointype" => 15,
            "design" => 12,
            _ => 8
        };
    }

    private static MatchConfidence DetermineConfidence(MatchResult result)
    {
        if (result.HardRejectReasons.Count > 0)
        {
            return result.Score >= 50 ? MatchConfidence.Low : MatchConfidence.None;
        }

        return result.Score switch
        {
            >= 90 => MatchConfidence.Exact,
            >= 75 => MatchConfidence.High,
            >= 50 => MatchConfidence.Medium,
            >= 25 => MatchConfidence.Low,
            _ => MatchConfidence.None
        };
    }

    private static string BuildExplanation(MatchResult result, BaseFeaturePack supplier, BaseFeaturePack reference)
    {
        var parts = new List<string>();

        parts.Add($"Confidence: {result.Confidence}");
        parts.Add($"Score: {result.Score} (Base: {result.BaseScore}, Variant: {result.VariantScore})");

        if (result.HardRejectReasons.Count > 0)
        {
            parts.Add($"Hard mismatches: {string.Join("; ", result.HardRejectReasons)}");
        }

        if (result.SoftMatches.Count > 0)
        {
            parts.Add($"Soft matches: {string.Join("; ", result.SoftMatches.Take(5))}");
        }

        if (reference != null)
        {
            parts.Add($"Matched: {reference.BrandCode} {reference.Model}");
        }

        return string.Join(" | ", parts);
    }

    private static string NormalizeForComparison(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        var normalized = value.Trim().ToLowerInvariant();
        // Remove common variations
        normalized = Regex.Replace(normalized, @"\s+", " ");
        normalized = Regex.Replace(normalized, @"[_\-]", "");
        return normalized;
    }

    /// <summary>
    /// Determines if two model strings match using token-based comparison.
    /// Uses exact token matching to prevent false positives like "13" matching "13C".
    /// Handles generation variations like "AirPods Pro 2" vs "AirPods Pro 2nd Generation".
    /// </summary>
    private static bool ModelsMatch(string model1, string model2)
    {
        if (string.IsNullOrEmpty(model1) || string.IsNullOrEmpty(model2))
            return false;

        var norm1 = NormalizeModelForComparison(model1);
        var norm2 = NormalizeModelForComparison(model2);

        // Exact match after normalization
        if (norm1.Equals(norm2, StringComparison.OrdinalIgnoreCase))
            return true;

        // Token-based comparison using EXACT token equality (not substring containment).
        // This prevents "Redmi 13" from matching "Redmi 13C" -- the "C" suffix matters.
        var tokens1 = ExtractSignificantModelTokens(norm1);
        var tokens2 = ExtractSignificantModelTokens(norm2);

        if (tokens1.Count > 0 && tokens2.Count > 0)
        {
            // Both token sets must match exactly (order-independent).
            // Allow the longer set to contain extra tokens only if they are non-alphanumeric
            // model identifiers (e.g., stop words that slipped through).
            var shorter = tokens1.Count <= tokens2.Count ? tokens1 : tokens2;
            var longer = tokens1.Count <= tokens2.Count ? tokens2 : tokens1;

            // All tokens in the shorter set must have an exact match in the longer set
            var allShorterMatch = shorter.All(t =>
                longer.Any(l => l.Equals(t, StringComparison.OrdinalIgnoreCase)));

            if (allShorterMatch)
            {
                // The longer set may only have extra tokens that are NOT alphanumeric model identifiers.
                // If the longer set has extra alphanumeric tokens (like "c", "pro", "5g"), it's a different model.
                var extraTokens = longer
                    .Where(l => !shorter.Any(s => s.Equals(l, StringComparison.OrdinalIgnoreCase)))
                    .ToList();

                // If no extra tokens, it's an exact match
                if (extraTokens.Count == 0)
                    return true;

                // Extra tokens that are model-significant (contain digits or are known suffixes) mean different product
                var hasSignificantExtra = extraTokens.Any(t =>
                    Regex.IsMatch(t, @"\d") || IsModelSuffix(t));

                return !hasSignificantExtra;
            }
        }

        return false;
    }

    /// <summary>
    /// Checks if a token is a model-distinguishing suffix (e.g., "c", "s", "t", "x", "fe", "se").
    /// These single/two-letter suffixes differentiate product lines (Redmi 13 vs 13C).
    /// </summary>
    private static bool IsModelSuffix(string token)
    {
        var modelSuffixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "c", "s", "t", "x", "e", "a", "i", "r", "m",
            "fe", "se", "ce", "ne",
            "pro", "plus", "ultra", "max", "lite", "mini",
            "promax", "ultraplus"
        };
        return modelSuffixes.Contains(token);
    }

    /// <summary>
    /// Normalizes model name for comparison by handling generation patterns and common variations.
    /// </summary>
    private static string NormalizeModelForComparison(string model)
    {
        if (string.IsNullOrEmpty(model)) return string.Empty;

        var normalized = model.Trim().ToLowerInvariant();

        // Remove year markers (2022, 2023, 2024, etc.)
        normalized = Regex.Replace(normalized, @"\b20(2[0-9]|3[0-9])\b", "");

        // Normalize generation patterns to just the number
        // "2nd generation" → "2", "2nd gen" → "2", "gen 2" → "2", "generation 2" → "2"
        normalized = Regex.Replace(normalized, @"\b1st\s*(generation|gen)?\b", "1", RegexOptions.IgnoreCase);
        normalized = Regex.Replace(normalized, @"\b(first)\s*(generation|gen)?\b", "1", RegexOptions.IgnoreCase);
        normalized = Regex.Replace(normalized, @"\b2nd\s*(generation|gen)?\b", "2", RegexOptions.IgnoreCase);
        normalized = Regex.Replace(normalized, @"\b(second)\s*(generation|gen)?\b", "2", RegexOptions.IgnoreCase);
        normalized = Regex.Replace(normalized, @"\b3rd\s*(generation|gen)?\b", "3", RegexOptions.IgnoreCase);
        normalized = Regex.Replace(normalized, @"\b(third)\s*(generation|gen)?\b", "3", RegexOptions.IgnoreCase);
        normalized = Regex.Replace(normalized, @"\b4th\s*(generation|gen)?\b", "4", RegexOptions.IgnoreCase);
        normalized = Regex.Replace(normalized, @"\b(fourth)\s*(generation|gen)?\b", "4", RegexOptions.IgnoreCase);
        normalized = Regex.Replace(normalized, @"\b(gen|generation)\s*(\d+)\b", "$2", RegexOptions.IgnoreCase);

        // Remove connector type variations (Type-C, USB-C, USB Type-C, Lightning) - they're handled in variant layer
        normalized = Regex.Replace(normalized, @"\b(type[\-\s]?c|usb[\-\s]?c|usb\s*type[\-\s]?c|lightning)\b", "", RegexOptions.IgnoreCase);

        // Normalize common terms
        normalized = Regex.Replace(normalized, @"\bpro\s*max\b", "promax", RegexOptions.IgnoreCase);
        normalized = Regex.Replace(normalized, @"\bultra\s*plus\b", "ultraplus", RegexOptions.IgnoreCase);

        // Remove extra whitespace and dashes
        normalized = Regex.Replace(normalized, @"[\s\-_]+", " ");
        normalized = normalized.Trim();

        return normalized;
    }

    /// <summary>
    /// Extracts significant tokens from a model name (excludes common words).
    /// </summary>
    private static List<string> ExtractSignificantModelTokens(string model)
    {
        if (string.IsNullOrEmpty(model)) return new List<string>();

        var tokens = model.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var significantTokens = new List<string>();

        var stopWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "for", "with", "new", "edition", "series", "version"
        };

        foreach (var token in tokens)
        {
            if (token.Length >= 2 && !stopWords.Contains(token))
            {
                significantTokens.Add(token);
            }
        }

        return significantTokens;
    }

    private static string NormalizePartNumber(string partNumber)
    {
        if (string.IsNullOrEmpty(partNumber)) return string.Empty;
        // Remove spaces, dashes, underscores, convert to uppercase
        return Regex.Replace(partNumber.ToUpperInvariant(), @"[\s\-_]", "");
    }

    private static List<string> ExtractModelTokens(string model)
    {
        if (string.IsNullOrEmpty(model)) return new List<string>();

        // Extract alphanumeric tokens that look like model identifiers
        var matches = Regex.Matches(model, @"[A-Za-z]+\d+[A-Za-z0-9]*|\d+[A-Za-z]+[A-Za-z0-9]*|[A-Za-z]{2,}");
        return matches
            .Select(m => m.Value.ToLowerInvariant())
            .Where(t => t.Length >= 2 && !IsCommonWord(t))
            .Distinct()
            .ToList();
    }

    private static bool IsCommonWord(string token)
    {
        var commonWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "for", "with", "new", "pro", "max", "plus", "lite",
            "edition", "series", "version", "model", "type", "color", "black",
            "white", "blue", "red", "green", "gold", "silver", "grey", "gray",
            "گوشی", "موبایل", "لپ", "تاپ", "تبلت", "ساعت", "هوشمند"
        };
        return commonWords.Contains(token);
    }

    private static double CalculateStringSimilarity(string s1, string s2)
    {
        if (string.IsNullOrEmpty(s1) || string.IsNullOrEmpty(s2)) return 0;

        s1 = s1.ToLowerInvariant();
        s2 = s2.ToLowerInvariant();

        if (s1 == s2) return 1.0;

        // Token-based similarity
        var tokens1 = s1.Split('-', ' ', '_').ToHashSet(StringComparer.OrdinalIgnoreCase);
        var tokens2 = s2.Split('-', ' ', '_').ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (tokens1.Count == 0 || tokens2.Count == 0) return 0;

        var intersection = tokens1.Intersect(tokens2, StringComparer.OrdinalIgnoreCase).Count();
        var union = tokens1.Union(tokens2, StringComparer.OrdinalIgnoreCase).Count();

        return union > 0 ? (double)intersection / union : 0;
    }
}

/// <summary>
/// Builder for creating ProductMatcher from DigikalaReferenceIndex.
/// </summary>
public static class ProductMatcherBuilder
{
    /// <summary>
    /// Creates a ProductMatcher from a DigikalaReferenceIndex.
    /// Only includes High and Medium confidence products.
    /// </summary>
    public static ProductMatcher FromDigikalaIndex(DigikalaReferenceIndex index)
    {
        var featurePacks = index.GetMatchableProducts()
            .Where(p => FeaturePackFactory.IsSupported(p.CategoryCode))
            .Select(FeaturePackFactory.FromDigikalaProduct)
            .ToList();

        return new ProductMatcher(featurePacks);
    }

    /// <summary>
    /// Creates a ProductMatcher from multiple indexes.
    /// </summary>
    public static ProductMatcher FromMultipleIndexes(IEnumerable<DigikalaReferenceIndex> indexes)
    {
        var featurePacks = indexes
            .SelectMany(idx => idx.GetMatchableProducts())
            .Where(p => FeaturePackFactory.IsSupported(p.CategoryCode))
            .Select(FeaturePackFactory.FromDigikalaProduct)
            .ToList();

        return new ProductMatcher(featurePacks);
    }
}
