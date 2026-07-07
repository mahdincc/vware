using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Domains.Enums;
using Domains.Models.Calculator;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Sources
{
    public sealed class GoogleSheetRobotDataModelReader
    {
        private static readonly Dictionary<string, Shop> ShopLookup =
            Enum.GetValues<Shop>()
                .ToDictionary(
                    shop => NormalizeSupplierKey(shop.ToString()),
                    shop => shop,
                    StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, Shop> SupplierAliases =
            new(StringComparer.OrdinalIgnoreCase)
            {
                { NormalizeSupplierKey("140 Mobile"), Shop.Mobile140 },
                { NormalizeSupplierKey("19kala"), Shop.NineteenKala },
                { NormalizeSupplierKey("19kala.com"), Shop.NineteenKala },
                { NormalizeSupplierKey("zitro"), Shop.Zitro },
                { NormalizeSupplierKey("zitro.ir"), Shop.Zitro }
            };

        private static readonly HashSet<Shop> NonSupplierShops = new()
        {
            Shop.SnappShop,
            Shop.TapsiShop,
            Shop.OfflinePurchased,
            Shop.OfflineInput1,
            Shop.OfflineInput2
        };

        private static readonly string[] LinkTokens =
        {
            "links",
            "link",
            "url",
            "لینکها",
            "لينکها",
            "لینک",
            "لينک"
        };

        private static readonly string[] ColorTokens =
        {
            "color",
            "colour",
            "coler"
        };

        private static readonly string[] PartNumberTokens =
        {
            "partnumber",
            "partnr",
            "partno"
        };

        private static readonly string[] StatusTokens =
        {
            "status"
        };

        private readonly GoogleSheetClient _googleSheet;
        private readonly ILogger<GoogleSheetRobotDataModelReader> _logger;

        public GoogleSheetRobotDataModelReader(
            GoogleSheetClient googleSheet,
            ILogger<GoogleSheetRobotDataModelReader> logger)
        {
            _googleSheet = googleSheet;
            _logger = logger;
        }

        public async Task<RobotDataModel?> ReadAsync(SettingsModel settings, CancellationToken cancellationToken)
        {
            var rawData = await LoadValuesAsync(settings, cancellationToken);
            if (rawData == null || rawData.Count == 0)
            {
                _logger.LogWarning("Robot sheet reader: no rows returned from source.");
                return null;
            }

            var headerRow = NormalizeRow(rawData[0]);
            var schema = BuildSchema(headerRow);

            var rows = new List<RobotDataModelRow>();
            for (var i = 1; i < rawData.Count; i++)
            {
                var rowValues = NormalizeRow(rawData[i], headerRow.Count);
                var sheetRowNumber = settings.GoogleSheet.StartIndex + i;
                rows.Add(new RobotDataModelRow(schema, rowValues, sheetRowNumber));
            }

            _logger.LogInformation(
                "Robot sheet reader parsed {RowCount} rows ({EligibleCount} eligible). Supplier columns discovered: {SupplierCount}",
                rows.Count,
                rows.Count(row => row.IsEligible),
                schema.SupplierColumns.Count);

            return new RobotDataModel(schema, rows);
        }

        private async Task<List<List<object>>?> LoadValuesAsync(SettingsModel settings, CancellationToken cancellationToken)
        {
            List<List<object>>? dataList = null;
            var csvConfigured = settings.GoogleSheet.UseCsv && !string.IsNullOrWhiteSpace(settings.GoogleSheet.CsvPath);

            if (csvConfigured && !File.Exists(settings.GoogleSheet.CsvPath))
            {
                _logger.LogWarning(
                    "CSV source configured but file not found at {Path}. Falling back to Google Sheet.",
                    settings.GoogleSheet.CsvPath);
                csvConfigured = false;
            }

            if (csvConfigured)
            {
                dataList = LoadValuesFromCsv(settings.GoogleSheet.CsvPath!);
            }
            else
            {
                dataList = await _googleSheet.GetSheetDataAsync(
                    settings.GoogleSheet.Name,
                    settings.GoogleSheet.ColumnRange,
                    settings.GoogleSheet.SpreadId);

                if ((dataList == null || dataList.Count == 0) &&
                    csvConfigured == false &&
                    !string.IsNullOrWhiteSpace(settings.GoogleSheet.CsvPath) &&
                    File.Exists(settings.GoogleSheet.CsvPath))
                {
                    _logger.LogWarning(
                        "Google Sheet returned no data; using CSV fallback at {Path}.",
                        settings.GoogleSheet.CsvPath);
                    dataList = LoadValuesFromCsv(settings.GoogleSheet.CsvPath!);
                }
            }

            return dataList;
        }

        private RobotDataModelSchema BuildSchema(IReadOnlyList<string?> headerRow)
        {
            var columns = new List<RobotSheetColumn>(headerRow.Count);
            RobotSheetColumn? snappShopStatus = null;
            RobotSheetColumn? tapsiShopStatus = null;
            RobotSheetColumn? snappShopId = null;
            RobotSheetColumn? snappShopLink = null;
            RobotSheetColumn? snappShopColor = null;
            RobotSheetColumn? snappShopGuarantee = null;
            RobotSheetColumn? snappShopName = null;
            RobotSheetColumn? tapsiShopHsin = null;
            RobotSheetColumn? tapsiShopId = null;
            RobotSheetColumn? tapsiShopSku = null;
            RobotSheetColumn? purchasedPrice = null;
            RobotSheetColumn? offlineInput1 = null;
            RobotSheetColumn? offlineInput2 = null;
            RobotSheetColumn? chargerPrice = null;

            var supplierAccumulators = new Dictionary<string, SupplierAccumulator>(StringComparer.OrdinalIgnoreCase);
            var linkHeaderCount = 0;
            var unknownSuppliers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (var i = 0; i < headerRow.Count; i++)
            {
                var header = headerRow[i] ?? string.Empty;
                if (string.IsNullOrWhiteSpace(header))
                {
                    continue;
                }

                var normalized = NormalizeHeader(header);
                var column = new RobotSheetColumn(i, header.Trim(), normalized);
                columns.Add(column);

                if (IsSnappShopStatusColumn(normalized, header))
                {
                    snappShopStatus ??= column;
                    continue;
                }

                if (IsTapsiShopStatusColumn(normalized))
                {
                    tapsiShopStatus ??= column;
                    continue;
                }

                if (IsSnappShopIdColumn(normalized))
                {
                    snappShopId ??= column;
                    continue;
                }

                if (IsSnappShopLinkColumn(normalized, header))
                {
                    snappShopLink ??= column;
                    continue;
                }

                if (IsSnappShopColorColumn(normalized, header))
                {
                    snappShopColor ??= column;
                    continue;
                }

                if (IsSnappShopGuaranteeColumn(normalized, header))
                {
                    snappShopGuarantee ??= column;
                    continue;
                }

                if (IsSnappShopNameColumn(normalized))
                {
                    snappShopName ??= column;
                    continue;
                }

                if (IsTapsiHsinColumn(normalized))
                {
                    tapsiShopHsin ??= column;
                    continue;
                }

                if (IsTapsiIdColumn(normalized))
                {
                    tapsiShopId ??= column;
                    continue;
                }

                if (IsTapsiSkuColumn(normalized))
                {
                    tapsiShopSku ??= column;
                    continue;
                }

                if (IsPurchasedPriceColumn(normalized, header))
                {
                    purchasedPrice ??= column;
                    continue;
                }

                if (IsOfflineInput1Column(normalized))
                {
                    offlineInput1 ??= column;
                    continue;
                }

                if (IsOfflineInput2Column(normalized))
                {
                    offlineInput2 ??= column;
                    continue;
                }

                if (IsChargerColumn(normalized, header))
                {
                    chargerPrice ??= column;
                    continue;
                }

                if (TryParseSupplierLinkHeader(header, out var linkHeader))
                {
                    linkHeaderCount++;

                    if (!TryResolveShop(linkHeader.SupplierName, out var mappedShop))
                    {
                        if (!string.IsNullOrWhiteSpace(linkHeader.SupplierName))
                        {
                            unknownSuppliers.Add(linkHeader.SupplierName);
                        }

                        continue;
                    }

                    if (NonSupplierShops.Contains(mappedShop))
                    {
                        continue;
                    }

                    var supplierKey = NormalizeSupplierKey(linkHeader.SupplierName);
                    if (string.IsNullOrWhiteSpace(supplierKey))
                    {
                        continue;
                    }

                    var accumulator = supplierAccumulators.GetValueOrDefault(supplierKey);
                    if (accumulator == null)
                    {
                        accumulator = new SupplierAccumulator(linkHeader.SupplierName, supplierKey, mappedShop);
                        supplierAccumulators[supplierKey] = accumulator;
                    }

                    accumulator.RegisterLink(column, linkHeader.PrefixNumber, linkHeader.SupplierName, mappedShop);
                    continue;
                }

                if (TryParseSupplierFieldHeader(header, SupplierFieldType.Color, out var colorHeader))
                {
                    var supplierKey = NormalizeSupplierKey(colorHeader.SupplierName);
                    if (string.IsNullOrWhiteSpace(supplierKey))
                    {
                        continue;
                    }

                    var accumulator = supplierAccumulators.GetValueOrDefault(supplierKey);
                    if (accumulator == null)
                    {
                        accumulator = new SupplierAccumulator(colorHeader.SupplierName, supplierKey, null);
                        supplierAccumulators[supplierKey] = accumulator;
                    }

                    accumulator.AddColor(column, colorHeader.PrefixNumber);
                    continue;
                }

                if (TryParseSupplierFieldHeader(header, SupplierFieldType.PartNumber, out var partHeader))
                {
                    var supplierKey = NormalizeSupplierKey(partHeader.SupplierName);
                    if (string.IsNullOrWhiteSpace(supplierKey))
                    {
                        continue;
                    }

                    var accumulator = supplierAccumulators.GetValueOrDefault(supplierKey);
                    if (accumulator == null)
                    {
                        accumulator = new SupplierAccumulator(partHeader.SupplierName, supplierKey, null);
                        supplierAccumulators[supplierKey] = accumulator;
                    }

                    accumulator.AddPartNumber(column, partHeader.PrefixNumber);
                    continue;
                }

                if (TryParseSupplierFieldHeader(header, SupplierFieldType.Status, out var statusHeader))
                {
                    var supplierKey = NormalizeSupplierKey(statusHeader.SupplierName);
                    if (string.IsNullOrWhiteSpace(supplierKey))
                    {
                        continue;
                    }

                    var accumulator = supplierAccumulators.GetValueOrDefault(supplierKey);
                    if (accumulator == null)
                    {
                        accumulator = new SupplierAccumulator(statusHeader.SupplierName, supplierKey, null);
                        supplierAccumulators[supplierKey] = accumulator;
                    }

                    accumulator.AddStatus(column, statusHeader.PrefixNumber);
                }
            }

            var supplierColumns = supplierAccumulators.Values
                .Select(acc => acc.BuildDefinition())
                .Where(def => def != null)
                .Select(def => def!)
                .ToList();

            _logger.LogInformation(
                "Robot sheet schema: supplier link headers discovered={LinkCount} supported suppliers={SupplierCount}.",
                linkHeaderCount,
                supplierColumns.Count);

            if (unknownSuppliers.Count > 0)
            {
                var ignored = string.Join(", ", unknownSuppliers.OrderBy(name => name, StringComparer.OrdinalIgnoreCase));
                _logger.LogWarning("Unknown supplier columns ignored: {Suppliers}.", ignored);
            }

            return new RobotDataModelSchema(
                columns,
                snappShopStatus,
                tapsiShopStatus,
                snappShopId,
                snappShopLink,
                snappShopColor,
                snappShopGuarantee,
                snappShopName,
                tapsiShopHsin,
                tapsiShopId,
                tapsiShopSku,
                purchasedPrice,
                offlineInput1,
                offlineInput2,
                chargerPrice,
                supplierColumns);
        }

        private static bool TryResolveShop(string supplierName, out Shop shop)
        {
            shop = default;
            var supplierKey = NormalizeSupplierKey(supplierName);
            if (string.IsNullOrWhiteSpace(supplierKey))
            {
                return false;
            }

            if (ShopLookup.TryGetValue(supplierKey, out shop))
            {
                return true;
            }

            return SupplierAliases.TryGetValue(supplierKey, out shop);
        }

        private static bool TryParseSupplierLinkHeader(string header, out SupplierHeaderParseResult result)
        {
            return TryParseSupplierHeader(header, LinkTokens, out result);
        }

        private static bool TryParseSupplierFieldHeader(
            string header,
            SupplierFieldType fieldType,
            out SupplierHeaderParseResult result)
        {
            result = default;
            return fieldType switch
            {
                SupplierFieldType.Color => TryParseSupplierHeader(header, ColorTokens, out result),
                SupplierFieldType.PartNumber => TryParseSupplierHeader(header, PartNumberTokens, out result),
                SupplierFieldType.Status => TryParseSupplierHeader(header, StatusTokens, out result),
                _ => false
            };
        }

        private static bool TryParseSupplierHeader(
            string header,
            IReadOnlyList<string> tokens,
            out SupplierHeaderParseResult result)
        {
            result = default;
            if (string.IsNullOrWhiteSpace(header))
            {
                return false;
            }

            var withoutPrefix = StripLeadingPrefix(header, out var prefixNumber);
            var normalized = NormalizeHeader(withoutPrefix);
            if (!ContainsAnyToken(normalized, tokens))
            {
                return false;
            }

            if (!EndsWithToken(withoutPrefix, tokens))
            {
                return false;
            }

            var supplierName = NormalizeSupplierDisplayName(StripTrailingToken(withoutPrefix, tokens));
            if (string.IsNullOrWhiteSpace(supplierName))
            {
                return false;
            }

            result = new SupplierHeaderParseResult(supplierName, prefixNumber);
            return true;
        }

        private static List<string?> NormalizeRow(IReadOnlyList<object?> row, int? padToLength = null)
        {
            var normalized = new List<string?>(row.Count);
            foreach (var cell in row)
            {
                normalized.Add(NormalizeCell(cell));
            }

            if (padToLength.HasValue && normalized.Count < padToLength.Value)
            {
                while (normalized.Count < padToLength.Value)
                {
                    normalized.Add(null);
                }
            }

            return normalized;
        }

        private static string? NormalizeCell(object? cell)
        {
            if (cell == null)
            {
                return null;
            }

            if (cell is string text)
            {
                return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
            }

            return cell.ToString()?.Trim();
        }

        private static string NormalizeHeader(string? header)
        {
            if (string.IsNullOrWhiteSpace(header))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(header.Length);
            foreach (var ch in header)
            {
                if (char.IsLetterOrDigit(ch))
                {
                    sb.Append(char.ToLowerInvariant(ch));
                }
            }

            var normalized = sb.ToString();
            var index = 0;
            while (index < normalized.Length && char.IsDigit(normalized[index]))
            {
                index++;
            }

            return index >= normalized.Length ? normalized : normalized[index..];
        }

        private static bool ContainsAnyToken(string normalizedHeader, IReadOnlyList<string> tokens)
        {
            if (string.IsNullOrWhiteSpace(normalizedHeader))
            {
                return false;
            }

            foreach (var token in tokens)
            {
                if (normalizedHeader.Contains(token, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool EndsWithToken(string header, IReadOnlyList<string> tokens)
        {
            if (string.IsNullOrWhiteSpace(header))
            {
                return false;
            }

            foreach (var token in tokens)
            {
                if (Regex.IsMatch(header, $"{Regex.Escape(token)}\\s*$", RegexOptions.IgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static string StripLeadingPrefix(string header, out int? prefixNumber)
        {
            prefixNumber = null;
            if (string.IsNullOrWhiteSpace(header))
            {
                return string.Empty;
            }

            var match = Regex.Match(header, @"^\s*(\d+)\s*-\s*");
            if (!match.Success)
            {
                return header;
            }

            if (int.TryParse(match.Groups[1].Value, out var parsed))
            {
                prefixNumber = parsed;
            }

            return header[match.Length..];
        }

        private static string StripTrailingToken(string header, IReadOnlyList<string> tokens)
        {
            var trimmed = header.Trim();
            foreach (var token in tokens.OrderByDescending(t => t.Length))
            {
                trimmed = Regex.Replace(
                    trimmed,
                    $@"\s*{Regex.Escape(token)}\s*$",
                    string.Empty,
                    RegexOptions.IgnoreCase);
            }

            return trimmed;
        }

        private static string NormalizeSupplierDisplayName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return string.Empty;
            }

            var cleaned = Regex.Replace(name, @"\s{2,}", " ").Trim();
            cleaned = cleaned.Trim(' ', '-', '_', '.', '/', '\\');
            return cleaned;
        }

        private readonly record struct SupplierHeaderParseResult(string SupplierName, int? PrefixNumber);

        private static string NormalizeSupplierKey(string? supplierName)
        {
            if (string.IsNullOrWhiteSpace(supplierName))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(supplierName.Length);
            foreach (var ch in supplierName)
            {
                if (char.IsLetterOrDigit(ch))
                {
                    sb.Append(char.ToLowerInvariant(ch));
                }
            }

            return sb.ToString();
        }

        private static bool IsSnappShopStatusColumn(string normalized, string header)
        {
            return normalized.Contains("snappshop", StringComparison.Ordinal) &&
                   normalized.Contains("status", StringComparison.Ordinal);
        }

        private static bool IsTapsiShopStatusColumn(string normalized)
        {
            return normalized.Contains("tapsishop", StringComparison.Ordinal) &&
                   normalized.Contains("status", StringComparison.Ordinal);
        }

        private static bool IsSnappShopIdColumn(string normalized)
        {
            return normalized.Contains("snappshop", StringComparison.Ordinal) &&
                   normalized.EndsWith("id", StringComparison.Ordinal);
        }

        private static bool IsSnappShopLinkColumn(string normalized, string header)
        {
            if (normalized.Contains("snappshop", StringComparison.Ordinal) &&
                normalized.Contains("link", StringComparison.Ordinal))
            {
                return true;
            }

            return header.Contains("snappshop link", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsSnappShopColorColumn(string normalized, string header)
        {
            if (normalized.Contains("snappshop", StringComparison.Ordinal) &&
                normalized.Contains("color", StringComparison.Ordinal))
            {
                return true;
            }

            return string.Equals(header.Trim(), "Color", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsSnappShopGuaranteeColumn(string normalized, string header)
        {
            return normalized.Contains("snappshop", StringComparison.Ordinal) &&
                   (normalized.Contains("guarantee", StringComparison.Ordinal) ||
                    normalized.Contains("warranty", StringComparison.Ordinal) ||
                    header.Contains("Guarantee", StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsSnappShopNameColumn(string normalized)
        {
            return normalized.Contains("snappshop", StringComparison.Ordinal) &&
                   normalized.Contains("name", StringComparison.Ordinal);
        }

        private static bool IsTapsiHsinColumn(string normalized)
        {
            return normalized.Contains("tapsi", StringComparison.Ordinal) &&
                   normalized.Contains("hsin", StringComparison.Ordinal);
        }

        private static bool IsTapsiIdColumn(string normalized)
        {
            return normalized.Contains("tapsi", StringComparison.Ordinal) &&
                   normalized.EndsWith("id", StringComparison.Ordinal);
        }

        private static bool IsTapsiSkuColumn(string normalized)
        {
            return normalized.Contains("tapsi", StringComparison.Ordinal) &&
                   normalized.Contains("sku", StringComparison.Ordinal);
        }

        private static bool IsPurchasedPriceColumn(string normalized, string header)
        {
            return normalized.Contains("purchasedprice", StringComparison.Ordinal) ||
                   header.Contains("Purchased Price", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsOfflineInput1Column(string normalized)
        {
            return normalized.Contains("offlineinput1", StringComparison.Ordinal);
        }

        private static bool IsOfflineInput2Column(string normalized)
        {
            return normalized.Contains("offlineinput2", StringComparison.Ordinal);
        }

        private static bool IsChargerColumn(string normalized, string header)
        {
            return normalized.Contains("charger", StringComparison.Ordinal) ||
                   header.Contains("charger", StringComparison.OrdinalIgnoreCase);
        }

        private List<List<object>> LoadValuesFromCsv(string path)
        {
            var result = new List<List<object>>();
            try
            {
                using var reader = new StreamReader(path, Encoding.UTF8);
                string? line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (string.IsNullOrWhiteSpace(line))
                    {
                        continue;
                    }

                    var columns = ParseCsvLine(line);
                    result.Add(columns.Cast<object>().ToList());
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load CSV data from {Path}.", path);
            }

            return result;
        }

        private static List<string> ParseCsvLine(string line)
        {
            var values = new List<string>();
            if (string.IsNullOrEmpty(line))
            {
                return values;
            }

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

        private sealed class SupplierAccumulator
        {
            private string _supplierName;
            private readonly string _supplierKey;
            private Shop? _shop;
            private RobotSheetColumn? _linkColumn;
            private int? _linkPrefixNumber;
            private readonly List<FieldCandidate> _colorCandidates = new();
            private readonly List<FieldCandidate> _partNumberCandidates = new();
            private readonly List<FieldCandidate> _statusCandidates = new();

            public SupplierAccumulator(string supplierName, string supplierKey, Shop? shop)
            {
                _supplierName = supplierName;
                _supplierKey = supplierKey;
                _shop = shop;
            }

            public void RegisterLink(RobotSheetColumn column, int? prefixNumber, string supplierName, Shop shop)
            {
                if (_linkColumn == null || column.Index < _linkColumn.Index)
                {
                    _linkColumn = column;
                    _linkPrefixNumber = prefixNumber;
                }

                _shop = shop;
                if (!string.IsNullOrWhiteSpace(supplierName))
                {
                    _supplierName = supplierName;
                }
            }

            public void AddColor(RobotSheetColumn column, int? prefixNumber)
            {
                _colorCandidates.Add(new FieldCandidate(column, prefixNumber));
            }

            public void AddPartNumber(RobotSheetColumn column, int? prefixNumber)
            {
                _partNumberCandidates.Add(new FieldCandidate(column, prefixNumber));
            }

            public void AddStatus(RobotSheetColumn column, int? prefixNumber)
            {
                _statusCandidates.Add(new FieldCandidate(column, prefixNumber));
            }

            public SupplierColumnDefinition? BuildDefinition()
            {
                if (_linkColumn == null || !_shop.HasValue)
                {
                    return null;
                }

                var color = SelectCandidate(_colorCandidates, _linkPrefixNumber, preferredOffset: 1);
                var partNumber = SelectCandidate(_partNumberCandidates, _linkPrefixNumber, preferredOffset: 2);
                var status = SelectCandidate(_statusCandidates, _linkPrefixNumber, preferredOffset: null);

                return new SupplierColumnDefinition(
                    _supplierName,
                    _supplierKey,
                    _shop,
                    _linkColumn,
                    color,
                    status,
                    partNumber);
            }

            private static RobotSheetColumn? SelectCandidate(
                List<FieldCandidate> candidates,
                int? linkPrefix,
                int? preferredOffset)
            {
                if (candidates.Count == 0)
                {
                    return null;
                }

                if (linkPrefix.HasValue && preferredOffset.HasValue)
                {
                    var target = linkPrefix.Value + preferredOffset.Value;
                    var match = candidates
                        .Where(c => c.PrefixNumber.HasValue && c.PrefixNumber.Value == target)
                        .OrderBy(c => c.Column.Index)
                        .FirstOrDefault();
                    if (match != null)
                    {
                        return match.Column;
                    }
                }

                return candidates.OrderBy(c => c.Column.Index).First().Column;
            }
        }

        private sealed record FieldCandidate(RobotSheetColumn Column, int? PrefixNumber);
    }
}
