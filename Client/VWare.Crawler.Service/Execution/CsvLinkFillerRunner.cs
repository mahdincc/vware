using System.Text;
using System.Text.RegularExpressions;
using Domains.Enums;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Core.AI.Training;

namespace VWare.Crawler.Service.Execution;

/// <summary>
/// Fills missing supplier links in a CSV file using smart matching.
/// Requires Category + Brand to match, then finds best model match by specs.
/// Marks bot-filled links with "byBot" in the color column.
/// </summary>
public sealed class CsvLinkFillerRunner
{
    private readonly TrainingDataLoader _dataLoader;
    private readonly ILogger<CsvLinkFillerRunner> _logger;

    private const string BotMarker = "byBot";

    // Column indices for CSV (0-based)
    private const int SnappshopNameColumn = 7;   // "8-Snappshop Name"
    private const int CategoryColumn = 2;        // "3-Category"
    private const int BrandColumn = 3;           // "4-Brand"
    private const int FarnaaLinkColumn = 22;     // "34-Farnaa Link"
    private const int FarnaaColorColumn = 23;    // "35-Farnaa Color"

    public CsvLinkFillerRunner(
        TrainingDataLoader dataLoader,
        ILogger<CsvLinkFillerRunner> logger)
    {
        _dataLoader = dataLoader;
        _logger = logger;
    }

    /// <summary>
    /// Fills missing Farnaa links in the result CSV using smart matching.
    /// </summary>
    public async Task<CsvLinkFillerResult> FillFarnaaLinksAsync(
        string trainingCsvPath,
        string resultCsvPath,
        double minConfidence = 7.0,
        CancellationToken cancellationToken = default)
    {
        var result = new CsvLinkFillerResult { TargetShop = Shop.Farnaa };

        _logger.LogInformation("=== Smart CSV Link Filler for Farnaa ===");
        _logger.LogInformation("Training data: {TrainingPath}", trainingCsvPath);
        _logger.LogInformation("Result CSV: {ResultPath}", resultCsvPath);
        _logger.LogInformation("Min confidence: {MinConfidence}", minConfidence);

        // Step 1: Load training data
        _logger.LogInformation("Loading training data...");
        var trainingData = await _dataLoader.LoadFromCsvAsync(trainingCsvPath, cancellationToken);
        var farnaaTrainingMappings = trainingData.GetMappingsForShop(Shop.Farnaa);

        _logger.LogInformation("Loaded {Count} Farnaa training mappings", farnaaTrainingMappings.Count);

        if (farnaaTrainingMappings.Count == 0)
        {
            result.Error = "No Farnaa training data available";
            return result;
        }

        // Build lookup by Category + Brand
        var trainingByKey = BuildTrainingLookup(farnaaTrainingMappings);
        _logger.LogInformation("Training data indexed by {Count} Category+Brand combinations", trainingByKey.Count);

        // Step 2: Read result CSV and fill missing links
        if (!File.Exists(resultCsvPath))
        {
            result.Error = $"Result CSV not found: {resultCsvPath}";
            return result;
        }

        var lines = await File.ReadAllLinesAsync(resultCsvPath, Encoding.UTF8, cancellationToken);
        if (lines.Length == 0)
        {
            result.Error = "Result CSV is empty";
            return result;
        }

        var updatedLines = new List<string> { lines[0] }; // Keep header
        var rowNumber = 1;

        for (var i = 1; i < lines.Length; i++)
        {
            rowNumber++;
            var line = lines[i];

            if (string.IsNullOrWhiteSpace(line))
            {
                updatedLines.Add(line);
                continue;
            }

            var columns = ParseCsvLine(line);
            var productName = GetColumnValue(columns, SnappshopNameColumn);
            var category = GetColumnValue(columns, CategoryColumn);
            var brand = GetColumnValue(columns, BrandColumn);
            var existingLink = GetColumnValue(columns, FarnaaLinkColumn);

            // Skip if no product name
            if (string.IsNullOrWhiteSpace(productName))
            {
                updatedLines.Add(line);
                result.Skipped++;
                continue;
            }

            // Skip if already has a valid link
            if (!string.IsNullOrWhiteSpace(existingLink) && IsValidUrl(existingLink))
            {
                updatedLines.Add(line);
                result.Skipped++;
                continue;
            }

            result.TotalRows++;

            // Use category-aware confidence threshold
            var effectiveMinConfidence = GetMinConfidenceForCategory(category);
            if (effectiveMinConfidence == 7.0)
            {
                // Not an accessory category, use CLI-provided threshold
                effectiveMinConfidence = minConfidence;
            }

            // Try to find a match using smart matching
            var matchResult = FindSmartMatch(
                productName, category, brand, trainingByKey, minConfidence);

            if (matchResult == null)
            {
                updatedLines.Add(line);
                result.NoMatch++;
                continue;
            }

            if (matchResult.Score < effectiveMinConfidence)
            {
                _logger.LogDebug("Row {Row}: Score {Score:F1} below threshold for '{Name}'",
                    rowNumber, matchResult.Score, TruncateForLog(productName));
                updatedLines.Add(line);
                result.LowConfidence++;
                continue;
            }

            // Update the columns with new link and byBot marker
            EnsureColumnCount(columns, Math.Max(FarnaaLinkColumn, FarnaaColorColumn) + 1);
            columns[FarnaaLinkColumn] = matchResult.Url;
            columns[FarnaaColorColumn] = BotMarker;

            var updatedLine = ToCsvLine(columns);
            updatedLines.Add(updatedLine);
            result.Filled++;

            result.FilledLinks.Add(new CsvFilledLinkInfo
            {
                RowNumber = rowNumber,
                SourceTitle = productName,
                MatchedUrl = matchResult.Url,
                ConfidenceScore = matchResult.Score,
                MatchMethod = matchResult.Method
            });

            _logger.LogInformation("Row {Row}: Filled with {Url} (score: {Score:F1}, method: {Method})",
                rowNumber, matchResult.Url, matchResult.Score, matchResult.Method);
        }

        // Step 3: Write updated CSV
        await File.WriteAllLinesAsync(resultCsvPath, updatedLines, Encoding.UTF8, cancellationToken);

        _logger.LogInformation("=== Link Filler Complete ===");
        _logger.LogInformation("Filled: {Filled}, Skipped: {Skipped}, No Match: {NoMatch}, Low Confidence: {Low}",
            result.Filled, result.Skipped, result.NoMatch, result.LowConfidence);

        return result;
    }

