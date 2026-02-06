using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Persistence;
using Domains;
using Microsoft.EntityFrameworkCore;
using Serilog;
using VWare.Calculator.Service.Base;

namespace VWare.Calculator.Service.Infrastructure
{
    /// <summary>
    /// Tracks which SnappShop products were successfully priced.
    /// Used for incremental inventory reset.
    /// </summary>
    public class SuccessTracker : BaseClass
    {
        private static readonly Serilog.ILogger _logger = Log.ForContext<SuccessTracker>();
        private readonly DbService _dbService;

        public SuccessTracker(DbService dbService)
        {
            _dbService = dbService;
        }

        /// <summary>
        /// Gets all products that were successfully priced in previous runs.
        /// </summary>
        public async Task<HashSet<string>> GetPreviousSuccessProductsAsync(CancellationToken ct = default)
        {
            using var scope = _dbService.CreateDbContext();
            var dbContext = scope.Context;

            var products = await dbContext.CalculatorSuccessTracking
                .AsNoTracking()
                .Select(t => t.SnappShopProductId)
                .ToListAsync(ct);

            _logger.Information("{Method}: Found {Count} previously successful products in tracking table.",
                GetThis(), products.Count);

            return new HashSet<string>(products, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Checks if this is the first run (no tracking data exists).
        /// </summary>
        public async Task<bool> IsFirstRunAsync(CancellationToken ct = default)
        {
            using var scope = _dbService.CreateDbContext();
            var dbContext = scope.Context;

            var hasAny = await dbContext.CalculatorSuccessTracking.AnyAsync(ct);
            return !hasAny;
        }

        /// <summary>
        /// Updates tracking table with current run's successful products.
        /// Uses upsert logic - insert new, update existing.
        /// </summary>
        public async Task UpdateSuccessTrackingAsync(
            IEnumerable<SuccessRecord> successRecords,
            Guid? calculatorRunId = null,
            CancellationToken ct = default)
        {
            using var scope = _dbService.CreateDbContext();
            var dbContext = scope.Context;

            var now = DateTime.UtcNow;
            var recordsList = successRecords.ToList();

            if (recordsList.Count == 0)
            {
                _logger.Warning("{Method}: No success records to update.", GetThis());
                return;
            }

            // Get existing tracking records
            var productIds = recordsList.Select(r => r.SnappShopProductId).ToList();
            var existingTracking = await dbContext.CalculatorSuccessTracking
                .Where(t => productIds.Contains(t.SnappShopProductId))
                .ToDictionaryAsync(t => t.SnappShopProductId, StringComparer.OrdinalIgnoreCase, ct);

            int updated = 0, inserted = 0;

            foreach (var record in recordsList)
            {
                if (existingTracking.TryGetValue(record.SnappShopProductId, out var existing))
                {
                    // Update existing
                    existing.LastSuccessAtUtc = now;
                    existing.LastPrice = record.Price;
                    existing.LastSupplierKey = record.SupplierKey;
                    existing.CalculatorRunId = calculatorRunId;
                    updated++;
                }
                else
                {
                    // Insert new
                    dbContext.CalculatorSuccessTracking.Add(new CalculatorSuccessTracking
                    {
                        SnappShopProductId = record.SnappShopProductId,
                        LastSuccessAtUtc = now,
                        LastPrice = record.Price,
                        LastSupplierKey = record.SupplierKey,
                        CalculatorRunId = calculatorRunId
                    });
                    inserted++;
                }
            }

            await dbContext.SaveChangesAsync(ct);

            _logger.Information("{Method}: Updated {Updated}, inserted {Inserted} tracking records.",
                GetThis(), updated, inserted);
        }

        /// <summary>
        /// Removes products from tracking that are no longer successful.
        /// </summary>
        public async Task<List<string>> RemoveStaleTrackingAsync(
            HashSet<string> currentSuccessProducts,
            CancellationToken ct = default)
        {
            using var scope = _dbService.CreateDbContext();
            var dbContext = scope.Context;

            // Find products in tracking that are NOT in current success
            var allTracking = await dbContext.CalculatorSuccessTracking.ToListAsync(ct);
            var staleTracking = allTracking
                .Where(t => !currentSuccessProducts.Contains(t.SnappShopProductId))
                .ToList();

            if (staleTracking.Count == 0)
            {
                _logger.Information("{Method}: No stale tracking records to remove.", GetThis());
                return new List<string>();
            }

            var staleProductIds = staleTracking.Select(t => t.SnappShopProductId).ToList();

            dbContext.CalculatorSuccessTracking.RemoveRange(staleTracking);
            await dbContext.SaveChangesAsync(ct);

            _logger.Warning("{Method}: Removed {Count} stale tracking records: {Products}",
                GetThis(), staleTracking.Count,
                string.Join(", ", staleProductIds.Take(20)) + (staleProductIds.Count > 20 ? "..." : ""));

            return staleProductIds;
        }
    }

    /// <summary>
    /// Record of a successful price calculation.
    /// </summary>
    public class SuccessRecord
    {
        public string SnappShopProductId { get; set; } = string.Empty;
        public decimal? Price { get; set; }
        public string? SupplierKey { get; set; }
    }

    /// <summary>
    /// Record of a failed price calculation.
    /// Used for per-product error tracking.
    /// </summary>
    public class FailureRecord
    {
        public string SnappShopProductId { get; set; } = string.Empty;
        public string? Link { get; set; }
        public string? Color { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
        public DateTime FailedAtUtc { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// In-memory tracker for recording successes and failures during a Calculator run.
    /// Used to provide per-product error handling without failing the entire batch.
    /// </summary>
    public class RunResultTracker
    {
        private readonly List<SuccessRecord> _successes = new();
        private readonly List<FailureRecord> _failures = new();
        private readonly object _lock = new();

        public void RecordSuccess(string productId, decimal? price = null, string? supplierKey = null)
        {
            lock (_lock)
            {
                _successes.Add(new SuccessRecord
                {
                    SnappShopProductId = productId,
                    Price = price,
                    SupplierKey = supplierKey
                });
            }
        }

        public void RecordFailure(string? productId, string? link, string? color, string errorMessage)
        {
            lock (_lock)
            {
                _failures.Add(new FailureRecord
                {
                    SnappShopProductId = productId ?? "unknown",
                    Link = link,
                    Color = color,
                    ErrorMessage = errorMessage,
                    FailedAtUtc = DateTime.UtcNow
                });
            }
        }

        public IReadOnlyList<SuccessRecord> Successes
        {
            get { lock (_lock) { return _successes.ToList(); } }
        }

        public IReadOnlyList<FailureRecord> Failures
        {
            get { lock (_lock) { return _failures.ToList(); } }
        }

        public int SuccessCount
        {
            get { lock (_lock) { return _successes.Count; } }
        }

        public int FailureCount
        {
            get { lock (_lock) { return _failures.Count; } }
        }
    }
}
