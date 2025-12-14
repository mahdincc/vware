using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domains.ViewModels.TapsiShop;
using Microsoft.Extensions.Options;
using Serilog;
using Viravin.TapsiShop.Service.Core.Models;
using Viravin.TapsiShop.Service.Options;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Core
{
    public class TapsiPricingInputMapper : ITapsiPricingInputMapper
    {
        private readonly ITapsiSupplierPriceProvider _supplierPriceProvider;
        private readonly IOptions<SettingsViewModel> _settings;
        private readonly TapsiCategorySourceOptions _categorySource;
        private readonly IReadOnlyDictionary<string, string> _categoryMappings;
        private readonly ICategoryProfileResolver _categoryProfileResolver;
        private readonly ILogger _logger = Log.ForContext<TapsiPricingInputMapper>();

        public TapsiPricingInputMapper(
            ITapsiSupplierPriceProvider supplierPriceProvider,
            IOptions<SettingsViewModel> settings,
            IOptions<TapsiCategorySourceOptions> categorySourceOptions,
            IReadOnlyDictionary<string, string> categoryMappings,
            ICategoryProfileResolver categoryProfileResolver)
        {
            _supplierPriceProvider = supplierPriceProvider ?? throw new ArgumentNullException(nameof(supplierPriceProvider));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _categorySource = categorySourceOptions?.Value ?? new TapsiCategorySourceOptions();
            _categoryMappings = categoryMappings ?? new Dictionary<string, string>();
            _categoryProfileResolver = categoryProfileResolver ?? throw new ArgumentNullException(nameof(categoryProfileResolver));
        }

        public async Task<TapsiPricingInput?> MapAsync(
            IReadOnlyList<object> row,
            int rowIndex,
            CancellationToken cancellationToken = default)
        {
            if (row == null)
            {
                return null;
            }

            var sku = GetCell(row, _settings.Value.TapsiShopSkuColumn);
            if (string.IsNullOrWhiteSpace(sku))
            {
                _logger.Warning("Tapsi Worker: Skipping row {RowIndex} because SKU is missing.", rowIndex);
                return null;
            }

            var supplierPriceResult = await _supplierPriceProvider.GetSupplierPriceAsync(sku, row, cancellationToken);
            if (supplierPriceResult == null)
            {
                _logger.Warning(
                    "Tapsi Worker: Skipping row {RowIndex} SKU={Sku} because no supplier price was selected.",
                    rowIndex,
                    sku);
                return null;
            }

            var hsin = GetCell(row, _settings.Value.TapsiShopHsinColumn);

            var categoryColumnIndex = Math.Max(0, _categorySource.CategoryNameColumnIndex - 1);
            var rawCategory = GetCell(row, categoryColumnIndex);
            var normalizedCategory = NormalizeCategoryName(rawCategory, _categorySource.Normalization);
            var categoryKey = ResolveCategoryKey(normalizedCategory);
            var categoryProfile = _categoryProfileResolver.Resolve(categoryKey);

            return new TapsiPricingInput
            {
                Hsin = hsin,
                Sku = sku,
                SupplierPriceRial = supplierPriceResult.SupplierPriceRial,
                Stock = _settings.Value.TapsiShopStock,
                DesiredProfitPercent = null,
                ShippingCost = null,
                RawCategoryName = rawCategory,
                NormalizedCategoryName = normalizedCategory,
                CategoryKey = categoryKey,
                CategoryProfile = categoryProfile,
                SupplierCandidates = supplierPriceResult.Candidates,
                ChosenSupplierName = supplierPriceResult.ChosenSupplierName,
                ChosenSupplierPriceToman = supplierPriceResult.ChosenPriceToman
            };
        }

        private string ResolveCategoryKey(string? normalizedCategory)
        {
            if (!string.IsNullOrWhiteSpace(normalizedCategory))
            {
                if (_categoryMappings.TryGetValue(normalizedCategory, out var mapped) && !string.IsNullOrWhiteSpace(mapped))
                {
                    return mapped.Trim();
                }

                var looseMatch = _categoryMappings.FirstOrDefault(pair =>
                    string.Equals(pair.Key, normalizedCategory, StringComparison.OrdinalIgnoreCase));
                if (!string.IsNullOrWhiteSpace(looseMatch.Value))
                {
                    return looseMatch.Value.Trim();
                }
            }

            return _categoryProfileResolver.Resolve(null).CategoryKey;
        }

        private static string? NormalizeCategoryName(string? raw, string normalization)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            if (string.Equals(normalization, "Trim", StringComparison.OrdinalIgnoreCase))
            {
                return raw.Trim();
            }

            return raw;
        }

        private static string? GetCell(IReadOnlyList<object> row, int index)
        {
            if (row == null || index < 0 || index >= row.Count)
            {
                return null;
            }

            return row[index]?.ToString()?.Trim();
        }
    }
}
