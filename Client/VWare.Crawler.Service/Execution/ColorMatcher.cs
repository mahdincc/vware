using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using VWare.Calculator.Service.Infrastructure;

namespace VWare.Crawler.Service.Execution
{
    /// <summary>
    /// Result of color matching with detailed diagnostics.
    /// </summary>
    public sealed record ColorMatchResult(
        bool IsMatch,
        ColorMatchType MatchType,
        string RequestedNormalized,
        string VariantNormalized,
        double? TokenOverlapScore,
        string? MatchDetail);

    /// <summary>
    /// Type of color match achieved.
    /// </summary>
    public enum ColorMatchType
    {
        /// <summary>No match found.</summary>
        NoMatch,
        /// <summary>Exact canonical match after normalization.</summary>
        Canonical,
        /// <summary>Match via color alias dictionary.</summary>
        Alias,
        /// <summary>One color contains the other.</summary>
        Contains,
        /// <summary>Token overlap above threshold.</summary>
        TokenOverlap,
        /// <summary>Single variant fallback (when allowed).</summary>
        Fallback
    }

    /// <summary>
    /// Per-supplier color matching configuration.
    /// </summary>
    public sealed class ColorMatchingConfig
    {
        /// <summary>
        /// When true, require exact canonical match only (strict mode).
        /// When false (default), use full matching ladder.
        /// </summary>
        public bool PreferExactColor { get; set; } = false;

        /// <summary>
        /// When true, allow single-variant fallback when no color match.
        /// </summary>
        public bool AllowColorFallback { get; set; } = true;

        /// <summary>
        /// Minimum token overlap score (0.0-1.0) for TokenOverlap match type.
        /// </summary>
        public double MinTokenOverlapScore { get; set; } = 0.4;

        /// <summary>
        /// Default config for suppliers with known color inconsistencies.
        /// </summary>
        public static ColorMatchingConfig Relaxed => new()
        {
            PreferExactColor = false,
            AllowColorFallback = true,
            MinTokenOverlapScore = 0.4
        };

        /// <summary>
        /// Strict config for suppliers with consistent naming.
        /// </summary>
        public static ColorMatchingConfig Strict => new()
        {
            PreferExactColor = true,
            AllowColorFallback = false,
            MinTokenOverlapScore = 0.6
        };
    }

