using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Application.Persistence;
using Domains;
using Domains.Enums;
using Serilog;
using VWare.Calculator.Service.Base;

namespace VWare.Calculator.Service.Infrastructure
{
    /// <summary>
    /// Tracks Calculator run lifecycle in the CalculatorRuns table and records
    /// price decisions in ListingPriceDecisions.
    /// Uses existing CalculatorRun entity (Phase 1 schema).
    /// Follows DbService pattern for Singleton compatibility.
    /// </summary>
    public class CalculatorRunTracker : BaseClass
    {
        private static readonly Serilog.ILogger _logger = Log.ForContext<CalculatorRunTracker>();
        private readonly DbService _dbService;

        private Guid? _currentRunId;
        private Stopwatch? _stopwatch;

        public Guid? CurrentRunId => _currentRunId;

        public CalculatorRunTracker(DbService dbService)
        {
            _dbService = dbService;
        }

        /// <summary>
        /// Starts a new Calculator run and persists it to the database.
        /// </summary>
        public async Task<Guid> StartRunAsync(string? source = null, string? optionsJson = null)
        {
            var dbContext = _dbService.DbContext();
            try
            {
                var run = new CalculatorRun
                {
                    Status = CalculatorRunStatus.Running,
                    StartedAtUtc = DateTime.UtcNow,
                    Source = source,
                    OptionsJson = optionsJson
                };

                dbContext.CalculatorRuns.Add(run);
                await dbContext.SaveChangesAsync(CancellationToken.None);

                _currentRunId = run.Id;
                _stopwatch = Stopwatch.StartNew();

                _logger.Information("{Method}: Started Calculator run {RunId} (source={Source})",
                    GetThis(), run.Id, source);

                return run.Id;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "{Method}: Failed to start Calculator run.", GetThis());
                throw;
            }
            finally
            {
                dbContext.Dispose();
            }
        }

        /// <summary>
        /// Records a price decision for a marketplace listing.
        /// Decisions are batched and flushed when CompleteRunAsync is called.
        /// </summary>
        public async Task RecordDecisionAsync(
            Guid listingId,
            decimal? previousPrice,
            decimal newPrice,
            string? reason,
            Guid? bestOfferId)
        {
            if (_currentRunId == null) return;

            var dbContext = _dbService.DbContext();
            try
            {
                dbContext.ListingPriceDecisions.Add(new ListingPriceDecision
                {
                    ListingId = listingId,
                    PreviousPrice = previousPrice,
                    NewPrice = newPrice,
                    Reason = reason,
                    BestSupplierOfferId = bestOfferId,
                    CalculatorRunId = _currentRunId,
                    DecisionAtUtc = DateTime.UtcNow
                });
                await dbContext.SaveChangesAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                _logger.Warning(ex,
                    "{Method}: Failed to record price decision for listing {ListingId}. Non-fatal.",
                    GetThis(), listingId);
            }
            finally
            {
                dbContext.Dispose();
            }
        }

        /// <summary>
        /// Marks the current run as completed with summary stats.
        /// </summary>
        public async Task CompleteRunAsync(
            int totalVariants,
            int successCount,
            int skippedCount,
            int failedCount,
            int updatesApplied)
        {
            if (_currentRunId == null) return;

            _stopwatch?.Stop();

            var dbContext = _dbService.DbContext();
            try
            {
                var run = await dbContext.CalculatorRuns.FindAsync(_currentRunId.Value);
                if (run != null)
                {
                    run.Status = failedCount > 0
                        ? CalculatorRunStatus.Completed  // still Completed, errors are tracked
                        : CalculatorRunStatus.Completed;
                    run.CompletedAtUtc = DateTime.UtcNow;
                    run.TotalVariants = totalVariants;
                    run.SuccessCount = successCount;
                    run.SkippedCount = skippedCount;
                    run.FailedCount = failedCount;
                    run.UpdatesAppliedCount = updatesApplied;
                    run.DurationMs = _stopwatch?.ElapsedMilliseconds;

                    await dbContext.SaveChangesAsync(CancellationToken.None);

                    _logger.Information(
                        "{Method}: Completed run {RunId}: Total={Total}, Success={Success}, Skipped={Skipped}, Failed={Failed}, Updates={Updates}, Duration={Duration}ms",
                        GetThis(), _currentRunId, totalVariants, successCount, skippedCount,
                        failedCount, updatesApplied, _stopwatch?.ElapsedMilliseconds);
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "{Method}: Failed to complete Calculator run {RunId}.", GetThis(), _currentRunId);
            }
            finally
            {
                dbContext.Dispose();
                _currentRunId = null;
                _stopwatch = null;
            }
        }

        /// <summary>
        /// Marks the current run as failed with an error message.
        /// </summary>
        public async Task FailRunAsync(string? errorMessage)
        {
            if (_currentRunId == null) return;

            _stopwatch?.Stop();

            var dbContext = _dbService.DbContext();
            try
            {
                var run = await dbContext.CalculatorRuns.FindAsync(_currentRunId.Value);
                if (run != null)
                {
                    run.Status = CalculatorRunStatus.Failed;
                    run.CompletedAtUtc = DateTime.UtcNow;
                    run.ErrorMessage = errorMessage?.Length > 2048
                        ? errorMessage[..2048]
                        : errorMessage;
                    run.DurationMs = _stopwatch?.ElapsedMilliseconds;

                    await dbContext.SaveChangesAsync(CancellationToken.None);

                    _logger.Error("{Method}: Run {RunId} failed: {Error}",
                        GetThis(), _currentRunId, errorMessage);
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "{Method}: Failed to mark Calculator run {RunId} as failed.",
                    GetThis(), _currentRunId);
            }
            finally
            {
                dbContext.Dispose();
                _currentRunId = null;
                _stopwatch = null;
            }
        }
    }
}
