using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Sheets.v4.Data;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Viravin.TapsiShop.Service.Models.TapsiShop;
using Viravin.TapsiShop.Service.Options;
using Viravin.TapsiShop.Service.Services.Interfaces;

namespace Viravin.TapsiShop.Service.Services
{
    public class TapsiProductsSyncService : ITapsiProductsSyncService
    {
        private readonly ITapsiShopApiClient _apiClient;
        private readonly IRobotSheetClient _sheetClient;
        private readonly RobotSheetSyncOptions _sheetOptions;
        private readonly TapsiShopOptions _tapsiOptions;
        private readonly ILogger<TapsiProductsSyncService> _logger;

        public TapsiProductsSyncService(
            ITapsiShopApiClient apiClient,
            IRobotSheetClient sheetClient,
            IOptions<RobotSheetSyncOptions> sheetOptions,
            IOptions<TapsiShopOptions> tapsiOptions,
            ILogger<TapsiProductsSyncService> logger)
        {
            _apiClient = apiClient ?? throw new ArgumentNullException(nameof(apiClient));
            _sheetClient = sheetClient ?? throw new ArgumentNullException(nameof(sheetClient));
            _sheetOptions = sheetOptions?.Value ?? throw new ArgumentNullException(nameof(sheetOptions));
            _tapsiOptions = tapsiOptions?.Value ?? throw new ArgumentNullException(nameof(tapsiOptions));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task SyncProductsToRobotSheetAsync(CancellationToken cancellationToken = default)
        {
            _logger.LogInformation("Starting TapsiShop → Robot Sheet sync.");

            var pageSize = _tapsiOptions.PageSize > 0 ? _tapsiOptions.PageSize : 100;
            var products = await _apiClient.GetAllProductsAsync(pageSize, cancellationToken);
            _logger.LogInformation("Fetched {Count} products from TapsiShop.", products.Count);

            var productIndex = products
                .Where(p => !string.IsNullOrWhiteSpace(p.Sku))
                .GroupBy(p => p.Sku!.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

            var rows = await _sheetClient.GetRowsAsync(_sheetOptions.DataRange, cancellationToken);
            _logger.LogInformation("Fetched {RowCount} rows from Robot sheet range {Range}.", rows.Count, _sheetOptions.DataRange);

            var valueRanges = new List<ValueRange>();
            var startRow = _sheetOptions.StartRowIndex > 0 ? _sheetOptions.StartRowIndex : 2;
            var matchIndex = Math.Max(_sheetOptions.MatchSkuColumnIndex, 1) - 1;
            var hsinIndex = Math.Max(_sheetOptions.HsinColumnIndex, 1) - 1;
            var tapsiIdIndex = Math.Max(_sheetOptions.TapsiIdColumnIndex, 1) - 1;
            var tapsiSkuIndex = Math.Max(_sheetOptions.TapsiSkuColumnIndex, 1) - 1;

            for (var i = 0; i < rows.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var row = rows[i];
                var sheetRowNumber = startRow + i;

                if (row.Count <= matchIndex)
                {
                    continue;
                }

                var skuRaw = row[matchIndex]?.ToString();
                if (string.IsNullOrWhiteSpace(skuRaw))
                {
                    continue;
                }

                var skuKey = skuRaw.Trim();
                if (!productIndex.TryGetValue(skuKey, out var product))
                {
                    continue;
                }

                EnsureSize(row, tapsiSkuIndex + 1);
                row[hsinIndex] = product.Hsin ?? string.Empty;
                row[tapsiIdIndex] = product.Id ?? string.Empty;
                row[tapsiSkuIndex] = product.Sku ?? string.Empty;

                var range = $"{_sheetOptions.SheetName}!{GetColumnLetter(hsinIndex + 1)}{sheetRowNumber}:{GetColumnLetter(tapsiSkuIndex + 1)}{sheetRowNumber}";
                valueRanges.Add(new ValueRange
                {
                    Range = range,
                    Values = new List<IList<object>> { new List<object> { product.Hsin ?? string.Empty, product.Id ?? string.Empty, product.Sku ?? string.Empty } }
                });
            }

            if (valueRanges.Count == 0)
            {
                _logger.LogInformation("No matching rows found; nothing to update.");
                return;
            }

            await _sheetClient.UpdateCellsAsync(_sheetOptions.SpreadsheetId, valueRanges, "RAW", cancellationToken);
            _logger.LogInformation("Sync completed. Updated {RowCount} rows in Robot sheet.", valueRanges.Count);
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
    }
}
