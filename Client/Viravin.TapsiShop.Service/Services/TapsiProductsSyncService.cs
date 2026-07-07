using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Sheets.v4.Data;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Viravin.TapsiShop.Service.Options;
using Viravin.TapsiShop.Service.Services.Interfaces;

namespace Viravin.TapsiShop.Service.Services
{
    public class TapsiProductsSyncService : ITapsiProductsSyncService
    {
        private readonly IRobotSheetClient _sheetClient;
        private readonly RobotSheetSyncOptions _sheetOptions;
        private readonly ILogger<TapsiProductsSyncService> _logger;
        private readonly double _scoreThresholdNormalized;
        private readonly double _scoreThresholdPercent;

        private static readonly Dictionary<string, string> CategoryKeywordMap = new(StringComparer.OrdinalIgnoreCase)
        {
            ["موبایل"] = "MOBILE",
            ["گوشی"] = "MOBILE",
            ["تلفن"] = "MOBILE",
            ["phone"] = "MOBILE",
            ["mobile"] = "MOBILE",
            ["هدفون"] = "HEADSET",
            ["هندزفری"] = "HEADSET",
            ["ایرپاد"] = "HEADSET",
            ["headphone"] = "HEADSET",
            ["earbud"] = "HEADSET",
            ["تبلت"] = "TABLET",
            ["tablet"] = "TABLET",
            ["لپتاپ"] = "LAPTOP",
            ["لپ تاپ"] = "LAPTOP",
            ["laptop"] = "LAPTOP"
        };

        private static readonly Dictionary<string, string> BrandKeywordMap = new(StringComparer.OrdinalIgnoreCase)
        {
            ["سامسونگ"] = "SAMSUNG",
            ["samsung"] = "SAMSUNG",
            ["شیائومی"] = "XIAOMI",
            ["xiaomi"] = "XIAOMI",
            ["اپل"] = "APPLE",
            ["apple"] = "APPLE",
            ["realme"] = "REALME",
            ["ریلمی"] = "REALME",
            ["poco"] = "POCO",
            ["پوکو"] = "POCO",
            ["هواوی"] = "HUAWEI",
            ["huawei"] = "HUAWEI",
            ["نوکیا"] = "NOKIA",
            ["nokia"] = "NOKIA",
            ["ویوو"] = "VIVO",
            ["vivo"] = "VIVO"
        };

        private static readonly Dictionary<string, string> ColorKeywordMap = new(StringComparer.OrdinalIgnoreCase)
        {
            ["مشکی"] = "BLACK",
            ["black"] = "BLACK",
            ["سفید"] = "WHITE",
            ["white"] = "WHITE",
            ["آبی"] = "BLUE",
            ["blue"] = "BLUE",
            ["قرمز"] = "RED",
            ["red"] = "RED",
            ["سبز"] = "GREEN",
            ["green"] = "GREEN",
            ["طلایی"] = "GOLD",
            ["gold"] = "GOLD",
            ["نقره ای"] = "SILVER",
            ["نقره‌ای"] = "SILVER",
            ["silver"] = "SILVER",
            ["صورتی"] = "PINK",
            ["pink"] = "PINK",
            ["بنفش"] = "PURPLE",
            ["purple"] = "PURPLE",
            ["طوسی"] = "GRAY",
            ["خاکستری"] = "GRAY",
            ["grey"] = "GRAY",
            ["gray"] = "GRAY"
        };

        private static readonly Dictionary<string, string> PartNumberKeywordMap = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ویتنام"] = "VN",
            ["vn"] = "VN",
            ["گلوبال"] = "GLOBAL",
            ["global"] = "GLOBAL",
            ["چین"] = "CHINA",
            ["china"] = "CHINA",
            ["dual-sim"] = "DUAL-SIM",
            ["دو سیم کارت"] = "DUAL-SIM"
        };

