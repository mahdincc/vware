using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Persistence;
using Domains;
using EFCore.BulkExtensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Sinks
{
    public sealed class SupplierOfferPricePersister
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly BulkOperationsHelper _bulkHelper;
        private readonly ILogger<SupplierOfferPricePersister> _logger;

        /// <summary>
        /// Threshold for using bulk operations vs traditional EF Core.
        /// For small batches, traditional EF Core may be faster.
        /// </summary>
        private const int BulkThreshold = 10;

        public SupplierOfferPricePersister(
            ApplicationDbContext dbContext,
            ILogger<SupplierOfferPricePersister> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
            _bulkHelper = new BulkOperationsHelper(dbContext);
        }

        /// <summary>
        /// High-performance bulk upsert using SQL MERGE.
        /// ~10-50x faster than individual inserts for large batches.
        /// </summary>
        public async Task UpsertAsync(IReadOnlyList<SupplierOfferPriceUpsert> rows, CancellationToken cancellationToken)
        {
            if (rows == null || rows.Count == 0)
            {
                return;
            }

            var stopwatch = Stopwatch.StartNew();

            // For small batches, use traditional method (lower overhead)
            if (rows.Count < BulkThreshold)
            {
                await UpsertTraditionalAsync(rows, cancellationToken);
                return;
            }

            // Convert to entities and use bulk upsert
            // Deduplicate by canonical key (SupplierName, SupplierUrl, ColorKey, WarrantyMonths)
            // Use case-insensitive comparison to match database collation
            var entities = rows
                .GroupBy(r => BuildKey(
                    r.SupplierName?.Trim(),
                    r.SupplierUrl?.Trim(),
                    ColorKeyNormalizer.Normalize(r.ColorKey),
                    r.WarrantyMonths), StringComparer.OrdinalIgnoreCase)
                .Select(g => g.Last()) // Take last occurrence for duplicates in same batch
                .Select(row =>
                {
                    var colorKey = ColorKeyNormalizer.Normalize(row.ColorKey);
                    return new SupplierOfferPrice
                    {
                        SupplierName = row.SupplierName?.Trim() ?? string.Empty,
                        SupplierUrl = row.SupplierUrl?.Trim() ?? string.Empty,
                        ColorKey = colorKey,
                        WarrantyMonths = row.WarrantyMonths,
                        Price = row.Price,
                        Currency = string.IsNullOrWhiteSpace(row.Currency) ? null : row.Currency.Trim(),
                        LastCrawledAtUtc = row.LastCrawledAtUtc.UtcDateTime,
                        Status = row.Status,
                        StatusDetail = row.StatusDetail,
                        EvidenceHash = row.EvidenceHash
                    };
                })
                .ToList();

            if (_logger.IsEnabled(LogLevel.Debug))
            {
                _logger.LogDebug("Deduplication: {Original} rows -> {Deduplicated} unique entities", rows.Count, entities.Count);
            }

            await _bulkHelper.BulkUpsertByPropertiesAsync(
                entities,
                updateByProperties: new List<string> { "SupplierName", "SupplierUrl", "ColorKey", "WarrantyMonths" },
                excludePropertiesFromUpdate: new List<string> { "Id" },
                cancellationToken: cancellationToken);

            stopwatch.Stop();
            _logger.LogInformation(
                "Bulk upserted {Count} supplier offer price rows in {ElapsedMs}ms ({RowsPerSecond:F0} rows/sec)",
                entities.Count,
                stopwatch.ElapsedMilliseconds,
                entities.Count / Math.Max(0.001, stopwatch.Elapsed.TotalSeconds));
        }

        /// <summary>
        /// Traditional EF Core upsert for small batches (less overhead than bulk for small sets).
        /// </summary>
        private async Task UpsertTraditionalAsync(IReadOnlyList<SupplierOfferPriceUpsert> rows, CancellationToken cancellationToken)
        {
            var cache = new Dictionary<string, SupplierOfferPrice>(StringComparer.OrdinalIgnoreCase);

            foreach (var row in rows)
            {
                var supplierName = row.SupplierName?.Trim();
                var supplierUrl = row.SupplierUrl?.Trim();
                var colorKey = ColorKeyNormalizer.Normalize(row.ColorKey);
                var key = BuildKey(supplierName, supplierUrl, colorKey, row.WarrantyMonths);

                if (!cache.TryGetValue(key, out var entity))
                {
                    entity = await _dbContext.SupplierOfferPrices
                        .FirstOrDefaultAsync(
                            x => x.SupplierName == supplierName &&
                                 x.SupplierUrl == supplierUrl &&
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
                        SupplierName = supplierName ?? string.Empty,
                        SupplierUrl = supplierUrl ?? string.Empty,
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
            _logger.LogInformation("Traditional upserted {Count} supplier offer price rows.", rows.Count);
        }

        private static string BuildKey(string? supplier, string? url, string? colorKey, int? warranty)
        {
            // Normalize key components for consistent deduplication
            var s = supplier?.Trim() ?? string.Empty;
            var u = url?.Trim() ?? string.Empty;
            var c = colorKey?.Trim() ?? string.Empty;
            return $"{s}||{u}||{c}||{warranty?.ToString() ?? "null"}".ToLowerInvariant();
        }
    }
}
