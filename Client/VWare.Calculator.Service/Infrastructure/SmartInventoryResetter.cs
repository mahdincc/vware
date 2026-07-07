using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Serilog;
using VWare.Calculator.Service.Base;

namespace VWare.Calculator.Service.Infrastructure
{
    /// <summary>
    /// Smart inventory reset that only resets products that lost their prices.
    /// First run: Full reset of all products.
    /// Subsequent runs: Only reset products that were SUCCESS before but aren't now.
    /// </summary>
    public class SmartInventoryResetter : BaseClass
    {
        private static readonly Serilog.ILogger _logger = Log.ForContext<SmartInventoryResetter>();
        private readonly SuccessTracker _successTracker;

        public SmartInventoryResetter(SuccessTracker successTracker)
        {
            _successTracker = successTracker;
        }

        /// <summary>
        /// Determines which products need their stock reset based on tracking history.
        /// First run = requires full reset, subsequent runs = incremental.
        /// </summary>
        /// <param name="currentSuccessProducts">Products that have prices in current run</param>
        /// <param name="ct">Cancellation token</param>
        /// <returns>Result indicating what type of reset is needed</returns>
        public async Task<SmartResetResult> DetermineResetAsync(
            HashSet<string> currentSuccessProducts,
            CancellationToken ct = default)
        {
            var isFirstRun = await _successTracker.IsFirstRunAsync(ct);

            if (isFirstRun)
            {
                _logger.Warning("{Method}: === FIRST RUN DETECTED === Performing FULL inventory reset...", GetThis());
                Console.WriteLine("=== FIRST RUN: Full inventory reset ===");

                // Return indicator that full reset is needed
                return SmartResetResult.FullResetRequired();
            }

            // Get products that were successful before
            var previousSuccess = await _successTracker.GetPreviousSuccessProductsAsync(ct);

            // Find products that lost their prices
            var productsToReset = previousSuccess
                .Where(p => !currentSuccessProducts.Contains(p))
                .ToList();

            if (productsToReset.Count == 0)
            {
                _logger.Information("{Method}: No products lost their prices. Skipping reset.", GetThis());
                Console.WriteLine("No products need reset (all previous SUCCESS products still have prices)");
                return SmartResetResult.NothingToReset();
            }

            _logger.Warning("{Method}: {Count} products lost their prices and will be reset: {Products}",
                GetThis(), productsToReset.Count,
                string.Join(", ", productsToReset.Take(10)) + (productsToReset.Count > 10 ? "..." : ""));
            Console.WriteLine($"Resetting {productsToReset.Count} products that lost their prices...");

            return new SmartResetResult
            {
                IsSuccess = true,
                ProductsToReset = productsToReset,
                WasFullReset = false
            };
        }

        /// <summary>
        /// Updates tracking after successful run.
        /// Adds new successes, removes products that lost prices.
        /// </summary>
        public async Task UpdateTrackingAfterRunAsync(
            IEnumerable<SuccessRecord> successRecords,
            Guid? calculatorRunId = null,
            CancellationToken ct = default)
        {
            var records = successRecords.ToList();
            var currentProductIds = records.Select(r => r.SnappShopProductId).ToHashSet(StringComparer.OrdinalIgnoreCase);

            // Update tracking with current successes
            await _successTracker.UpdateSuccessTrackingAsync(records, calculatorRunId, ct);

            // Remove stale tracking (products no longer successful)
            await _successTracker.RemoveStaleTrackingAsync(currentProductIds, ct);

            _logger.Information("{Method}: Tracking updated. {Count} products currently successful.",
                GetThis(), records.Count);
        }
    }

    public class SmartResetResult
    {
        public bool IsSuccess { get; set; }
        public bool RequiresFullReset { get; set; }
        public bool WasFullReset { get; set; }
        public int ResetCount { get; set; }
        public List<string> ProductsToReset { get; set; } = new();

        public static SmartResetResult FullResetRequired() => new()
        {
            RequiresFullReset = true,
            WasFullReset = true
        };

        public static SmartResetResult NothingToReset() => new()
        {
            IsSuccess = true,
            ResetCount = 0
        };
    }
}
