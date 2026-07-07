using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace VWare.Crawler.Service.Core.AI.Indexing
{
    /// <summary>
    /// Fills supplier links using the pre-built feature index for fast matching.
    /// </summary>
    public class IndexedLinkFiller
    {
        private readonly ILogger<IndexedLinkFiller> _logger;

        public IndexedLinkFiller(ILogger<IndexedLinkFiller> logger)
        {
            _logger = logger;
        }

        public async Task<IndexedFillResult> FillLinksAsync(
            string resultCsvPath,
            SupplierProductIndexCollection index,
            string supplierColumn,
            double minConfidence = 7.0)
        {
            var result = new IndexedFillResult { Shop = index.Shop };

            // Read CSV
            if (!File.Exists(resultCsvPath))
            {
                result.Error = $"CSV file not found: {resultCsvPath}";
                return result;
            }

            var lines = await File.ReadAllLinesAsync(resultCsvPath, Encoding.UTF8);
            if (lines.Length < 2)
            {
                result.Error = "CSV file is empty or has only header";
                return result;
            }

            // Parse header to find column indices
            var header = ParseCsvLine(lines[0]);
            var columnMap = header
                .Select((name, idx) => new { name, idx })
                .ToDictionary(x => x.name, x => x.idx, StringComparer.OrdinalIgnoreCase);

            // Find required columns
            if (!TryFindColumn(columnMap, new[] { "8-Snappshop Name", "SnappshopName", "ProductName", "Title" }, out var nameColumn))
            {
                result.Error = "Could not find product name column";
                return result;
            }

            if (!TryFindColumn(columnMap, new[] { "4-Brand", "Brand" }, out var brandColumn))
            {
                result.Error = "Could not find brand column";
                return result;
            }

            if (!TryFindColumn(columnMap, new[] { "3-Category", "Category" }, out var categoryColumn))
            {
                result.Error = "Could not find category column";
                return result;
            }

            // Find supplier link column
            var supplierLinkColumn = FindSupplierColumn(columnMap, supplierColumn);
            if (supplierLinkColumn < 0)
            {
                result.Error = $"Could not find supplier column for: {supplierColumn}";
                return result;
            }

            // Find supplier color column (usually next to link column)
            var supplierColorColumn = FindSupplierColorColumn(columnMap, supplierColumn, supplierLinkColumn);

            _logger.LogInformation("Processing CSV with {Rows} rows", lines.Length - 1);
            _logger.LogInformation("Name column: {Col}, Brand: {Brand}, Category: {Cat}, Supplier Link: {Link}, Supplier Color: {Color}",
                nameColumn, brandColumn, categoryColumn, supplierLinkColumn, supplierColorColumn);

            // Build index lookup
            index.BuildIndexes();

            // Process each row
            var outputLines = new List<string> { lines[0] }; // Keep header

            for (var i = 1; i < lines.Length; i++)
            {
                var fields = ParseCsvLine(lines[i]);
                result.RowsProcessed++;

                // Ensure we have enough fields
                while (fields.Count <= Math.Max(supplierLinkColumn, supplierColorColumn >= 0 ? supplierColorColumn : 0))
                {
                    fields.Add("");
                }

                var productName = fields[nameColumn];
                var brand = brandColumn < fields.Count ? fields[brandColumn] : null;
                var category = categoryColumn < fields.Count ? fields[categoryColumn] : null;
                var existingLink = fields[supplierLinkColumn];

                // Skip if already has a link
                if (!string.IsNullOrWhiteSpace(existingLink) && existingLink.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                {
                    result.SkippedExisting++;
                    outputLines.Add(lines[i]);
                    continue;
                }

                // Find match in index
                var match = FindBestMatch(productName, category, brand, index, minConfidence);

                if (match != null)
                {
                    fields[supplierLinkColumn] = match.Url;

                    // Mark as bot-filled
                    if (supplierColorColumn >= 0)
                    {
                        fields[supplierColorColumn] = "byBot";
                    }

                    result.LinksFilled++;
                    result.Matches.Add(new IndexedMatchInfo
                    {
                        RowIndex = i,
                        ProductName = productName,
                        MatchedUrl = match.Url,
                        MatchedTitle = match.Title,
                        Score = match.Score,
                        MatchReason = match.Reason
                    });

                    _logger.LogDebug("Row {Row}: Matched '{Product}' -> '{Url}' (score: {Score:F1})",
                        i, productName, match.Url, match.Score);
                }
                else
                {
                    result.NoMatchFound++;
                }

                outputLines.Add(ToCsvLine(fields));
            }

            // Save updated CSV
            var outputPath = resultCsvPath.Replace(".csv", $"_indexed_{index.Shop}.csv");
            await File.WriteAllLinesAsync(outputPath, outputLines, Encoding.UTF8);
            result.OutputPath = outputPath;

            _logger.LogInformation("=== Indexed Link Filler Complete ===");
            _logger.LogInformation("Shop: {Shop}", index.Shop);
            _logger.LogInformation("Rows Processed: {Count}", result.RowsProcessed);
            _logger.LogInformation("Links Filled: {Count}", result.LinksFilled);
            _logger.LogInformation("Skipped (existing): {Count}", result.SkippedExisting);
            _logger.LogInformation("No Match Found: {Count}", result.NoMatchFound);
            _logger.LogInformation("Output: {Path}", outputPath);

            return result;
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

        private IndexedMatch? FindBestMatch(
            string productName,
            string? category,
            string? brand,
            SupplierProductIndexCollection index,
            double minConfidence)
        {
            // Extract features from product name
            var sourceFeatures = ProductFeatureExtractor.ExtractFromTitle(productName);

            // Use extracted brand if not provided
            brand ??= sourceFeatures.Brand;
            category ??= sourceFeatures.Category ?? "Mobile";

            // Use category-aware confidence threshold
            var effectiveMinConfidence = GetMinConfidenceForCategory(category);
            if (effectiveMinConfidence == 7.0)
            {
                // Not an accessory category, use CLI-provided threshold
                effectiveMinConfidence = minConfidence;
            }

            // Find candidates with same category + brand
            var candidates = index.FindByBrandCategory(category, brand);
            if (candidates.Count == 0)
            {
                return null;
            }

            IndexedMatch? bestMatch = null;

            foreach (var candidate in candidates)
            {
                var score = CalculateMatchScore(sourceFeatures, candidate, productName);

                if (score >= effectiveMinConfidence && (bestMatch == null || score > bestMatch.Score))
                {
                    bestMatch = new IndexedMatch
                    {
                        Url = candidate.Url,
                        Title = candidate.Title,
                        Score = score,
                        Reason = $"brand:{brand}, model:{sourceFeatures.Model}"
                    };
                }
            }

            return bestMatch;
        }

        private double CalculateMatchScore(ProductFeatures source, SupplierProductIndex candidate, string sourceTitle)
        {
            double score = 5.0; // Base score for category + brand match
            var reasons = new List<string>();

            // Model match (most important)
            if (!string.IsNullOrEmpty(source.Model) && !string.IsNullOrEmpty(candidate.Model))
            {
                var sourceModel = NormalizeModel(source.Model);
                var candidateModel = NormalizeModel(candidate.Model);

                if (sourceModel.Equals(candidateModel, StringComparison.OrdinalIgnoreCase))
                {
                    score += 3.0;
                    reasons.Add("model:exact");
                }
                else if (sourceModel.Contains(candidateModel, StringComparison.OrdinalIgnoreCase) ||
                         candidateModel.Contains(sourceModel, StringComparison.OrdinalIgnoreCase))
                {
                    score += 2.0;
                    reasons.Add("model:partial");
                }
                else
                {
                    // Model mismatch - significant penalty
                    score -= 3.0;
                    reasons.Add("model:mismatch");
                }
            }
            else
            {
                // Try fuzzy title matching if no model extracted
                var sourceTitleNorm = NormalizeForComparison(sourceTitle);
                var candidateTitleNorm = NormalizeForComparison(candidate.Title);

                var commonTokens = CountCommonTokens(sourceTitleNorm, candidateTitleNorm);
                if (commonTokens >= 3)
                {
                    score += Math.Min(commonTokens * 0.5, 2.0);
                    reasons.Add($"title:tokens:{commonTokens}");
                }
            }

            // Storage match
            if (source.StorageGb.HasValue && candidate.StorageGb.HasValue)
            {
                if (source.StorageGb == candidate.StorageGb)
                {
                    score += 1.0;
                    reasons.Add("storage:match");
                }
                else
                {
                    score -= 1.0;
                    reasons.Add("storage:mismatch");
                }
            }

            // RAM match
            if (source.RamGb.HasValue && candidate.RamGb.HasValue)
            {
                if (source.RamGb == candidate.RamGb)
                {
                    score += 1.0;
                    reasons.Add("ram:match");
                }
                else
                {
                    score -= 0.5;
                    reasons.Add("ram:mismatch");
                }
            }

            // Variant match
            var sourceVariant = source.Variants.FirstOrDefault();
            if (!string.IsNullOrEmpty(sourceVariant) && !string.IsNullOrEmpty(candidate.Variant))
            {
                if (sourceVariant.Equals(candidate.Variant, StringComparison.OrdinalIgnoreCase))
                {
                    score += 0.5;
                    reasons.Add("variant:match");
                }
            }

            // Network match
            var sourceNetwork = source.Network?.ToString();
            if (!string.IsNullOrEmpty(sourceNetwork) && !string.IsNullOrEmpty(candidate.Network))
            {
                if (sourceNetwork.Equals(candidate.Network, StringComparison.OrdinalIgnoreCase))
                {
                    score += 0.5;
                    reasons.Add("network:match");
                }
            }

            return Math.Max(0, Math.Min(10, score));
        }

        private string NormalizeModel(string model)
        {
            // Remove common suffixes and normalize
            var normalized = model.ToLowerInvariant();
            normalized = Regex.Replace(normalized, @"\s+", " ");
            normalized = Regex.Replace(normalized, @"[^\w\d\s]", "");
            return normalized.Trim();
        }

        private string NormalizeForComparison(string text)
        {
            var normalized = text.ToLowerInvariant();
            // Convert Persian digits
            normalized = ConvertPersianDigits(normalized);
            // Remove common words
            normalized = Regex.Replace(normalized, @"\b(گوشی|موبایل|دو|سیم|کارت|گارانتی|ماهه|شرکتی|ماه|phone|mobile|dual|sim)\b", " ");
            normalized = Regex.Replace(normalized, @"\s+", " ");
            return normalized.Trim();
        }

        private int CountCommonTokens(string a, string b)
        {
            var tokensA = a.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var tokensB = b.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return tokensA.Intersect(tokensB, StringComparer.OrdinalIgnoreCase).Count();
        }

        private string ConvertPersianDigits(string text)
        {
            var persianDigits = "۰۱۲۳۴۵۶۷۸۹";
            var sb = new StringBuilder(text);
            for (var i = 0; i < persianDigits.Length; i++)
            {
                sb.Replace(persianDigits[i], (char)('0' + i));
            }
            return sb.ToString();
        }

        private bool TryFindColumn(Dictionary<string, int> columnMap, string[] possibleNames, out int columnIndex)
        {
            foreach (var name in possibleNames)
            {
                if (columnMap.TryGetValue(name, out columnIndex))
                {
                    return true;
                }
            }
            columnIndex = -1;
            return false;
        }

        private int FindSupplierColumn(Dictionary<string, int> columnMap, string supplier)
        {
            var patterns = new[]
            {
                $"{supplier} Link",
                $"{supplier}Link",
                $"{supplier} Links",
                $"{supplier}Links",
                supplier
            };

            foreach (var pattern in patterns)
            {
                foreach (var kvp in columnMap)
                {
                    if (kvp.Key.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                    {
                        return kvp.Value;
                    }
                }
            }

            return -1;
        }

        private int FindSupplierColorColumn(Dictionary<string, int> columnMap, string supplier, int linkColumn)
        {
            var patterns = new[]
            {
                $"{supplier} Color",
                $"{supplier}Color",
                $"{supplier} Supplier Color"
            };

            foreach (var pattern in patterns)
            {
                foreach (var kvp in columnMap)
                {
                    if (kvp.Key.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                    {
                        return kvp.Value;
                    }
                }
            }

            // Try column after link column
            if (linkColumn >= 0 && linkColumn + 1 < columnMap.Count)
            {
                return linkColumn + 1;
            }

            return -1;
        }

        private List<string> ParseCsvLine(string line)
        {
            var fields = new List<string>();
            var inQuotes = false;
            var field = new StringBuilder();

            for (var i = 0; i < line.Length; i++)
            {
                var c = line[i];

                if (c == '"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (c == ',' && !inQuotes)
                {
                    fields.Add(field.ToString());
                    field.Clear();
                }
                else
                {
                    field.Append(c);
                }
            }

            fields.Add(field.ToString());
            return fields;
        }

        private string ToCsvLine(List<string> fields)
        {
            return string.Join(",", fields.Select(f =>
            {
                if (f.Contains(',') || f.Contains('"') || f.Contains('\n'))
                {
                    return $"\"{f.Replace("\"", "\"\"")}\"";
                }
                return f;
            }));
        }
    }

    public class IndexedMatch
    {
        public string Url { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public double Score { get; set; }
        public string Reason { get; set; } = string.Empty;
    }

    public class IndexedMatchInfo
    {
        public int RowIndex { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string MatchedUrl { get; set; } = string.Empty;
        public string MatchedTitle { get; set; } = string.Empty;
        public double Score { get; set; }
        public string MatchReason { get; set; } = string.Empty;
    }

    public class IndexedFillResult
    {
        public string Shop { get; set; } = string.Empty;
        public string? OutputPath { get; set; }
        public string? Error { get; set; }
        public int RowsProcessed { get; set; }
        public int LinksFilled { get; set; }
        public int SkippedExisting { get; set; }
        public int NoMatchFound { get; set; }
        public List<IndexedMatchInfo> Matches { get; set; } = new();
    }
}
