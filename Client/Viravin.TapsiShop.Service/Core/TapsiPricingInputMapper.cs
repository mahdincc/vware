using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Domains.ViewModels.TapsiShop;
using Microsoft.Extensions.Options;
using Serilog;
using Viravin.TapsiShop.Service.Core.Models;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Core
{
    public class TapsiPricingInputMapper : ITapsiPricingInputMapper
    {
        private readonly ITapsiSupplierPriceProvider _supplierPriceProvider;
        private readonly IOptions<SettingsViewModel> _settings;
        private readonly ILogger _logger = Log.ForContext<TapsiPricingInputMapper>();

        public TapsiPricingInputMapper(
            ITapsiSupplierPriceProvider supplierPriceProvider,
            IOptions<SettingsViewModel> settings)
        {
            _supplierPriceProvider = supplierPriceProvider ?? throw new ArgumentNullException(nameof(supplierPriceProvider));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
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

            var supplierPrice = await _supplierPriceProvider.GetSupplierPriceRialAsync(sku, row, cancellationToken);
            if (!supplierPrice.HasValue)
            {
                _logger.Warning(
                    "Tapsi Worker: Skipping row {RowIndex} SKU={Sku} because no supplier price was found in DB.",
                    rowIndex,
                    sku);
                return null;
            }

            var hsin = GetCell(row, _settings.Value.TapsiShopHsinColumn);

            return new TapsiPricingInput
            {
                Hsin = hsin,
                Sku = sku,
                SupplierPriceRial = supplierPrice.Value,
                Stock = _settings.Value.TapsiShopStock,
                DesiredProfitPercent = null,
                ShippingCost = null
            };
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