    /// <summary>
    /// Multi-step color matching with alias support and token overlap.
    /// Implements the matching ladder: Canonical -> Alias -> Contains -> TokenOverlap -> Fallback
    /// </summary>
    public sealed class ColorMatcher
    {
        private static readonly Regex SeparatorRegex = new(@"[\s\-_،,;:\.]+", RegexOptions.Compiled);
        private static readonly Regex NonSemanticTokensRegex = new(@"(color|رنگ|colour)[\s:]*", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly char[] TokenSeparators = { ' ', '-', '_', '،', ',', ';', ':', '.' };

        private readonly ColorMatchingConfig _config;

        public ColorMatcher() : this(ColorMatchingConfig.Relaxed)
        {
        }

        public ColorMatcher(ColorMatchingConfig config)
        {
            _config = config ?? ColorMatchingConfig.Relaxed;
        }

        /// <summary>
        /// Attempt to match requested color against a variant color using the matching ladder.
        /// </summary>
        public ColorMatchResult Match(string? requested, string? variant)
        {
            var requestedNorm = NormalizeColor(requested);
            var variantNorm = NormalizeColor(variant);

            if (string.IsNullOrEmpty(requestedNorm) || string.IsNullOrEmpty(variantNorm))
            {
                return new ColorMatchResult(false, ColorMatchType.NoMatch, requestedNorm, variantNorm, null, "empty-input");
            }

            // Step 1: Exact canonical match
            if (string.Equals(requestedNorm, variantNorm, StringComparison.Ordinal))
            {
                return new ColorMatchResult(true, ColorMatchType.Canonical, requestedNorm, variantNorm, 1.0, "exact");
            }

            if (_config.PreferExactColor)
            {
                // Strict mode: only canonical matches allowed
                return new ColorMatchResult(false, ColorMatchType.NoMatch, requestedNorm, variantNorm, null, "strict-mode-no-match");
            }

            // Step 2: Alias match
            if (TryAliasMatch(requested, variant, out var aliasDetail))
            {
                return new ColorMatchResult(true, ColorMatchType.Alias, requestedNorm, variantNorm, null, aliasDetail);
            }

            // Step 3: Contains match
            if (TryContainsMatch(requestedNorm, variantNorm, out var containsDetail))
            {
                return new ColorMatchResult(true, ColorMatchType.Contains, requestedNorm, variantNorm, null, containsDetail);
            }

            // Step 4: Token overlap
            var overlapScore = ComputeTokenOverlapScore(requestedNorm, variantNorm);
            if (overlapScore >= _config.MinTokenOverlapScore)
            {
                return new ColorMatchResult(true, ColorMatchType.TokenOverlap, requestedNorm, variantNorm, overlapScore, $"overlap:{overlapScore:F2}");
            }

            return new ColorMatchResult(false, ColorMatchType.NoMatch, requestedNorm, variantNorm, overlapScore, "no-match");
        }

        /// <summary>
        /// Select best matching variant from a list using the matching ladder.
        /// </summary>
        public (T? Variant, ColorMatchResult Result) SelectBestMatch<T>(
            string? requestedColor,
            IReadOnlyList<T> variants,
            Func<T, string?> colorSelector)
        {
            if (variants == null || variants.Count == 0)
            {
                return (default, new ColorMatchResult(false, ColorMatchType.NoMatch,
                    NormalizeColor(requestedColor), string.Empty, null, "no-variants"));
            }

            var requestedNorm = NormalizeColor(requestedColor);

            // Try to find best match using the ladder
            T? bestCandidate = default;
            ColorMatchResult? bestResult = null;

            foreach (var variant in variants)
            {
                var variantColor = colorSelector(variant);
                var result = Match(requestedColor, variantColor);

                if (result.IsMatch)
                {
                    // Priority: Canonical > Alias > Contains > TokenOverlap
                    if (bestResult == null || result.MatchType < bestResult.MatchType)
                    {
                        bestCandidate = variant;
                        bestResult = result;
                    }
                    else if (result.MatchType == bestResult.MatchType &&
                             result.MatchType == ColorMatchType.TokenOverlap &&
                             result.TokenOverlapScore > bestResult.TokenOverlapScore)
                    {
                        // For token overlap, prefer higher score
                        bestCandidate = variant;
                        bestResult = result;
                    }
                }
            }

            if (bestResult != null && bestResult.IsMatch)
            {
                return (bestCandidate, bestResult);
            }

            // Step 5: Fallback (if allowed and single variant)
            // IMPORTANT: Only allow fallback when:
            // - No specific color was requested (empty requestedNorm), OR
            // - The single variant has no color info (supplier doesn't provide colors)
            // Do NOT fallback when a specific color is requested but a different specific color exists
            // (e.g., requested Purple but only Black available = NOT_FOUND, not fallback)
            if (_config.AllowColorFallback && variants.Count == 1)
            {
                var singleVariant = variants[0];
                var singleColor = colorSelector(singleVariant);
                var singleColorNorm = NormalizeColor(singleColor);

                // Allow fallback only if:
                // 1. No color was requested (requestedNorm is empty), OR
                // 2. Variant has no color info (singleColorNorm is empty)
                var noColorRequested = string.IsNullOrEmpty(requestedNorm);
                var variantHasNoColor = string.IsNullOrEmpty(singleColorNorm);

                if (noColorRequested || variantHasNoColor)
                {
                    return (singleVariant, new ColorMatchResult(
                        true,
                        ColorMatchType.Fallback,
                        requestedNorm,
                        singleColorNorm,
                        null,
                        "single-variant-fallback"));
                }

                // Specific color requested but different color available - NOT a match
                // Return no-match so the system correctly reports "color not available"
            }

            return (default, new ColorMatchResult(
                false,
                ColorMatchType.NoMatch,
                requestedNorm,
                string.Empty,
                null,
                "no-match-found"));
        }

        /// <summary>
        /// Normalize color string: trim, lowercase, remove non-semantic tokens,
        /// collapse whitespace, normalize Persian/Arabic characters.
        /// </summary>
        public static string NormalizeColor(string? input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return string.Empty;
            }

            // Step 1: Trim and lowercase
            var result = input.Trim().ToLowerInvariant();

            // Step 2: Normalize Persian/Arabic characters
            result = NormalizePersianArabic(result);

            // Step 3: Remove non-semantic tokens like "color:", "رنگ:"
            result = NonSemanticTokensRegex.Replace(result, "");

            // Step 4: Remove Unicode format characters
            var sb = new System.Text.StringBuilder(result.Length);
            foreach (var ch in result)
            {
                var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat != UnicodeCategory.Format)
                {
                    sb.Append(ch);
                }
            }
            result = sb.ToString();

            // Step 5: Collapse repeated separators and whitespace
            result = SeparatorRegex.Replace(result, " ").Trim();

            return result;
        }

        private static string NormalizePersianArabic(string input)
        {
            // Replace Arabic ye/ke with Persian equivalents
            return input
                .Replace('\u064A', '\u06CC')  // ي -> ی
                .Replace('\u0643', '\u06A9')  // ك -> ک
                .Replace('\u0649', '\u06CC')  // ى -> ی
                .Replace("ة", "ه")            // ة -> ه
                .Replace("آ", "ا");           // آ -> ا (optional: normalize alef)
        }

