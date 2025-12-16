using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Viravin.TapsiShop.Service.Models.TapsiShop;
using Viravin.TapsiShop.Service.Services.Interfaces;

namespace Viravin.TapsiShop.Service.Core
{
    public class TapsiCatalogReader : ITapsiCatalogReader
    {
        private readonly ITapsiShopApiClient _client;
        private readonly ILogger<TapsiCatalogReader> _logger;

        public TapsiCatalogReader(ITapsiShopApiClient client, ILogger<TapsiCatalogReader> logger)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task<IReadOnlyDictionary<string, TapsiCatalogItem>> GetCurrentBySkuAsync(CancellationToken cancellationToken = default)
        {
            var sw = Stopwatch.StartNew();
            var dict = new Dictionary<string, TapsiCatalogItem>(StringComparer.OrdinalIgnoreCase);
            try
            {
                int pageSize = 100; // reasonable default
                int page = 1;
                int pagesFetched = 0;
                int totalFetched = 0;

                while (true)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var response = await _client.GetProductsAsync(page, pageSize, cancellationToken);
                    pagesFetched++;
                    if (response?.Data?.Items == null || response.Data.Items.Count == 0)
                    {
                        break;
                    }

                    foreach (var it in response.Data.Items)
                    {
                        if (string.IsNullOrWhiteSpace(it.Sku))
                            continue;

                        var sku = it.Sku.Trim();
                        decimal price = it.FinalPrice ?? 0m;
                        int stock = it.OnHandQuantity ?? 0;

                        if (!dict.ContainsKey(sku))
                        {
                            dict[sku] = new TapsiCatalogItem
                            {
                                Sku = sku,
                                PriceRial = price,
                                Stock = stock
                            };
                        }
                    }

                    totalFetched += response.Data.Items.Count;

                    // pagination stop
                    if (response.Data.Items.Count < pageSize)
                        break;

                    page++;

                    // safety guard
                    if (page > 10000)
                        break;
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