    /// <summary>
    /// Builds a lookup from Category+Brand to list of training mappings.
    /// </summary>
    private static Dictionary<string, List<VerifiedProductMapping>> BuildTrainingLookup(
        IReadOnlyList<VerifiedProductMapping> mappings)
    {
        var lookup = new Dictionary<string, List<VerifiedProductMapping>>(StringComparer.OrdinalIgnoreCase);

        foreach (var mapping in mappings)
        {
            var key = $"{mapping.Category?.Trim()}|{mapping.Brand?.Trim()}";

            if (!lookup.TryGetValue(key, out var list))
            {
                list = new List<VerifiedProductMapping>();
                lookup[key] = list;
            }
            list.Add(mapping);
        }

        return lookup;
    }

    private static double GetMinConfidenceForCategory(string? category)
    {
        if (string.IsNullOrEmpty(category))
            return 7.0; // Default for unknown categories

        // Lower threshold for accessories - these have less specificity and higher variety
        var accessoryCategories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Handsfree", "PowerBank", "Speaker", "Charger", "Cable", "Case"
        };

        return accessoryCategories.Contains(category) ? 5.0 : 7.0;
    }

    /// <summary>
    /// Finds the best matching link using smart matching rules:
    /// 1. Category + Brand must match exactly
    /// 2. Model name should match
    /// 3. Score by matching specs (RAM, Storage, etc.)
    /// </summary>
    private SmartMatchResult? FindSmartMatch(
        string productName,
        string? category,
        string? brand,
        Dictionary<string, List<VerifiedProductMapping>> trainingByKey,
        double minConfidence)
    {
        // Use category-aware confidence threshold
        var effectiveMinConfidence = GetMinConfidenceForCategory(category);
        if (effectiveMinConfidence == 7.0)
        {
            // Not an accessory category, use CLI-provided threshold
            effectiveMinConfidence = minConfidence;
        }
        // Build lookup key
        var key = $"{category?.Trim()}|{brand?.Trim()}";

        // Find training data for same Category + Brand
        if (!trainingByKey.TryGetValue(key, out var candidates) || candidates.Count == 0)
        {
            return null; // No training data for this Category + Brand
        }

        // Extract features from source product
        var sourceFeatures = ExtractProductFeatures(productName);

        SmartMatchResult? bestMatch = null;

        foreach (var candidate in candidates)
        {
            if (!candidate.VerifiedLinks.TryGetValue(Shop.Farnaa, out var candidateUrl))
                continue;

            var candidateFeatures = ExtractProductFeatures(candidate.SourceProductName);

            // Calculate match score
            var score = CalculateMatchScore(sourceFeatures, candidateFeatures);

            if (score >= effectiveMinConfidence && (bestMatch == null || score > bestMatch.Score))
            {
                bestMatch = new SmartMatchResult
                {
                    Url = candidateUrl,
                    Score = score,
                    Method = $"smart_match:{sourceFeatures.Model ?? "unknown"}"
                };
            }
        }

        return bestMatch;
    }

    /// <summary>
    /// Extracts product features from a product name.
    /// </summary>
    private static ProductFeatureSet ExtractProductFeatures(string productName)
    {
        var features = new ProductFeatureSet { OriginalName = productName };

        // Normalize the name
        var name = productName.ToLowerInvariant();

        // Extract model name (simplified - looks for common patterns)
        features.Model = ExtractModelName(name);

        // Extract storage (e.g., "256 گیگابایت", "512gb", etc.)
        var storageMatch = Regex.Match(name, @"(\d+)\s*(gb|گیگابایت|گیگ)", RegexOptions.IgnoreCase);
        if (storageMatch.Success)
        {
            if (int.TryParse(storageMatch.Groups[1].Value, out var storage))
            {
                // Distinguish RAM from Storage by context
                if (name.Contains("ظرفیت") || name.Contains("حافظه") || name.Contains("capacity"))
                {
                    features.StorageGB = storage;
                }
                else if (name.Contains("رم") || name.Contains("ram"))
                {
                    features.RamGB = storage;
                }
                else if (storage >= 64) // Likely storage
                {
                    features.StorageGB = storage;
                }
                else // Likely RAM
                {
                    features.RamGB = storage;
                }
            }
        }

        // Extract RAM separately if present
        var ramMatch = Regex.Match(name, @"رم\s*(\d+)|ram\s*(\d+)|(\d+)\s*gb\s*ram", RegexOptions.IgnoreCase);
        if (ramMatch.Success)
        {
            var ramValue = ramMatch.Groups[1].Value;
            if (string.IsNullOrEmpty(ramValue)) ramValue = ramMatch.Groups[2].Value;
            if (string.IsNullOrEmpty(ramValue)) ramValue = ramMatch.Groups[3].Value;
            if (int.TryParse(ramValue, out var ram))
            {
                features.RamGB = ram;
            }
        }

        // Extract storage more specifically
        var storageSpecificMatch = Regex.Match(name, @"ظرفیت\s*(\d+)|capacity\s*(\d+)|(\d+)\s*(gb|گیگابایت)\s*(ظرفیت|حافظه)", RegexOptions.IgnoreCase);
        if (storageSpecificMatch.Success)
        {
            var storageValue = storageSpecificMatch.Groups[1].Value;
            if (string.IsNullOrEmpty(storageValue)) storageValue = storageSpecificMatch.Groups[2].Value;
            if (string.IsNullOrEmpty(storageValue)) storageValue = storageSpecificMatch.Groups[3].Value;
            if (int.TryParse(storageValue, out var storage))
            {
                features.StorageGB = storage;
            }
        }

        // Extract all numbers for spec matching
        var allNumbers = Regex.Matches(name, @"\d+")
            .Cast<Match>()
            .Select(m => int.TryParse(m.Value, out var n) ? n : 0)
            .Where(n => n > 0)
            .ToList();
        features.AllNumbers = allNumbers;

        return features;
    }

    /// <summary>
    /// Extracts model name from product title.
    /// </summary>
    private static string? ExtractModelName(string name)
    {
        // Common model patterns
        var patterns = new[]
        {
            // iPhone patterns
            @"iphone\s*(\d+\s*(pro\s*(max)?|plus|mini)?)",
            // Samsung Galaxy patterns
            @"galaxy\s*(s\d+|a\d+|z\s*(fold|flip)\s*\d*|buds\s*\d*(\s*pro)?)",
            // Xiaomi patterns
            @"(redmi\s*(note\s*)?\d+[a-z]*|poco\s*[a-z]\d+|mi\s*\d+)",
            // AirPods patterns
            @"airpods\s*(pro\s*\d*|\d+)",
            // Generic model pattern
            @"مدل\s+([a-z0-9\-\s]+)",
        };

        foreach (var pattern in patterns)
        {
            var match = Regex.Match(name, pattern, RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return match.Groups[1].Success ? match.Groups[1].Value.Trim() : match.Value.Trim();
            }
        }

        return null;
    }

    /// <summary>
    /// Calculates match score between source and candidate features.
    /// </summary>
    private static double CalculateMatchScore(ProductFeatureSet source, ProductFeatureSet candidate)
    {
        var score = 0.0;
        var maxScore = 10.0;

        // Model match is critical (5 points)
        if (!string.IsNullOrEmpty(source.Model) && !string.IsNullOrEmpty(candidate.Model))
        {
            var sourceModel = NormalizeModel(source.Model);
            var candidateModel = NormalizeModel(candidate.Model);

            if (sourceModel.Equals(candidateModel, StringComparison.OrdinalIgnoreCase))
            {
                score += 5.0;
            }
            else if (sourceModel.Contains(candidateModel, StringComparison.OrdinalIgnoreCase) ||
                     candidateModel.Contains(sourceModel, StringComparison.OrdinalIgnoreCase))
            {
                score += 3.0; // Partial model match
            }
            else
            {
                return 0; // Model mismatch - reject
            }
        }
        else
        {
            // No model info - try to match by numbers
            var commonNumbers = source.AllNumbers.Intersect(candidate.AllNumbers).Count();
            if (commonNumbers >= 2)
            {
                score += 2.0;
            }
            else
            {
                return 0; // Can't match without model info
            }
        }

        // Storage match (2 points)
        if (source.StorageGB.HasValue && candidate.StorageGB.HasValue)
        {
            if (source.StorageGB == candidate.StorageGB)
            {
                score += 2.0;
            }
            else
            {
                score -= 1.0; // Storage mismatch penalty
            }
        }

        // RAM match (2 points)
        if (source.RamGB.HasValue && candidate.RamGB.HasValue)
        {
            if (source.RamGB == candidate.RamGB)
            {
                score += 2.0;
            }
            else
            {
                score -= 0.5; // RAM mismatch - smaller penalty
            }
        }

        // Bonus for overall similarity
        if (source.AllNumbers.Count > 0 && candidate.AllNumbers.Count > 0)
        {
            var overlap = source.AllNumbers.Intersect(candidate.AllNumbers).Count();
            var total = source.AllNumbers.Union(candidate.AllNumbers).Count();
            score += (overlap / (double)total) * 1.0; // Up to 1 bonus point
        }

        return Math.Min(score, maxScore);
    }

    /// <summary>
    /// Normalizes model name for comparison.
    /// </summary>
    private static string NormalizeModel(string model)
    {
        // Remove common suffixes and normalize
        var normalized = model.ToLowerInvariant()
            .Replace("-", " ")
            .Replace("_", " ");

        // Remove extra spaces
        normalized = Regex.Replace(normalized, @"\s+", " ").Trim();

        return normalized;
    }

    private static bool IsValidUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;

        var trimmed = url.Trim();
        return trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
               trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
    }

    private static string? GetColumnValue(List<string> columns, int index)
    {
        if (index < 0 || index >= columns.Count)
            return null;
        var value = columns[index]?.Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static void EnsureColumnCount(List<string> columns, int minCount)
    {
        while (columns.Count < minCount)
        {
            columns.Add("");
        }
    }

    private static List<string> ParseCsvLine(string line)
    {
        var values = new List<string>();
        if (string.IsNullOrEmpty(line))
            return values;

        var sb = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    sb.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                values.Add(sb.ToString());
                sb.Clear();
            }
            else
            {
                sb.Append(c);
            }
        }

        values.Add(sb.ToString());
        return values;
    }

    private static string ToCsvLine(List<string> columns)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < columns.Count; i++)
        {
            if (i > 0) sb.Append(',');

            var value = columns[i] ?? "";
            if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            {
                sb.Append('"');
                sb.Append(value.Replace("\"", "\"\""));
                sb.Append('"');
            }
            else
            {
                sb.Append(value);
            }
        }
        return sb.ToString();
    }

    private static string TruncateForLog(string? text, int maxLength = 50)
    {
        if (string.IsNullOrEmpty(text))
            return "";
        return text.Length <= maxLength ? text : text[..maxLength] + "...";
    }
}

