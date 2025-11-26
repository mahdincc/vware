using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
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

        public TapsiProductsSyncService(
            IRobotSheetClient sheetClient,
            IOptions<RobotSheetSyncOptions> sheetOptions,
            ILogger<TapsiProductsSyncService> logger)
        {
            _sheetClient = sheetClient ?? throw new ArgumentNullException(nameof(sheetClient));
            _sheetOptions = sheetOptions?.Value ?? throw new ArgumentNullException(nameof(sheetOptions));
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
                .Select(p =>
                {
                    var normalized = NormalizeName(p.ProductName ?? string.Empty);
                    return new NameCandidate(p, normalized, TokenizeNormalizedName(normalized));
                })
                .Where(x => !string.IsNullOrEmpty(x.NormalizedName))
                .ToList();

            var byName = normalizedProducts
                .GroupBy(x => x.NormalizedName)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Product).ToList());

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

            var unmatched = new List<(int RowNumber, string Name)>();
            var matchedCount = 0;

            for (var i = 0; i < robotRows.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var row = robotRows[i];
                var sheetRowNumber = startRow + i;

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

                if (!TryFindProduct(normalizedName, normalizedProducts, byName, allowFuzzy, threshold, out var product, out var score))
                {
                    unmatched.Add((sheetRowNumber, nameRaw));
                    continue;
                }

                EnsureSize(row, tapsiSkuIndex + 1);
                var sku = !string.IsNullOrWhiteSpace(product.NewSku) ? product.NewSku : product.CurrentSku;
                row[hsinIndex] = product.Hsin ?? string.Empty;
                row[tapsiIdIndex] = product.ProductId ?? string.Empty;
                row[tapsiSkuIndex] = sku ?? string.Empty;

                var range = $"{_sheetOptions.SheetName}!{GetColumnLetter(hsinIndex + 1)}{sheetRowNumber}:{GetColumnLetter(tapsiSkuIndex + 1)}{sheetRowNumber}";
                valueRanges.Add(new ValueRange
                {
                    Range = range,
                    Values = new List<IList<object>> { new List<object> { product.Hsin ?? string.Empty, product.ProductId ?? string.Empty, sku ?? string.Empty } }
                });

                matchedCount++;
                _logger.LogInformation(
                    "Matched row {RowIndex}: \"{SheetName}\" -> \"{ProductName}\" (HSIN={Hsin}, Id={Id}, Sku={Sku}, score {Score:0.00})",
                    sheetRowNumber,
                    nameRaw,
                    product.ProductName ?? sku ?? product.ProductId ?? string.Empty,
                    product.Hsin ?? string.Empty,
                    product.ProductId ?? string.Empty,
                    sku ?? string.Empty,
                    score);
            }

            if (valueRanges.Count == 0)
            {
                _logger.LogInformation("No matching rows found; nothing to update.");
                if (unmatched.Count > 0)
                {
                    LogUnmatchedSample(unmatched);
                }

                return;
            }

            await _sheetClient.UpdateCellsAsync(_sheetOptions.SpreadsheetId, valueRanges, "RAW", cancellationToken);
            _logger.LogInformation(
                "Sync completed. Processed {RobotRows} rows, matched {Matched} rows, updated {Updated} rows.",
                robotRows.Count,
                matchedCount,
                valueRanges.Count);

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
            IReadOnlyDictionary<string, List<TapsiSheetProduct>> byName,
            bool allowFuzzy,
            double threshold,
            out TapsiSheetProduct product,
            out double score)
        {
            if (byName.TryGetValue(normalizedName, out var exactMatches) && exactMatches.Count > 0)
            {
                product = exactMatches[0];
                score = 1d;
                return true;
            }

            if (!allowFuzzy)
            {
                product = null!;
                score = 0d;
                return false;
            }

            var sheetTokens = TokenizeNormalizedName(normalizedName);
            if (sheetTokens.Count == 0)
            {
                product = null!;
                score = 0d;
                return false;
            }

            TapsiSheetProduct? bestProduct = null;
            double bestScore = 0d;

            foreach (var candidate in candidates)
            {
                var similarity = JaccardSimilarity(sheetTokens, candidate.Tokens);
                if (similarity > bestScore)
                {
                    bestScore = similarity;
                    bestProduct = candidate.Product;
                }
            }

            if (bestProduct != null && bestScore >= threshold)
            {
                product = bestProduct;
                score = bestScore;
                return true;
            }

            product = null!;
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

        private sealed class NameCandidate
        {
            public NameCandidate(TapsiSheetProduct product, string normalizedName, HashSet<string> tokens)
            {
                Product = product;
                NormalizedName = normalizedName;
                Tokens = tokens;
            }

            public TapsiSheetProduct Product { get; }

            public string NormalizedName { get; }

            public HashSet<string> Tokens { get; }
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
