using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.Persistence;
using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Utilities;

namespace VWare.Crawler.Service.Persistence
{
    public sealed class SupplierOfferPricePersister
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<SupplierOfferPricePersister> _logger;

        public SupplierOfferPricePersister(
            ApplicationDbContext dbContext,
            ILogger<SupplierOfferPricePersister> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        public async Task UpsertAsync(IReadOnlyList<SupplierOfferPriceUpsert> rows, CancellationToken cancellationToken)
        {
            if (rows == null || rows.Count == 0)
            {
                return;
            }

            var cache = new Dictionary<string, SupplierOfferPrice>(StringComparer.OrdinalIgnoreCase);

            foreach (var row in rows)
            {
                var colorKey = ColorKeyNormalizer.Normalize(row.ColorKey);
                var key = BuildKey(row.SupplierName, row.SupplierUrl, colorKey, row.WarrantyMonths);
                if (!cache.TryGetValue(key, out var entity))
                {
                    entity = await _dbContext.SupplierOfferPrices
                        .FirstOrDefaultAsync(
                            x => x.SupplierName == row.SupplierName &&
                                 x.SupplierUrl == row.SupplierUrl &&
                                 x.ColorKey == colorKey &&
                                 x.WarrantyMonths == row.WarrantyMonths,
                            cancellationToken);

                    if (entity != null)
                    {
                        cache[key] = entity;
                    }
                }

                if (entity == null)
                {
                    entity = new SupplierOfferPrice
                    {
                        SupplierName = row.SupplierName,
                        SupplierUrl = row.SupplierUrl,
                        ColorKey = colorKey,
                        WarrantyMonths = row.WarrantyMonths
                    };
                    _dbContext.SupplierOfferPrices.Add(entity);
                    cache[key] = entity;
                }

                entity.Price = row.Price;
                entity.Currency = string.IsNullOrWhiteSpace(row.Currency)
                    ? null
                    : row.Currency.Trim();
                entity.LastCrawledAtUtc = row.LastCrawledAtUtc.UtcDateTime;
                entity.Status = row.Status;
                entity.StatusDetail = row.StatusDetail;
                entity.EvidenceHash = row.EvidenceHash;
            }

            await _dbContext.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Upserted {Count} supplier offer price rows.", rows.Count);
        }

        private static string BuildKey(string supplier, string url, string colorKey, int? warranty)
        {
            return $"{supplier}||{url}||{colorKey}||{warranty?.ToString() ?? "null"}";
        }
    }
}