/// <summary>
/// Product features extracted from a product name.
/// </summary>
internal sealed class ProductFeatureSet
{
    public string OriginalName { get; set; } = "";
    public string? Model { get; set; }
    public int? StorageGB { get; set; }
    public int? RamGB { get; set; }
    public List<int> AllNumbers { get; set; } = new();
}

/// <summary>
/// Result of smart matching.
/// </summary>
internal sealed class SmartMatchResult
{
    public string Url { get; set; } = "";
    public double Score { get; set; }
    public string Method { get; set; } = "";
}

/// <summary>
/// Result of CSV link filler operation.
/// </summary>
public sealed class CsvLinkFillerResult
{
    public Shop TargetShop { get; set; }
    public int TotalRows { get; set; }
    public int Filled { get; set; }
    public int Skipped { get; set; }
    public int NoMatch { get; set; }
    public int LowConfidence { get; set; }
    public string? Error { get; set; }
    public List<CsvFilledLinkInfo> FilledLinks { get; } = new();
}

/// <summary>
/// Information about a filled link.
/// </summary>
public sealed class CsvFilledLinkInfo
{
    public int RowNumber { get; set; }
    public string? SourceTitle { get; set; }
    public string? MatchedUrl { get; set; }
    public double ConfidenceScore { get; set; }
    public string? MatchMethod { get; set; }
}
