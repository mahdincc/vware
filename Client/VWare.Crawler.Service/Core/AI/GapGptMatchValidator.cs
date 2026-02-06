using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Configuration;

namespace VWare.Crawler.Service.Core.AI;

/// <summary>
/// GapGPT-based secondary match validator.
/// Loads category-specific training rules from markdown files and uses GapGPT
/// to validate whether two products are the same.
/// </summary>
public sealed class GapGptMatchValidator : IMatchValidator
{
    private readonly IGapGptClient _gapGptClient;
    private readonly MatchValidationOptions _options;
    private readonly ILogger<GapGptMatchValidator> _logger;

    private readonly ConcurrentDictionary<string, CategoryTrainingData> _trainingCache = new();
    private bool _trainingFilesLoaded;
    private readonly object _loadLock = new();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    /// <summary>
    /// Maps category names to their training file names.
    /// </summary>
    private static readonly Dictionary<string, string> CategoryFileMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Mobile"] = "mobile-matching.md",
        ["Headphone"] = "headphone-matching.md",
        ["Smartwatch"] = "smartwatch-matching.md",
        ["Cover"] = "cover-glass-matching.md",
        ["ScreenProtector"] = "cover-glass-matching.md"
    };

    public GapGptMatchValidator(
        IGapGptClient gapGptClient,
        IOptions<MatchValidationOptions> options,
        ILogger<GapGptMatchValidator> logger)
    {
        _gapGptClient = gapGptClient;
        _options = options.Value;
        _logger = logger;

        if (_options.Enabled)
        {
            _logger.LogInformation(
                "GapGPT match validator initialized. Threshold={Threshold}%, TrainingPath={Path}",
                _options.ApprovalConfidenceThreshold,
                _options.TrainingFilesPath);
        }
        else
        {
            _logger.LogDebug("GapGPT match validator is disabled");
        }
    }

    /// <inheritdoc/>
    public bool IsAvailable => _options.Enabled && _gapGptClient.IsAvailable;

    /// <inheritdoc/>
    public async Task<MatchValidationResult> ValidateMatchAsync(
        MatchValidationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!IsAvailable)
        {
            _logger.LogDebug("Match validator is not available, skipping validation");
            return MatchValidationResult.Skipped("Validator not available");
        }

        if (string.IsNullOrWhiteSpace(request.SourceTitle) || string.IsNullOrWhiteSpace(request.CandidateTitle))
        {
            return MatchValidationResult.Error("Source or candidate title is empty");
        }

        var sw = Stopwatch.StartNew();

        try
        {
            // Detect category if not provided
            var category = request.Category
                ?? DetectCategory(request.SourceTitle)
                ?? DetectCategory(request.CandidateTitle);

            _logger.LogDebug(
                "Validating match: '{Source}' vs '{Candidate}' category={Category}",
                Truncate(request.SourceTitle, 60),
                Truncate(request.CandidateTitle, 60),
                category ?? "unknown");

            // Load training data for the category
            EnsureTrainingFilesLoaded();
            var trainingData = category != null && _trainingCache.TryGetValue(category, out var td) ? td : null;

            // Build prompt
            var prompt = BuildValidationPrompt(request, category, trainingData);

            // Send to GapGPT with timeout
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));

            var response = await _gapGptClient.SendChatAsync(
                prompt,
                model: _options.Model,
                temperature: _options.Temperature,
                maxTokens: _options.MaxTokens,
                jsonMode: true,
                cancellationToken: cts.Token);

            sw.Stop();

            // Parse response
            var result = ParseValidationResponse(response, sw.Elapsed);

            _logger.LogDebug(
                "Validation result: approved={Approved} confidence={Confidence} reason={Reason} elapsed={Elapsed}ms",
                result.IsApproved, result.Confidence, result.Reason, sw.ElapsedMilliseconds);

            return result;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            sw.Stop();
            _logger.LogWarning("GapGPT validation timed out after {Timeout}s", _options.TimeoutSeconds);
            return HandleFailure("Validation timed out", sw.Elapsed);
        }
        catch (GapGptUnavailableException ex)
        {
            sw.Stop();
            _logger.LogWarning(ex, "GapGPT unavailable for validation");
            return HandleFailure($"GapGPT unavailable: {ex.Message}", sw.Elapsed);
        }
        catch (Exception ex)
        {
            sw.Stop();
            _logger.LogError(ex, "Unexpected error during match validation");
            return HandleFailure($"Unexpected error: {ex.Message}", sw.Elapsed);
        }
    }

    /// <summary>
    /// Detects the product category from a product title.
    /// </summary>
    public static string? DetectCategory(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return null;

        var lower = title.ToLowerInvariant();

        // Screen Protector (check before Cover - more specific)
        if (lower.Contains("گلس") || lower.Contains("محافظ صفحه") ||
            lower.Contains("screen protector") || lower.Contains("tempered glass") ||
            lower.Contains("hydrogel") || lower.Contains("هیدروژل") ||
            lower.Contains("سرامیکی") || lower.Contains("پرایوسی") ||
            lower.Contains("نانو گلس"))
            return "ScreenProtector";

        // Cover/Case
        if (lower.Contains("کاور") || lower.Contains("قاب") || lower.Contains("کیف") ||
            lower.Contains("case") || lower.Contains("cover") || lower.Contains("بامپر") ||
            lower.Contains("محافظ لنز"))
            return "Cover";

        // Headphone/Earphone (check before Mobile)
        if (lower.Contains("ایرفون") || lower.Contains("هندزفری") || lower.Contains("هدفون") ||
            lower.Contains("airpods") || lower.Contains("buds") || lower.Contains("headphone") ||
            lower.Contains("earphone") || lower.Contains("handsfree") || lower.Contains("هدست"))
            return "Headphone";

        // Smartwatch
        if (lower.Contains("ساعت هوشمند") || lower.Contains("smartwatch") || lower.Contains("smart watch") ||
            lower.Contains("مچ بند") || lower.Contains("مچ‌بند") || lower.Contains("smart band") ||
            lower.Contains("apple watch") || lower.Contains("galaxy watch") ||
            lower.Contains("می‌بند") || lower.Contains("mi band") || lower.Contains("amazfit"))
            return "Smartwatch";

        // Mobile (most common - check last)
        if (lower.Contains("گوشی") || lower.Contains("موبایل") ||
            lower.Contains("mobile") || lower.Contains("phone") || lower.Contains("smartphone"))
            return "Mobile";

        return null;
    }

    #region Training File Loading

    private void EnsureTrainingFilesLoaded()
    {
        if (_trainingFilesLoaded) return;

        lock (_loadLock)
        {
            if (_trainingFilesLoaded) return;

            try
            {
                LoadTrainingFiles();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load training files from {Path}", _options.TrainingFilesPath);
            }

            _trainingFilesLoaded = true;
        }
    }

    private void LoadTrainingFiles()
    {
        if (!Directory.Exists(_options.TrainingFilesPath))
        {
            _logger.LogWarning("Training files directory does not exist: {Path}", _options.TrainingFilesPath);
            return;
        }

        // Deduplicate file names (Cover and ScreenProtector share the same file)
        var uniqueFiles = CategoryFileMap
            .GroupBy(kv => kv.Value, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Select(kv => kv.Key).ToList());

        foreach (var (fileName, categories) in uniqueFiles)
        {
            var filePath = Path.Combine(_options.TrainingFilesPath, fileName);
            if (!File.Exists(filePath))
            {
                _logger.LogDebug("Training file not found: {File}", filePath);
                continue;
            }

            try
            {
                var content = File.ReadAllText(filePath);
                var trainingData = ParseTrainingFile(content);

                foreach (var category in categories)
                {
                    _trainingCache[category] = trainingData;
                }

                _logger.LogDebug(
                    "Loaded training file {File} for categories [{Categories}]: {RuleLen} chars rules, {ExampleCount} examples",
                    fileName,
                    string.Join(", ", categories),
                    trainingData.HardRejectRules.Length,
                    trainingData.FewShotExamples.Count);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to parse training file: {File}", filePath);
            }
        }

        _logger.LogInformation("Loaded training data for {Count} categories", _trainingCache.Count);
    }

    private CategoryTrainingData ParseTrainingFile(string content)
    {
        var hardRejectRules = ExtractSection(content, "## Hard Reject Fields");
        var testCasesSection = ExtractSection(content, "## Test Cases");
        var fewShotExamples = ExtractFewShotExamples(testCasesSection);

        return new CategoryTrainingData
        {
            HardRejectRules = hardRejectRules,
            FewShotExamples = fewShotExamples
        };
    }

    private static string ExtractSection(string content, string sectionHeader)
    {
        // Find section start - match headers with or without emoji prefixes
        var headerPattern = @"^##\s+.*?" + Regex.Escape(sectionHeader.Replace("## ", ""));
        var startMatch = Regex.Match(content, headerPattern, RegexOptions.Multiline | RegexOptions.IgnoreCase);

        if (!startMatch.Success)
        {
            // Try without the ## prefix for exact match
            var idx = content.IndexOf(sectionHeader, StringComparison.OrdinalIgnoreCase);
            if (idx < 0) return string.Empty;

            var endIdx = FindNextSectionStart(content, idx + sectionHeader.Length);
            return content[idx..endIdx].Trim();
        }

        var sectionStart = startMatch.Index;
        var nextSection = FindNextSectionStart(content, sectionStart + startMatch.Length);
        var section = content[sectionStart..nextSection].Trim();

        // Truncate if too long (keep prompt under control)
        if (section.Length > 2000)
        {
            section = section[..2000] + "\n...";
        }

        return section;
    }

    private static int FindNextSectionStart(string content, int fromIndex)
    {
        // Find the next ## heading after fromIndex
        var match = Regex.Match(content[fromIndex..], @"^---$|^## ", RegexOptions.Multiline);
        return match.Success ? fromIndex + match.Index : content.Length;
    }

    private List<string> ExtractFewShotExamples(string testCasesSection)
    {
        if (string.IsNullOrWhiteSpace(testCasesSection))
            return [];

        var examples = new List<string>();
        var lines = testCasesSection.Split('\n');

        // Extract test case rows from markdown tables
        var inTable = false;
        var headerSkipped = false;

        foreach (var line in lines)
        {
            var trimmed = line.Trim();

            // Detect table rows (start with |)
            if (trimmed.StartsWith('|') && trimmed.EndsWith('|'))
            {
                // Skip separator rows (|---|---|...)
                if (trimmed.Contains("---"))
                {
                    headerSkipped = true;
                    continue;
                }

                // Skip header row (first row before separator)
                if (!headerSkipped && !inTable)
                {
                    inTable = true;
                    continue;
                }

                if (headerSkipped)
                {
                    // Parse table row: | # | Source | Target | Result | Reason |
                    var cells = trimmed.Split('|', StringSplitOptions.RemoveEmptyEntries)
                        .Select(c => c.Trim())
                        .ToArray();

                    if (cells.Length >= 5)
                    {
                        var source = cells[1];
                        var target = cells[2];
                        var result = cells[3];
                        var reason = cells[4];

                        examples.Add($"Source: {source}\nTarget: {target}\nResult: {result}\nReason: {reason}");
                    }
                }
            }
            else
            {
                // Reset table state when we leave the table
                if (inTable)
                {
                    inTable = false;
                    headerSkipped = false;
                }
            }

            if (examples.Count >= _options.FewShotExampleCount * 2) // Gather extra, will pick balanced set
                break;
        }

        // Return a balanced set: half matches, half rejections
        var matches = examples.Where(e => e.Contains("MATCH") && !e.Contains("REJECT")).ToList();
        var rejections = examples.Where(e => e.Contains("REJECT")).ToList();

        var balanced = new List<string>();
        var halfCount = _options.FewShotExampleCount / 2;

        balanced.AddRange(matches.Take(Math.Max(1, halfCount)));
        balanced.AddRange(rejections.Take(Math.Max(1, _options.FewShotExampleCount - balanced.Count)));

        // Fill remaining slots if needed
        if (balanced.Count < _options.FewShotExampleCount)
        {
            var remaining = examples.Except(balanced).Take(_options.FewShotExampleCount - balanced.Count);
            balanced.AddRange(remaining);
        }

        return balanced.Take(_options.FewShotExampleCount).ToList();
    }

    #endregion

    #region Prompt Building

    private string BuildValidationPrompt(
        MatchValidationRequest request,
        string? category,
        CategoryTrainingData? trainingData)
    {
        var sb = new System.Text.StringBuilder();

        sb.AppendLine("You are a product matching validator for Iranian e-commerce.");
        sb.AppendLine("Your job is to determine if two product listings refer to the EXACT SAME product variant.");
        sb.AppendLine();

        if (category != null)
        {
            sb.AppendLine($"CATEGORY: {category}");
            sb.AppendLine();
        }

        // Include hard reject rules from training file
        if (trainingData != null && !string.IsNullOrWhiteSpace(trainingData.HardRejectRules))
        {
            sb.AppendLine(trainingData.HardRejectRules);
            sb.AppendLine();
        }
        else
        {
            // Fallback generic rules when no training data is available
            sb.AppendLine("HARD REJECT RULES (if ANY of these differ, products are DIFFERENT):");
            sb.AppendLine("1. Brand must match (Persian/English equivalents OK)");
            sb.AppendLine("2. Model must match EXACTLY including suffixes (13 != 13C, 14T != 14)");
            sb.AppendLine("3. Variant must match (Pro != base, Ultra != Pro)");
            sb.AppendLine("4. Storage must match (128GB != 256GB)");
            sb.AppendLine("5. RAM must match (8GB != 12GB)");
            sb.AppendLine("6. For watches: Size must match (41mm != 45mm)");
            sb.AppendLine("7. For headphones: Generation must match (Pro 2 != Pro 3)");
            sb.AppendLine("8. For accessories: Compatible device must match EXACTLY");
            sb.AppendLine();
        }

        // Include few-shot examples
        if (_options.IncludeFewShotExamples && trainingData?.FewShotExamples.Count > 0)
        {
            sb.AppendLine("EXAMPLES:");
            foreach (var example in trainingData.FewShotExamples)
            {
                sb.AppendLine(example);
                sb.AppendLine();
            }
        }

        // Products to compare
        sb.AppendLine("PRODUCTS TO COMPARE:");
        sb.AppendLine($"Source: {request.SourceTitle}");
        sb.AppendLine($"Candidate: {request.CandidateTitle}");
        sb.AppendLine();

        // Include extracted features if available
        if (request.SourceFeatures != null)
        {
            sb.AppendLine("SOURCE FEATURES (pre-extracted):");
            AppendFeatures(sb, request.SourceFeatures);
            sb.AppendLine();
        }

        if (request.CandidateFeatures != null)
        {
            sb.AppendLine("CANDIDATE FEATURES (pre-extracted):");
            AppendFeatures(sb, request.CandidateFeatures);
            sb.AppendLine();
        }

        sb.AppendLine("Are these the EXACT SAME product variant?");
        sb.AppendLine("Respond ONLY with JSON (no markdown, no explanation):");
        sb.AppendLine("{\"match\": true/false, \"confidence\": 0-100, \"reason\": \"brief\", \"mismatched_fields\": []}");

        return sb.ToString();
    }

    private static void AppendFeatures(System.Text.StringBuilder sb, ProductFeatures features)
    {
        if (!string.IsNullOrEmpty(features.Brand))
            sb.AppendLine($"  Brand: {features.Brand}");
        if (!string.IsNullOrEmpty(features.Model))
            sb.AppendLine($"  Model: {features.Model}");
        if (features.Variants.Count > 0)
            sb.AppendLine($"  Variant: {string.Join(" ", features.Variants)}");
        if (features.StorageGb.HasValue)
            sb.AppendLine($"  Storage: {features.StorageGb}GB");
        if (features.RamGb.HasValue)
            sb.AppendLine($"  RAM: {features.RamGb}GB");
        if (features.Network.HasValue)
            sb.AppendLine($"  Network: {features.Network}");
        if (!string.IsNullOrEmpty(features.CountryToken))
            sb.AppendLine($"  Region: {features.CountryToken}");
        if (!string.IsNullOrEmpty(features.Category))
            sb.AppendLine($"  Category: {features.Category}");
    }

    #endregion

    #region Response Parsing

    private MatchValidationResult ParseValidationResponse(string response, TimeSpan elapsed)
    {
        if (string.IsNullOrWhiteSpace(response))
        {
            _logger.LogWarning("Empty response from GapGPT validation");
            return HandleFailure("Empty response", elapsed);
        }

        try
        {
            // Strip markdown code fences if present
            var json = response.Trim();
            if (json.StartsWith("```"))
            {
                var startIdx = json.IndexOf('{');
                var endIdx = json.LastIndexOf('}');
                if (startIdx >= 0 && endIdx > startIdx)
                {
                    json = json[startIdx..(endIdx + 1)];
                }
            }

            // Also handle cases where response has text before/after JSON
            if (!json.StartsWith('{'))
            {
                var startIdx = json.IndexOf('{');
                var endIdx = json.LastIndexOf('}');
                if (startIdx >= 0 && endIdx > startIdx)
                {
                    json = json[startIdx..(endIdx + 1)];
                }
            }

            var parsed = JsonSerializer.Deserialize<ValidationJsonResponse>(json, JsonOptions);

            if (parsed == null)
            {
                _logger.LogWarning("Failed to deserialize validation response: {Response}", Truncate(response, 200));
                return HandleFailure("Failed to parse response", elapsed);
            }

            var isMatch = parsed.Match;
            var confidence = Math.Clamp(parsed.Confidence, 0, 100);
            var reason = parsed.Reason ?? (isMatch ? "Match confirmed" : "Match rejected");
            var mismatchedFields = parsed.MismatchedFields ?? [];

            // Apply confidence threshold
            if (isMatch && confidence < _options.ApprovalConfidenceThreshold)
            {
                _logger.LogDebug(
                    "GapGPT said match but confidence {Confidence} < threshold {Threshold}",
                    confidence, _options.ApprovalConfidenceThreshold);

                return MatchValidationResult.Rejected(
                    $"Confidence {confidence}% below threshold {_options.ApprovalConfidenceThreshold}%",
                    mismatchedFields,
                    confidence,
                    elapsed,
                    response);
            }

            if (isMatch)
            {
                return new MatchValidationResult
                {
                    IsApproved = true,
                    Confidence = confidence,
                    Reason = reason,
                    MismatchedFields = mismatchedFields,
                    Elapsed = elapsed,
                    RawResponse = response
                };
            }

            return MatchValidationResult.Rejected(reason, mismatchedFields, confidence, elapsed, response);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "JSON parse error in validation response: {Response}", Truncate(response, 200));
            return HandleFailure($"JSON parse error: {ex.Message}", elapsed);
        }
    }

    #endregion

    #region Helpers

    private MatchValidationResult HandleFailure(string reason, TimeSpan elapsed)
    {
        if (_options.RejectOnValidatorFailure)
        {
            return MatchValidationResult.Rejected($"Validator failure (rejecting): {reason}", elapsed: elapsed);
        }

        _logger.LogDebug("Validator failure but passing through: {Reason}", reason);
        return new MatchValidationResult
        {
            IsApproved = true,
            Confidence = 0,
            Reason = $"Validator failure (passing through): {reason}",
            Elapsed = elapsed
        };
    }

    private static string Truncate(string text, int maxLength)
    {
        if (string.IsNullOrEmpty(text)) return text;
        return text.Length <= maxLength ? text : text[..maxLength] + "...";
    }

    #endregion

    #region Inner Types

    /// <summary>
    /// Cached training data extracted from a category markdown file.
    /// </summary>
    private sealed class CategoryTrainingData
    {
        public string HardRejectRules { get; init; } = string.Empty;
        public List<string> FewShotExamples { get; init; } = [];
    }

    /// <summary>
    /// JSON structure expected from GapGPT validation responses.
    /// </summary>
    private sealed class ValidationJsonResponse
    {
        public bool Match { get; set; }
        public double Confidence { get; set; }
        public string? Reason { get; set; }

        [System.Text.Json.Serialization.JsonPropertyName("mismatched_fields")]
        public List<string>? MismatchedFields { get; set; }
    }

    #endregion
}
