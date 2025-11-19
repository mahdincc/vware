using System;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Serilog;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Viravin.TapsiShop.Service.Data;
using Viravin.TapsiShop.Service.Options;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Core
{
    public class TapsiSupplierPriceProvider : ITapsiSupplierPriceProvider
    {
        private readonly string _connectionString;
        private readonly IOptions<TapsiPricingOptions> _pricingOptions;
        private readonly ILogger _logger = Log.ForContext<TapsiSupplierPriceProvider>();

        public TapsiSupplierPriceProvider(
            IConfiguration configuration,
            IOptions<TapsiPricingOptions> pricingOptions)
        {
            var connectionString = configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                connectionString = configuration.GetConnectionString("VWareDB");
            }

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    "Connection string 'DefaultConnection' or 'VWareDB' is not configured for VWareDB access.");
            }

            _connectionString = connectionString;
            _pricingOptions = pricingOptions;
        }

        public async Task<decimal?> GetMinSupplierPriceRialAsync(string sku, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(sku))
            {
                return null;
            }

            _logger.Information("Tapsi supplier pricing: fetching minimum supplier price for SKU {Sku}.", sku);

            try
            {
                await using var db = new VWareDbContext(_connectionString);

                var productIds = await db.CrawlerProducts
                    .AsNoTracking()
                    .Where(p => p.ShopCode == sku || p.SnappShopId == sku)
                    .Select(p => p.Id)
                    .ToListAsync(cancellationToken);

                if (productIds.Count == 0)
                {
                    _logger.Warning("No crawler products found for SKU {Sku}.", sku);
                    return null;
                }

                var minPrice = await db.CrawlerResults
                    .AsNoTracking()
                    .Where(r => productIds.Contains(r.ProductId)
                                && r.IsSuccess
                                && (r.PriceWithDiscount.HasValue || r.Price.HasValue))
                    .Select(r => (decimal)(r.PriceWithDiscount ?? r.Price ?? 0))
                    .Where(price => price > 0)
                    .DefaultIfEmpty()
                    .MinAsync(cancellationToken);

                if (minPrice <= 0)
                {
                    _logger.Warning("No valid supplier price found for SKU {Sku}.", sku);
                    return null;
                }

                _logger.Information("Tapsi supplier pricing: recommended minimum supplier price for SKU {Sku} is {PriceRial}.", sku, minPrice);
                return minPrice;
            }
            catch (SqlException ex) when (ex.Message.Contains("Invalid object name 'CrawlerProducts'"))
            {
                if (_pricingOptions.Value.RequireSupplierPriceFromDb)
                {
                    _logger.Error(ex, "SupplierPrice: VWareDB schema missing CrawlerProducts and supplier price is required. SKU={Sku}", sku);
                    throw new InvalidOperationException("VWareDB schema missing CrawlerProducts while supplier prices are required.", ex);
                }

                _logger.Warning("SupplierPrice: VWareDB schema missing CrawlerProducts. Running without DB supplier prices. SKU={Sku}", sku);
                return null;
            }
            catch (SqlException ex)
            {
                _logger.Error(ex, "SupplierPrice: SQL error while fetching minimum supplier price for SKU {Sku}.", sku);
                return null;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "SupplierPrice: Unexpected error while fetching minimum supplier price for SKU {Sku}.", sku);
                return null;
            }
        }
    }
}
