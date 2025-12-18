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

namespace VWare.Crawler.Service.Infrastructure
{
    public sealed class GoogleSheetRobotDataModelReader
    {
        private static readonly Dictionary<string, Shop> ShopLookup =
            Enum.GetValues<Shop>()
                .ToDictionary(
                    shop => NormalizeSupplierKey(shop.ToString()),
                    shop => shop,
                    StringComparer.OrdinalIgnoreCase);

        private static readonly string[] SupplierTokensToRemove =
        {
            "status", "link", "links", "color", "coler", "colour", "name", "sku",
            "hsin", "id", "partnumber", "partnr", "guarantee", "warranty", "price",
            "cost", "code"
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

                var supplierName = ExtractSupplierName(header);
                var supplierKey = NormalizeSupplierKey(supplierName);
                if (string.IsNullOrWhiteSpace(supplierKey))
                {
                    continue;
                }

                if (supplierKey.Equals("snappshop", StringComparison.OrdinalIgnoreCase) ||
                    supplierKey.Equals("tapsishop", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var accumulator = supplierAccumulators.GetValueOrDefault(supplierKey);
                if (accumulator == null)
                {
                    accumulator = new SupplierAccumulator(
                        supplierName,
                        supplierKey,
                        ShopLookup.TryGetValue(supplierKey, out var mappedShop) ? mappedShop : (Shop?)null);
                    supplierAccumulators[supplierKey] = accumulator;
                }

                var fieldType = ClassifyField(normalized, header);
                accumulator.AddColumn(fieldType, column);
            }

            var supplierColumns = supplierAccumulators.Values
                .Select(acc => acc.BuildDefinition())
                .Where(def => def != null)
                .Select(def => def!)
                .ToList();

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

        private static SupplierFieldType ClassifyField(string normalizedHeader, string originalHeader)
        {
            if (normalizedHeader.Contains("status", StringComparison.Ordinal))
            {
                return SupplierFieldType.Status;
            }

            if (normalizedHeader.Contains("link", StringComparison.Ordinal) ||
                normalizedHeader.Contains("url", StringComparison.Ordinal))
            {
                return SupplierFieldType.Link;
            }

            if (normalizedHeader.Contains("color", StringComparison.Ordinal) ||
                normalizedHeader.Contains("colour", StringComparison.Ordinal))
            {
                return SupplierFieldType.Color;
            }

            if (normalizedHeader.Contains("name", StringComparison.Ordinal))
            {
                return SupplierFieldType.Name;
            }

            if (normalizedHeader.Contains("guarantee", StringComparison.Ordinal) ||
                normalizedHeader.Contains("warranty", StringComparison.Ordinal))
            {
                return SupplierFieldType.Warranty;
            }

            if (normalizedHeader.Contains("partnumber", StringComparison.Ordinal) ||
                normalizedHeader.Contains("partnr", StringComparison.Ordinal) ||
                normalizedHeader.Contains("part", StringComparison.Ordinal))
            {
                return SupplierFieldType.PartNumber;
            }

            if (normalizedHeader.Contains("hsin", StringComparison.Ordinal))
            {
                return SupplierFieldType.Hsin;
            }

            if (normalizedHeader.Contains("sku", StringComparison.Ordinal))
            {
                return SupplierFieldType.Sku;
            }

            if (normalizedHeader.Contains("price", StringComparison.Ordinal) ||
                normalizedHeader.Contains("cost", StringComparison.Ordinal))
            {
                return SupplierFieldType.Price;
            }

            if (normalizedHeader.Contains("id", StringComparison.Ordinal))
            {
                return SupplierFieldType.Id;
            }

            // If the header text is essentially just the supplier name, treat it as a link column.
            var cleaned = ExtractSupplierName(originalHeader);
            if (!string.IsNullOrWhiteSpace(cleaned) &&
                NormalizeHeader(cleaned).Equals(normalizedHeader, StringComparison.Ordinal))
            {
                return SupplierFieldType.Link;
            }

            return SupplierFieldType.Unknown;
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

        private static string ExtractSupplierName(string? header)
        {
            if (string.IsNullOrWhiteSpace(header))
            {
                return string.Empty;
            }

            var cleaned = Regex.Replace(header, @"^[\d\s\-\._]+", string.Empty);
            foreach (var token in SupplierTokensToRemove)
            {
                cleaned = Regex.Replace(cleaned, $@"\b{token}\b", string.Empty, RegexOptions.IgnoreCase);
            }

            cleaned = Regex.Replace(cleaned, @"\s{2,}", " ").Trim();
            return cleaned;
        }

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
            private readonly string _supplierName;
            private readonly string _supplierKey;
            private readonly Shop? _shop;
            private RobotSheetColumn? _linkColumn;
            private RobotSheetColumn? _colorColumn;
            private RobotSheetColumn? _statusColumn;
            private readonly List<(SupplierFieldType Type, RobotSheetColumn Column)> _others = new();

            public SupplierAccumulator(string supplierName, string supplierKey, Shop? shop)
            {
                _supplierName = supplierName;
                _supplierKey = supplierKey;
                _shop = shop;
            }

            public void AddColumn(SupplierFieldType type, RobotSheetColumn column)
            {
                switch (type)
                {
                    case SupplierFieldType.Link:
                        _linkColumn ??= column;
                        break;
                    case SupplierFieldType.Color:
                        _colorColumn ??= column;
                        break;
                    case SupplierFieldType.Status:
                        _statusColumn ??= column;
                        break;
                    default:
                        _others.Add((type, column));
                        break;
                }
            }

            public SupplierColumnDefinition? BuildDefinition()
            {
                var link = _linkColumn ?? ResolveFallbackLink();
                if (link == null)
                {
                    return null;
                }

                return new SupplierColumnDefinition(
                    _supplierName,
                    _supplierKey,
                    _shop,
                    link,
                    _colorColumn,
                    _statusColumn);
            }

            private RobotSheetColumn? ResolveFallbackLink()
            {
                foreach (var candidate in _others)
                {
                    if (candidate.Type is SupplierFieldType.Unknown or SupplierFieldType.Name)
                    {
                        return candidate.Column;
                    }
                }

                return null;
            }
        }
    }
}