        private static readonly HashSet<string> ModelStopWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "مدل",
            "global",
            "گلوبال",
            "dual",
            "duo",
            "double",
            "two",
            "سیم",
            "کارت",
            "sim",
            "ram",
            "رم",
            "color",
            "رنگ",
            "گارانتی",
            "warranty",
            "month",
            "ماه",
            "edition",
            "pro",
            "plus"
        };

        private static readonly string[] WarrantyTypeKeywords =
        {
            "شرکتی",
            "گارانتی اصلی",
            "گارانتی",
            "official"
        };

        private static readonly Regex WarrantyMonthRegex = new(@"(?<months>\d{1,3})\s*(ماه|m)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public TapsiProductsSyncService(
            IRobotSheetClient sheetClient,
            IOptions<RobotSheetSyncOptions> sheetOptions,
            TapsiSyncSettings syncSettings,
            ILogger<TapsiProductsSyncService> logger)
        {
            _sheetClient = sheetClient ?? throw new ArgumentNullException(nameof(sheetClient));
            _sheetOptions = sheetOptions?.Value ?? throw new ArgumentNullException(nameof(sheetOptions));
            if (syncSettings == null)
            {
                throw new ArgumentNullException(nameof(syncSettings));
            }
            _scoreThresholdPercent = Math.Clamp(syncSettings.MinScoreForMatch, 0d, 100d);
            _scoreThresholdNormalized = _scoreThresholdPercent / 100d;
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task SyncProductsToRobotSheetAsync(CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Starting TapsiShop -> Robot Sheet sync using sheet data only.");

            var tapsiRows = await _sheetClient.GetRowsAsync(_sheetOptions.TapsiDataRange, cancellationToken);
            _logger.LogInformation("Fetched {RowCount} rows from Tapsi sheet range {Range}.", tapsiRows.Count, _sheetOptions.TapsiDataRange);

            var tapsiProducts = tapsiRows
                .Select(ToTapsiSheetProduct)
                .Where(p => p != null && !string.IsNullOrWhiteSpace(p!.ProductName))
                .Select(p => p!)
                .ToList();

            _logger.LogInformation("Loaded {Count} Tapsi products from sheet {SheetName}.", tapsiProducts.Count, _sheetOptions.TapsiSheetName);

            var normalizedProducts = tapsiProducts
                .Select(CreateNameCandidate)
                .Where(candidate => candidate != null)
                .Select(candidate => candidate!)
                .ToList();

            var byName = normalizedProducts
                .GroupBy(x => x.NormalizedName)
                .ToDictionary(g => g.Key, g => g.ToList());

            var robotRows = await _sheetClient.GetRowsAsync(_sheetOptions.DataRange, cancellationToken);
            _logger.LogInformation("Fetched {RowCount} rows from Robot sheet range {Range}.", robotRows.Count, _sheetOptions.DataRange);

            var valueRanges = new List<ValueRange>();
            var startRow = _sheetOptions.StartRowIndex > 0 ? _sheetOptions.StartRowIndex : 2;
            var nameIndex = Math.Max(_sheetOptions.NameColumnIndex, 1) - 1;
            var hsinIndex = Math.Max(_sheetOptions.HsinColumnIndex, 1) - 1;
            var tapsiIdIndex = Math.Max(_sheetOptions.TapsiIdColumnIndex, 1) - 1;
            var tapsiSkuIndex = Math.Max(_sheetOptions.TapsiSkuColumnIndex, 1) - 1;
            var threshold = Math.Clamp(_sheetOptions.MatchThreshold, 0d, 1d);
            var allowFuzzy = !string.Equals(_sheetOptions.MatchStrategy, "Exact", StringComparison.OrdinalIgnoreCase);
            var minScoreNormalized = _scoreThresholdNormalized;
            var scoreThresholdPercent = _scoreThresholdPercent;
            var usedHsinRows = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var usedSkuRows = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var rowsAlreadyPopulated = 0;
            var lowScoreSkipCount = 0;
            var duplicateSkipCount = 0;
            var structuredMismatchCount = 0;

            var unmatched = new List<(int RowNumber, string Name)>();
            var matchedCount = 0;

            for (var i = 0; i < robotRows.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var row = robotRows[i];
                var sheetRowNumber = startRow + i;

                var existingHsinValue = GetColumnValue(row, hsinIndex + 1);
                var existingSkuValue = GetColumnValue(row, tapsiSkuIndex + 1);
                var hasExistingIdentifier = false;

                if (!string.IsNullOrWhiteSpace(existingHsinValue))
                {
                    var trimmed = existingHsinValue!.Trim();
                    if (!usedHsinRows.ContainsKey(trimmed))
                    {
                        usedHsinRows[trimmed] = sheetRowNumber;
                    }

                    hasExistingIdentifier = true;
                }

                if (!string.IsNullOrWhiteSpace(existingSkuValue))
                {
                    var trimmed = existingSkuValue!.Trim();
                    if (!usedSkuRows.ContainsKey(trimmed))
                    {
                        usedSkuRows[trimmed] = sheetRowNumber;
                    }

                    hasExistingIdentifier = true;
                }

                if (hasExistingIdentifier)
                {
                    rowsAlreadyPopulated++;
                    continue;
                }

                if (row.Count <= nameIndex)
                {
                    continue;
                }

                var nameRaw = row[nameIndex]?.ToString();
                if (string.IsNullOrWhiteSpace(nameRaw))
                {
                    continue;
                }

                var normalizedName = NormalizeName(nameRaw);
                if (string.IsNullOrEmpty(normalizedName))
                {
                    continue;
                }

                if (!TryFindProduct(normalizedName, normalizedProducts, byName, allowFuzzy, threshold, out var candidate, out var score))
                {
                    unmatched.Add((sheetRowNumber, nameRaw));
                    continue;
                }

                var scorePercent = score * 100d;
                if (score <= minScoreNormalized)
                {
                    lowScoreSkipCount++;
                    _logger.LogDebug(
                        "Skipped filling HSIN/SKU for row {RowIndex} ({SheetName}) because similarity score {ScorePercent:0.00}% is not above the threshold {ThresholdPercent:0.00}%.",
                        sheetRowNumber,
                        nameRaw,
                        scorePercent,
                        scoreThresholdPercent);
                    continue;
                }

                var robotFeatures = BuildRobotFeatures(row, normalizedName, nameRaw);
                var structuredReason = GetStructuredMismatchReason(robotFeatures, candidate.Features);
                if (structuredReason != null)
                {
                    structuredMismatchCount++;
                    _logger.LogInformation(
                        "Skipped row {RowIndex} ({SheetName}) despite similarity score {ScorePercent:0.00}% because structured fields differ: {Reason}. RobotName=\"{RobotName}\", Candidate=\"{CandidateName}\"",
                        sheetRowNumber,
                        nameRaw,
                        scorePercent,
                        structuredReason,
                        nameRaw,
                        candidate.Product.ProductName ?? candidate.Product.CurrentSku ?? string.Empty);
                    continue;
                }

                var product = candidate.Product;
                var candidateSkuValue = !string.IsNullOrWhiteSpace(product.NewSku) ? product.NewSku! : product.CurrentSku;
                var normalizedHsin = product.Hsin?.Trim();
                var normalizedSku = candidateSkuValue?.Trim();

                if (string.IsNullOrWhiteSpace(normalizedHsin) || string.IsNullOrWhiteSpace(normalizedSku))
                {
                    _logger.LogWarning(
                        "Matched row {RowIndex} ({SheetName}) but the candidate HSIN/SKU pair is incomplete (HSIN={Hsin}, SKU={Sku}); skipping update.",
                        sheetRowNumber,
                        nameRaw,
                        normalizedHsin ?? string.Empty,
                        normalizedSku ?? string.Empty);
                    continue;
                }

                var hasHsinConflict = usedHsinRows.TryGetValue(normalizedHsin, out var conflictingHsinRow);
                var hasSkuConflict = usedSkuRows.TryGetValue(normalizedSku, out var conflictingSkuRow);
                if (hasHsinConflict || hasSkuConflict)
                {
                    duplicateSkipCount++;
                    var conflictDetails = new List<string>();
                    if (hasHsinConflict)
                    {
                        conflictDetails.Add($"HSIN {normalizedHsin} (row {conflictingHsinRow})");
                    }

                    if (hasSkuConflict)
                    {
                        conflictDetails.Add($"SKU {normalizedSku} (row {conflictingSkuRow})");
                    }

                    _logger.LogInformation(
                        "Skipped row {RowIndex} ({SheetName}) because the HSIN/SKU pair is already used: {Conflicts}.",
                        sheetRowNumber,
                        nameRaw,
                        string.Join(" & ", conflictDetails));
                    continue;
                }

                EnsureSize(row, tapsiSkuIndex + 1);
                row[hsinIndex] = normalizedHsin;
                row[tapsiIdIndex] = product.ProductId ?? string.Empty;
                row[tapsiSkuIndex] = normalizedSku;

                usedHsinRows[normalizedHsin] = sheetRowNumber;
                usedSkuRows[normalizedSku] = sheetRowNumber;

                var range = $"{_sheetOptions.SheetName}!{GetColumnLetter(hsinIndex + 1)}{sheetRowNumber}:{GetColumnLetter(tapsiSkuIndex + 1)}{sheetRowNumber}";
                valueRanges.Add(new ValueRange
                {
                    Range = range,
                    Values = new List<IList<object>> { new List<object> { normalizedHsin, product.ProductId ?? string.Empty, normalizedSku } }
                });

                matchedCount++;
                _logger.LogInformation(
                    "Matched row {RowIndex}: \"{SheetName}\" -> \"{ProductName}\" (HSIN={Hsin}, Id={Id}, Sku={Sku}, score {ScorePercent:0.00}%)",
                    sheetRowNumber,
                    nameRaw,
                    product.ProductName ?? normalizedSku ?? product.ProductId ?? string.Empty,
                    normalizedHsin,
                    product.ProductId ?? string.Empty,
                    normalizedSku,
                    scorePercent);
            }

            void LogSummary()
            {
                _logger.LogInformation(
                    "Sync completed. Processed {RobotRows} rows ({RowsWithExisting} already had HSIN/SKU), matched {Matched} rows, updated {Updated} rows, skipped {LowScore} rows (score <= {ThresholdPercent:0.00}%), skipped {StructuredMismatch} rows due to structured field mismatch, skipped {DuplicateRows} rows because HSIN/SKU were already assigned.",
                    robotRows.Count,
                    rowsAlreadyPopulated,
                    matchedCount,
                    valueRanges.Count,
                    lowScoreSkipCount,
                    scoreThresholdPercent,
                    structuredMismatchCount,
                    duplicateSkipCount);
            }

            if (valueRanges.Count == 0)
            {
                LogSummary();
                _logger.LogInformation("No matching rows found; nothing to update.");
                if (unmatched.Count > 0)
                {
                    LogUnmatchedSample(unmatched);
                }

                return;
            }

            await _sheetClient.UpdateCellsAsync(_sheetOptions.SpreadsheetId, valueRanges, "RAW", cancellationToken);

            LogSummary();

            if (unmatched.Count > 0)
            {
                LogUnmatchedSample(unmatched);
            }
        }

        private TapsiSheetProduct? ToTapsiSheetProduct(IList<object> row)
        {
            var hsin = GetColumnValue(row, _sheetOptions.TapsiHsinColumnIndex);
            var currentSku = GetColumnValue(row, _sheetOptions.TapsiCurrentSkuColumnIndex);
            var newSku = GetColumnValue(row, _sheetOptions.TapsiNewSkuColumnIndex);
            var productId = GetColumnValue(row, _sheetOptions.TapsiProductIdColumnIndex);
            var productName = GetColumnValue(row, _sheetOptions.TapsiNameColumnIndex);

            if (string.IsNullOrWhiteSpace(productName))
            {
                return null;
            }

            return new TapsiSheetProduct
            {
                Hsin = hsin,
                CurrentSku = currentSku,
                NewSku = newSku,
                ProductId = productId,
                ProductName = productName
            };
        }

        private static string? GetColumnValue(IList<object> row, int columnIndex1Based)
        {
            if (columnIndex1Based <= 0)
            {
                return null;
            }

            var index = columnIndex1Based - 1;
            if (row.Count <= index)
            {
                return null;
            }

            return row[index]?.ToString();
        }

        private static bool TryFindProduct(
            string normalizedName,
            IReadOnlyList<NameCandidate> candidates,
            IReadOnlyDictionary<string, List<NameCandidate>> byName,
            bool allowFuzzy,
            double threshold,
            out NameCandidate candidate,
            out double score)
        {
            if (byName.TryGetValue(normalizedName, out var exactMatches) && exactMatches.Count > 0)
            {
                candidate = exactMatches[0];
                score = 1d;
                return true;
            }

            if (!allowFuzzy)
            {
                candidate = null!;
                score = 0d;
                return false;
            }

            var sheetTokens = TokenizeNormalizedName(normalizedName);
            if (sheetTokens.Count == 0)
            {
                candidate = null!;
                score = 0d;
                return false;
            }

            NameCandidate? bestCandidate = null;
            double bestScore = 0d;

            foreach (var current in candidates)
            {
                var similarity = JaccardSimilarity(sheetTokens, current.Tokens);
                if (similarity > bestScore)
                {
                    bestScore = similarity;
                    bestCandidate = current;
                }
            }

            if (bestCandidate != null && bestScore >= threshold)
            {
                candidate = bestCandidate;
                score = bestScore;
                return true;
            }

            candidate = null!;
            score = bestScore;
            return false;
        }

        private static string NormalizeName(string s)
        {
            if (string.IsNullOrWhiteSpace(s))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(s.Length);
            var previousWasSpace = false;

            foreach (var ch in s.Trim())
            {
                var normalizedChar = ConvertDigit(ch);
                var category = CharUnicodeInfo.GetUnicodeCategory(normalizedChar);

                if (category == UnicodeCategory.Format)
                {
                    continue;
                }

                if (char.IsPunctuation(normalizedChar))
                {
                    continue;
                }

                if (char.IsWhiteSpace(normalizedChar))
                {
                    if (previousWasSpace)
                    {
                        continue;
                    }

                    builder.Append(' ');
                    previousWasSpace = true;
                    continue;
                }

                builder.Append(char.ToLowerInvariant(normalizedChar));
                previousWasSpace = false;
            }

            return builder.ToString().Trim();
        }

        private static char ConvertDigit(char ch)
        {
            if (ch >= '\u06F0' && ch <= '\u06F9')
            {
                return (char)('0' + (ch - '\u06F0'));
            }

            if (ch >= '\u0660' && ch <= '\u0669')
            {
                return (char)('0' + (ch - '\u0660'));
            }

            return ch;
        }

        private static HashSet<string> TokenizeNormalizedName(string normalizedName)
        {
            var tokens = normalizedName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return new HashSet<string>(tokens, StringComparer.Ordinal);
        }

        private static double JaccardSimilarity(ISet<string> a, ISet<string> b)
        {
            if (a.Count == 0 || b.Count == 0)
            {
                return 0d;
            }

            var intersection = 0;
            foreach (var token in a)
            {
                if (b.Contains(token))
                {
                    intersection++;
                }
            }

            var union = a.Count + b.Count - intersection;
            return union == 0 ? 0d : (double)intersection / union;
        }

        private void LogUnmatchedSample(IReadOnlyList<(int RowNumber, string Name)> unmatched)
        {
            const int sampleSize = 20;
            var sample = unmatched.Take(sampleSize).Select(u => $"Row {u.RowNumber}: \"{u.Name}\"").ToList();
            _logger.LogInformation(
                "Unmatched rows: showing {SampleCount} of {Total}. {Sample}",
                sample.Count,
                unmatched.Count,
                string.Join("; ", sample));
        }

        private static void EnsureSize(IList<object> row, int size)
        {
            while (row.Count < size)
            {
                row.Add(string.Empty);
            }
        }

        private static string GetColumnLetter(int columnNumber)
        {
            var dividend = columnNumber;
            var columnName = string.Empty;
            while (dividend > 0)
            {
                var modulo = (dividend - 1) % 26;
                columnName = Convert.ToChar('A' + modulo) + columnName;
                dividend = (dividend - modulo) / 26;
            }
            return columnName;
        }

        private NameCandidate? CreateNameCandidate(TapsiSheetProduct product)
        {
            var normalized = NormalizeName(product.ProductName ?? string.Empty);
            if (string.IsNullOrEmpty(normalized))
            {
                return null;
            }

            var tokens = TokenizeNormalizedName(normalized);
            var features = BuildFeaturesFromName(product.ProductName, normalized);
            return new NameCandidate(product, normalized, tokens, features);
        }

        private NormalizedProductFeatures BuildFeaturesFromName(string? rawName, string normalizedName)
        {
            var normalizedText = string.IsNullOrEmpty(normalizedName)
                ? NormalizeName(rawName ?? string.Empty)
                : normalizedName;
            var brand = ExtractBrandFromText(rawName) ?? ExtractBrandFromText(normalizedText);
            var category = ExtractCategoryFromText(rawName) ?? ExtractCategoryFromText(normalizedText);
            var color = ExtractColorFromText(rawName) ?? ExtractColorFromText(normalizedText);
            var warranty = ExtractWarrantyFromText(rawName);
            var partNumber = ExtractPartNumberFromText(rawName) ?? ExtractPartNumberFromText(normalizedText);
            var model = ExtractModel(normalizedText, brand);

            return new NormalizedProductFeatures
            {
                Category = NormalizeFeatureValue(category),
                Brand = NormalizeFeatureValue(brand),
                Model = NormalizeFeatureValue(model),
                Color = NormalizeFeatureValue(color),
                Warranty = NormalizeFeatureValue(warranty),
                PartNumber = NormalizeFeatureValue(partNumber)
            };
        }

        private NormalizedProductFeatures BuildRobotFeatures(IList<object> row, string normalizedName, string? nameRaw)
        {
            var heuristics = BuildFeaturesFromName(nameRaw, normalizedName);
            var categoryOverride = ExtractCategoryFromText(GetColumnValue(row, _sheetOptions.CategoryColumnIndex));
            var brandOverride = ExtractBrandFromText(GetColumnValue(row, _sheetOptions.BrandColumnIndex));
            var colorOverride = ExtractColorFromText(GetColumnValue(row, _sheetOptions.ColorColumnIndex));
            var warrantyOverride = ExtractWarrantyFromText(GetColumnValue(row, _sheetOptions.WarrantyColumnIndex));
            var partNumberOverride = ExtractPartNumberFromText(GetColumnValue(row, _sheetOptions.PartNumberColumnIndex));

            return new NormalizedProductFeatures
            {
                Category = NormalizeFeatureValue(categoryOverride ?? heuristics.Category),
                Brand = NormalizeFeatureValue(brandOverride ?? heuristics.Brand),
                Model = heuristics.Model,
                Color = NormalizeFeatureValue(colorOverride ?? heuristics.Color),
                Warranty = NormalizeFeatureValue(warrantyOverride ?? heuristics.Warranty),
                PartNumber = NormalizeFeatureValue(partNumberOverride ?? heuristics.PartNumber)
            };
        }

        private static string? GetStructuredMismatchReason(NormalizedProductFeatures robot, NormalizedProductFeatures tapsi)
        {
            if (BothNonEmpty(robot.Category, tapsi.Category) && !string.Equals(robot.Category, tapsi.Category, StringComparison.OrdinalIgnoreCase))
            {
                return $"category mismatch (robot={robot.Category}, tapsi={tapsi.Category})";
            }

            if (BothNonEmpty(robot.Brand, tapsi.Brand) && !string.Equals(robot.Brand, tapsi.Brand, StringComparison.OrdinalIgnoreCase))
            {
                return $"brand mismatch (robot={robot.Brand}, tapsi={tapsi.Brand})";
            }

            if (BothNonEmpty(robot.Model, tapsi.Model) && !string.Equals(robot.Model, tapsi.Model, StringComparison.OrdinalIgnoreCase))
            {
                return $"model mismatch (robot={robot.Model}, tapsi={tapsi.Model})";
            }

            if (BothNonEmpty(robot.Color, tapsi.Color) && !string.Equals(robot.Color, tapsi.Color, StringComparison.OrdinalIgnoreCase))
            {
                return $"color mismatch (robot={robot.Color}, tapsi={tapsi.Color})";
            }

            if (BothNonEmpty(robot.Warranty, tapsi.Warranty) && !string.Equals(robot.Warranty, tapsi.Warranty, StringComparison.OrdinalIgnoreCase))
            {
                return $"warranty mismatch (robot={robot.Warranty}, tapsi={tapsi.Warranty})";
            }

            if ((IsMobileCategory(robot.Category) || IsMobileCategory(tapsi.Category)) &&
                BothNonEmpty(robot.PartNumber, tapsi.PartNumber) &&
                !string.Equals(robot.PartNumber, tapsi.PartNumber, StringComparison.OrdinalIgnoreCase))
            {
                return $"part number mismatch (robot={robot.PartNumber}, tapsi={tapsi.PartNumber})";
            }

            return null;
        }

        private static bool BothNonEmpty(string? a, string? b)
        {
            return !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b);
        }

        private static bool IsMobileCategory(string? category)
        {
            if (string.IsNullOrWhiteSpace(category))
            {
                return false;
            }

            return category.Contains("MOBILE", StringComparison.OrdinalIgnoreCase) ||
                   category.Contains("PHONE", StringComparison.OrdinalIgnoreCase);
        }

        private static string? ExtractCategoryFromText(string? rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText))
            {
                return null;
            }

            var normalized = NormalizeName(rawText);
            foreach (var kvp in CategoryKeywordMap)
            {
                if (normalized.Contains(kvp.Key, StringComparison.OrdinalIgnoreCase))
                {
                    return kvp.Value;
                }
            }

            return null;
        }

        private static string? ExtractBrandFromText(string? rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText))
            {
                return null;
            }

            var normalized = NormalizeName(rawText);
            foreach (var kvp in BrandKeywordMap)
            {
                if (normalized.Contains(kvp.Key, StringComparison.OrdinalIgnoreCase))
                {
                    return kvp.Value;
                }
            }

            return null;
        }

        private static string? ExtractColorFromText(string? rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText))
            {
                return null;
            }

            var normalized = NormalizeName(rawText);
            foreach (var kvp in ColorKeywordMap)
            {
                if (normalized.Contains(kvp.Key, StringComparison.OrdinalIgnoreCase))
                {
                    return kvp.Value;
                }
            }

            return null;
        }

        private static string? ExtractWarrantyFromText(string? rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText))
            {
                return null;
            }

            var normalized = NormalizeName(rawText);
            var match = WarrantyMonthRegex.Match(normalized);
            var months = match.Success ? match.Groups["months"].Value : null;
            string? type = null;
            foreach (var keyword in WarrantyTypeKeywords)
            {
                if (normalized.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                {
                    type = keyword;
                    break;
                }
            }

            var components = new List<string>();
            if (!string.IsNullOrWhiteSpace(months))
            {
                components.Add($"{months}M");
            }

            if (!string.IsNullOrWhiteSpace(type))
            {
                components.Add(type.ToUpperInvariant());
            }

            if (components.Count == 0 && !string.IsNullOrWhiteSpace(normalized))
            {
                components.Add(normalized);
            }

            return string.Join(":", components);
        }

        private static string? ExtractPartNumberFromText(string? rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText))
            {
                return null;
            }

            var normalized = NormalizeName(rawText);
            foreach (var kvp in PartNumberKeywordMap)
            {
                if (normalized.Contains(kvp.Key, StringComparison.OrdinalIgnoreCase))
                {
                    return kvp.Value;
                }
            }

            return null;
        }

        private static string? ExtractModel(string normalizedName, string? brand)
        {
            if (string.IsNullOrWhiteSpace(normalizedName))
            {
                return null;
            }

            var substring = normalizedName;
            if (!string.IsNullOrWhiteSpace(brand))
            {
                substring = Regex.Replace(substring, Regex.Escape(brand), string.Empty, RegexOptions.IgnoreCase).Trim();
            }

            foreach (var keyword in CategoryKeywordMap.Keys)
            {
                if (substring.StartsWith(keyword + " ", StringComparison.OrdinalIgnoreCase))
                {
                    substring = substring.Substring(keyword.Length).Trim();
                    break;
                }
            }

            var tokens = substring.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var builder = new List<string>();
            foreach (var token in tokens)
            {
                if (ModelStopWords.Contains(token) ||
                    token.Contains("گارانتی", StringComparison.OrdinalIgnoreCase) ||
                    token.Contains("ماه", StringComparison.OrdinalIgnoreCase))
                {
                    break;
                }

                builder.Add(token);
                if (builder.Count >= 3)
                {
                    break;
                }
            }

            var modelText = string.Join(" ", builder).Trim();
            return string.IsNullOrWhiteSpace(modelText) ? null : modelText;
        }

        private static string? NormalizeFeatureValue(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            return value.Trim().ToUpperInvariant();
        }

        private sealed class NormalizedProductFeatures
        {
            public string? Category { get; init; }

            public string? Brand { get; init; }

            public string? Model { get; init; }

            public string? Color { get; init; }

            public string? Warranty { get; init; }

            public string? PartNumber { get; init; }
        }

        private sealed class NameCandidate
        {
            public NameCandidate(TapsiSheetProduct product, string normalizedName, HashSet<string> tokens, NormalizedProductFeatures features)
            {
                Product = product;
                NormalizedName = normalizedName;
                Tokens = tokens;
                Features = features;
            }

            public TapsiSheetProduct Product { get; }

            public string NormalizedName { get; }

            public HashSet<string> Tokens { get; }

            public NormalizedProductFeatures Features { get; }
        }

        private sealed class TapsiSheetProduct
        {
            public string? Hsin { get; set; }

            public string? CurrentSku { get; set; }

            public string? NewSku { get; set; }

            public string? ProductId { get; set; }

            public string? ProductName { get; set; }
        }
    }
}