        private bool TryAliasMatch(string? requested, string? variant, out string detail)
        {
            detail = string.Empty;

            if (string.IsNullOrWhiteSpace(requested) || string.IsNullOrWhiteSpace(variant))
            {
                return false;
            }

            var requestedTrimmed = requested.Trim();
            var variantTrimmed = variant.Trim();

            // Check if requested color has aliases that match variant
            if (ColorAliasDictionary.Aliases.TryGetValue(requestedTrimmed, out var requestedAliases))
            {
                foreach (var alias in requestedAliases)
                {
                    if (string.IsNullOrWhiteSpace(alias)) continue;

                    var aliasNorm = NormalizeColor(alias);
                    var variantNorm = NormalizeColor(variantTrimmed);

                    // Exact alias match
                    if (string.Equals(aliasNorm, variantNorm, StringComparison.Ordinal))
                    {
                        detail = $"alias:{alias}";
                        return true;
                    }

                    // Alias contains variant or vice versa
                    if (aliasNorm.Contains(variantNorm, StringComparison.Ordinal) ||
                        variantNorm.Contains(aliasNorm, StringComparison.Ordinal))
                    {
                        detail = $"alias-contains:{alias}";
                        return true;
                    }
                }
            }

            // Reverse: check if variant color has aliases that match requested
            if (ColorAliasDictionary.Aliases.TryGetValue(variantTrimmed, out var variantAliases))
            {
                foreach (var alias in variantAliases)
                {
                    if (string.IsNullOrWhiteSpace(alias)) continue;

                    var aliasNorm = NormalizeColor(alias);
                    var requestedNorm = NormalizeColor(requestedTrimmed);

                    if (string.Equals(aliasNorm, requestedNorm, StringComparison.Ordinal))
                    {
                        detail = $"reverse-alias:{alias}";
                        return true;
                    }

                    if (aliasNorm.Contains(requestedNorm, StringComparison.Ordinal) ||
                        requestedNorm.Contains(aliasNorm, StringComparison.Ordinal))
                    {
                        detail = $"reverse-alias-contains:{alias}";
                        return true;
                    }
                }
            }

            // Try normalized key lookup (handles case variations)
            var requestedNormalized = NormalizeColor(requestedTrimmed);
            foreach (var kv in ColorAliasDictionary.Aliases)
            {
                var keyNorm = NormalizeColor(kv.Key);
                if (string.Equals(keyNorm, requestedNormalized, StringComparison.Ordinal))
                {
                    foreach (var alias in kv.Value)
                    {
                        if (string.IsNullOrWhiteSpace(alias)) continue;
                        var aliasNorm = NormalizeColor(alias);
                        var variantNorm = NormalizeColor(variantTrimmed);

                        if (string.Equals(aliasNorm, variantNorm, StringComparison.Ordinal) ||
                            aliasNorm.Contains(variantNorm, StringComparison.Ordinal) ||
                            variantNorm.Contains(aliasNorm, StringComparison.Ordinal))
                        {
                            detail = $"normalized-alias:{alias}";
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static bool TryContainsMatch(string requestedNorm, string variantNorm, out string detail)
        {
            detail = string.Empty;

            if (string.IsNullOrEmpty(requestedNorm) || string.IsNullOrEmpty(variantNorm))
            {
                return false;
            }

            // Don't match if either is too short (avoid false positives)
            if (requestedNorm.Length < 2 || variantNorm.Length < 2)
            {
                return false;
            }

            if (variantNorm.Contains(requestedNorm, StringComparison.Ordinal))
            {
                detail = $"variant-contains-requested";
                return true;
            }

            if (requestedNorm.Contains(variantNorm, StringComparison.Ordinal))
            {
                detail = $"requested-contains-variant";
                return true;
            }

            return false;
        }

        /// <summary>
        /// Compute token overlap score between two normalized color strings.
        /// Score = (2 * matching tokens) / (total tokens in both)
        /// </summary>
        private static double ComputeTokenOverlapScore(string requestedNorm, string variantNorm)
        {
            if (string.IsNullOrEmpty(requestedNorm) || string.IsNullOrEmpty(variantNorm))
            {
                return 0.0;
            }

            var requestedTokens = Tokenize(requestedNorm);
            var variantTokens = Tokenize(variantNorm);

            if (requestedTokens.Count == 0 || variantTokens.Count == 0)
            {
                return 0.0;
            }

            var matchingTokens = requestedTokens.Intersect(variantTokens, StringComparer.Ordinal).Count();
            var totalTokens = requestedTokens.Count + variantTokens.Count;

            // Sørensen–Dice coefficient
            return totalTokens > 0 ? (2.0 * matchingTokens) / totalTokens : 0.0;
        }

        private static HashSet<string> Tokenize(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return new HashSet<string>(StringComparer.Ordinal);
            }

            var tokens = input.Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries);
            return new HashSet<string>(tokens.Where(t => t.Length > 1), StringComparer.Ordinal);
        }

        /// <summary>
        /// Get status detail string for persistence (machine-readable).
        /// </summary>
        public static string GetStatusDetail(ColorMatchType matchType, string? detail)
        {
            return matchType switch
            {
                ColorMatchType.Canonical => "color-match:canonical",
                ColorMatchType.Alias => $"color-match:alias:{detail ?? "unknown"}",
                ColorMatchType.Contains => $"color-match:contains:{detail ?? "unknown"}",
                ColorMatchType.TokenOverlap => $"color-match:token-overlap:{detail ?? "unknown"}",
                ColorMatchType.Fallback => "color-match:fallback",
                _ => $"color-not-available:{detail ?? "no-match"}"
            };
        }
    }
}
