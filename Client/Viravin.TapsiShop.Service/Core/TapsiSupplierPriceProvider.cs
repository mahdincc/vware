using Microsoft.EntityFrameworkCore;
using Serilog;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Viravin.TapsiShop.Service.Data;
using ILogger = Serilog.ILogger;

namespace Viravin.TapsiShop.Service.Core
{
    public class TapsiSupplierPriceProvider : ITapsiSupplierPriceProvider
    {
        private readonly IDbContextFactory<TapsiCalculatorDbContext> _dbContextFactory;
        private readonly ILogger _logger = Log.ForContext<TapsiSupplierPriceProvider>();

        public TapsiSupplierPriceProvider(IDbContextFactory<TapsiCalculatorDbContext> dbContextFactory)
        {
            _dbContextFactory = dbContextFactory;
        }

        public async Task<decimal?> GetMinSupplierPriceRialAsync(string sku, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(sku))
            {
                return null;
            }

            _logger.Information("Tapsi supplier pricing: fetching minimum supplier price for SKU {Sku}.", sku);

            await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken);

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
    }
}
