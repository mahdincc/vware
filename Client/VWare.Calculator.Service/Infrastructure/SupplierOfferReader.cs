using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Persistence;
using Domains.Enums;
using Microsoft.EntityFrameworkCore;
using Serilog;
using VWare.Calculator.Service.Base;

namespace VWare.Calculator.Service.Infrastructure
{
    /// <summary>
    /// Reads supplier offers from the new SupplierOffers table (Phase 1 schema).
    /// Used by Price.cs when CalculatorFeatureFlags.ReadFromNewSchema is enabled.
    /// Follows the same DbService pattern as Price.cs (Singleton with per-call DbContext).
    /// </summary>
    public class SupplierOfferReader : BaseClass
    {
        private static readonly Serilog.ILogger _logger = Log.ForContext<SupplierOfferReader>();
        private readonly DbService _dbService;

        public SupplierOfferReader(DbService dbService)
        {
            _dbService = dbService;
        }

        /// <summary>
        /// Gets all valid offers for a specific shop + URL from the new SupplierOffers table.
        /// Only returns offers with Status "OK" and Price > 0.
        /// </summary>
        public async Task<List<SupplierOfferDto>> GetOffersAsync(
            Shop shop,
            string normalizedLink,
            CancellationToken cancellationToken = default)
        {
            using var scope = _dbService.CreateDbContext();
            var dbContext = scope.Context;

            var offers = await dbContext.SupplierOffers
                .AsNoTracking()
                .Where(o => o.Shop == shop &&
                            o.Link == normalizedLink &&
                            o.Status == "OK" &&
                            o.Price > 0)
                .Join(
                    dbContext.VWareProductVariants.AsNoTracking(),
                    o => o.VWareProductVariantId,
                    v => v.Id,
                    (o, v) => new SupplierOfferDto
                    {
                        Id = o.Id,
                        VWareProductVariantId = o.VWareProductVariantId,
                        Shop = o.Shop,
                        Link = o.Link,
                        ColorRaw = o.ColorRaw,
                        VariantColorKey = v.ColorKey,
                        WarrantyRaw = o.WarrantyRaw,
                        Price = o.Price,
                        PriceWithDiscount = o.PriceWithDiscount,
                        IsInBox = o.IsInBox,
                        CanGetBox = o.CanGetBox,
                        StockStatus = o.StockStatus,
                        Status = o.Status,
                        LastCrawledAtUtc = o.LastCrawledAtUtc
                    })
                .ToListAsync(cancellationToken);

            return offers;
        }

        /// <summary>
        /// Gets the best (lowest price) offer for a variant using the denormalized
        /// CurrentBestPrice on VWareProductVariant. O(1) lookup.
        /// </summary>
        public async Task<SupplierOfferDto?> GetBestOfferForVariantAsync(
            Guid variantId,
            CancellationToken cancellationToken = default)
        {
            using var scope = _dbService.CreateDbContext();
            var dbContext = scope.Context;

            var variant = await dbContext.VWareProductVariants
                .AsNoTracking()
                .Where(v => v.Id == variantId && v.CurrentBestPrice > 0)
                .Select(v => new SupplierOfferDto
                {
                    VWareProductVariantId = v.Id,
                    Price = v.CurrentBestPrice ?? 0,
                    LastCrawledAtUtc = v.PriceUpdatedAtUtc
                })
                .FirstOrDefaultAsync(cancellationToken);

            return variant;
        }

        /// <summary>
        /// Resolves a variant ID by finding an existing SupplierOffer matching the URL.
        /// Returns null if no matching offer exists.
        /// </summary>
        public async Task<Guid?> ResolveVariantIdAsync(
            string url,
            CancellationToken cancellationToken = default)
        {
            using var scope = _dbService.CreateDbContext();
            var dbContext = scope.Context;

            var variantId = await dbContext.SupplierOffers
                .AsNoTracking()
                .Where(o => o.Link == url)
                .Select(o => (Guid?)o.VWareProductVariantId)
                .FirstOrDefaultAsync(cancellationToken);

            return variantId;
        }

        /// <summary>
        /// Gets the shops that have fresh offers in the new schema.
        /// Uses LastCrawledAtUtc within a 30-minute window of the latest offer,
        /// matching the session logic in the legacy GetRecentCrawlerRunShopsAsync.
        /// </summary>
        public async Task<HashSet<Shop>?> GetRecentShopsFromNewSchemaAsync(
            CancellationToken cancellationToken = default)
        {
            using var scope = _dbService.CreateDbContext();
            var dbContext = scope.Context;

            try
            {
                var latestTime = await dbContext.SupplierOffers
                    .AsNoTracking()
                    .Where(o => o.Status == "OK" && o.Price > 0)
                    .MaxAsync(o => (DateTime?)o.LastCrawledAtUtc, cancellationToken);

                if (!latestTime.HasValue)
                {
                    _logger.Warning("{Method}: No offers found in SupplierOffers table.", GetThis());
                    return null;
                }

                // Check if the latest crawl is within 30 minutes of NOW (not relative to itself)
                var ageMinutes = (DateTime.UtcNow - latestTime.Value).TotalMinutes;
                if (ageMinutes > 30)
                {
                    _logger.Warning(
                        "{Method}: Prices are STALE. Latest crawl at {LatestTime:yyyy-MM-dd HH:mm:ss} UTC, " +
                        "age: {Age:F1} minutes (> 30 min threshold).",
                        GetThis(), latestTime.Value, ageMinutes);
                    return null;
                }

                var sessionStart = latestTime.Value.AddMinutes(-30);

                var recentShops = await dbContext.SupplierOffers
                    .AsNoTracking()
                    .Where(o => o.LastCrawledAtUtc >= sessionStart &&
                                o.Status == "OK" &&
                                o.Price > 0)
                    .Select(o => o.Shop)
                    .Distinct()
                    .ToListAsync(cancellationToken);

                var result = new HashSet<Shop>(recentShops);

                _logger.Information(
                    "{Method}: Latest offer at {LatestTime:yyyy-MM-dd HH:mm:ss} UTC (age: {Age:F1} min). " +
                    "Session window: {WindowStart:yyyy-MM-dd HH:mm:ss} UTC. Found {Count} shops: {Shops}",
                    GetThis(), latestTime.Value, ageMinutes, sessionStart, result.Count,
                    string.Join(", ", result));

                return result;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "{Method}: Failed to get recent shops from new schema.", GetThis());
                return null;
            }
        }
    }
}
