using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Viravin.TapsiShop.Service.Models.TapsiShop;
using Viravin.TapsiShop.Service.Options;
using Viravin.TapsiShop.Service.Services.Interfaces;

namespace Viravin.TapsiShop.Service.Core
{
    public class TapsiCatalogReader : ITapsiCatalogReader
    {
        private readonly ITapsiShopApiClient _client;
        private readonly TapsiShopOptions _options;
        private readonly ILogger<TapsiCatalogReader> _logger;

        public TapsiCatalogReader(
            ITapsiShopApiClient client,
            IOptions<TapsiShopOptions> options,
            ILogger<TapsiCatalogReader> logger)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _options = options?.Value ?? new TapsiShopOptions();
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<IReadOnlyDictionary<string, TapsiCatalogItem>> GetCurrentBySkuAsync(CancellationToken cancellationToken = default)
        {
            var sw = Stopwatch.StartNew();
            var dict = new Dictionary<string, TapsiCatalogItem>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var pageSize = _options.PageSize > 0 ? _options.PageSize : 100;
                var items = await _client.GetAllProductsAsync(pageSize, cancellationToken);

                var pagesFetched = (int)Math.Ceiling(items.Count / (double)pageSize);
                foreach (var it in items)
                {
                    if (string.IsNullOrWhiteSpace(it.Sku))
                    {
                        continue;
                    }

                    var sku = it.Sku.Trim();
                    var originalPrice = it.OriginalPrice ?? 0m;
                    var finalPrice = it.FinalPrice ?? 0m;
                    var stock = it.OnHandQuantity ?? 0;

                    if (!dict.ContainsKey(sku))
                    {
                        dict[sku] = new TapsiCatalogItem
                        {
                            Sku = sku,
                            OriginalPriceRial = originalPrice,
                            FinalPriceRial = finalPrice,
                            Stock = stock
                        };
                    }
                }

                sw.Stop();
                _logger.LogInformation("Tapsi catalog fetched. Products={Count}, Pages={Pages}, ElapsedMs={Ms}", dict.Count, pagesFetched, sw.ElapsedMilliseconds);
                return dict;
            }
            catch (Exception ex)
            {
                sw.Stop();
                _logger.LogError(ex, "Failed to fetch Tapsi catalog. ElapsedMs={Ms}", sw.ElapsedMilliseconds);
                throw;
            }
        }
    }
}
