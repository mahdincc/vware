using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domains.Enums;
using Domains.ViewModels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Configuration;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Execution;
using VWare.Crawler.Service.Shops;
using VWare.Crawler.Service.Infrastructure;

using Shop = Domains.Enums.Shop;

namespace VWare.Crawler.Service.Sinks
{
    public sealed class RobotSheetResultSink : IResultSink
    {
        private const string DuplicateSkippedStatusCode = "DUPLICATE_SKIPPED";
        private readonly ICrawlRepository _crawlRepository;
        private readonly INormalizer _normalizer;
        private readonly SupplierOfferPricePersister _pricePersister;
        private readonly SupplierPriceSelector _priceSelector;
        private readonly ICrawlerQaExporter _qaExporter;
        private readonly NewSchemaPersister _newSchemaPersister;
        private readonly FeatureFlags _featureFlags;
        private readonly ILogger<RobotSheetResultSink> _logger;

        private readonly Dictionary<Shop, Domains.CrawlerRun> _runs = new();

        public RobotSheetResultSink(
            ICrawlRepository crawlRepository,
            INormalizer normalizer,
            SupplierOfferPricePersister pricePersister,
            SupplierPriceSelector priceSelector,
            ICrawlerQaExporter qaExporter,
            NewSchemaPersister newSchemaPersister,
            IOptions<FeatureFlags> featureFlags,
            ILogger<RobotSheetResultSink> logger)
        {
            _crawlRepository = crawlRepository;
            _normalizer = normalizer;
            _pricePersister = pricePersister;
            _priceSelector = priceSelector;
            _qaExporter = qaExporter;
            _newSchemaPersister = newSchemaPersister;
            _featureFlags = featureFlags.Value;
            _logger = logger;
        }

        public async Task BeginRunAsync(CrawlPlan plan, CancellationToken cancellationToken)
        {
            try
            {
                await _qaExporter.BeginRunAsync(BuildQaRequest(plan), cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Crawler QA export initialization failed.");
            }
        }

        public Task OnAttemptCompletedAsync(
            CrawlPlan plan,
            CrawlAttempt attempt,
            CrawlParseResult parseResult,
            CancellationToken cancellationToken)
        {
            return WriteQaAttemptAsync(plan, attempt, parseResult, cancellationToken);
        }

        public async Task EndRunAsync(
            CrawlPlan plan,
            IReadOnlyDictionary<(Shop Shop, string Link), CrawlParseResult> crawlResults,
            IReadOnlyDictionary<Shop, CrawlRunSummary> summaries,
            CancellationToken cancellationToken)
        {
            var attempts = plan.Attempts
                .Where(a => a.RobotSheetContext != null)
                .Select(a => a.RobotSheetContext!)
                .ToList();

            if (attempts.Count == 0)
            {
                return;
            }

            var attemptResults = BuildAttemptResults(attempts, crawlResults);

            // Build and log statistics (R5)
            var runStatistics = BuildAttemptStatistics(attemptResults);
            LogRunSummary(runStatistics);

            if (plan.Request.UseDb)
            {
                var activeMappings = attempts
                    .Select(a => a.Mapping)
                    .Where(m => m.Profile?.IsActive == true)
                    .DistinctBy(m => m.Shop)
                    .ToList();

                await PersistCrawlerRunsAsync(
                    plan.Request,
                    activeMappings,
                    crawlResults,
                    summaries,
                    cancellationToken);

                var canonicalRows = BuildCanonicalRows(attemptResults);
                await _pricePersister.UpsertAsync(canonicalRows, cancellationToken);

                // Update persistence counts
                runStatistics.PersistedTotal = canonicalRows.Count;
                runStatistics.PersistedWithPrice = canonicalRows.Count(r => r.Price.HasValue && r.Price > 0);
                runStatistics.PersistedStatusOk = canonicalRows.Count(r => r.Status == "OK");

                // === NEW SCHEMA (dual-write) ===
                if (_featureFlags.EnableNewSchemaPersistence)
                {
                    await PersistToNewSchemaAsync(attemptResults, cancellationToken);
                }
            }

            await SafeQaWriteAsync(summaries, cancellationToken);
        }

        private static CrawlRequest BuildQaRequest(CrawlPlan plan)
        {
            var max = plan.Request.Max > 0 ? plan.Request.Max : plan.Attempts.Count;
            return new CrawlRequest
            {
                Shop = plan.Request.ShopFilter ?? Shop.SnappShop,
                Source = CrawlSource.Live,
                Max = max,
                UseDb = plan.Request.UseDb,
                OutputPath = plan.Request.OutputPath,
                RunKey = plan.Request.RunKey,
                Environment = plan.Request.Environment,
                RunId = plan.Request.RunId,
                CorrelationId = plan.Request.CorrelationId,
                IsSmokeRun = plan.Request.IsSmokeRun
            };
        }

        private List<AttemptResult> BuildAttemptResults(
            IReadOnlyList<RobotSheetAttemptContext> attempts,
            IReadOnlyDictionary<(Shop Shop, string Link), CrawlParseResult> crawlResults)
        {
            var results = new List<AttemptResult>(attempts.Count);

            foreach (var attempt in attempts)
            {
                AttemptStatus status;
                DateTimeOffset capturedAt;
                string? evidenceHash = null;

                if (attempt.IsDuplicate && attempt.CanonicalAttemptIndex.HasValue && attempt.CanonicalAttemptIndex.Value < results.Count)
                {
                    var canonical = results[attempt.CanonicalAttemptIndex.Value];
                    status = new AttemptStatus(
                        canonical.Status.Price,
                        DuplicateSkippedStatusCode,
                        null,
                        canonical.Status.SelectedProduct,
                        canonical.Status.ColorForKey);
                    capturedAt = canonical.LastCrawledAtUtc;
                    evidenceHash = canonical.EvidenceHash;
                }
                else if (attempt.IsDuplicate)
                {
                    status = CreateStaticStatus(attempt, DuplicateSkippedStatusCode, "canonical-missing");
                    capturedAt = DateTimeOffset.UtcNow;
                }
                else if (!attempt.ShouldCrawl)
                {
                    status = CreateStaticStatus(attempt, "NOT_FOUND", "warranty-missing");
                    capturedAt = DateTimeOffset.UtcNow;
                }
                else if (attempt.Mapping.Profile == null || !attempt.Mapping.Profile.IsActive)
                {
                    status = CreateStaticStatus(attempt, "NOT_SUPPORTED", null);
                    capturedAt = DateTimeOffset.UtcNow;
                }
                else if (!crawlResults.TryGetValue((attempt.Mapping.Shop, attempt.NormalizedLink), out var parseResult))
                {
                    status = CreateStaticStatus(attempt, "NOT_FOUND", "not-crawled");
                    capturedAt = DateTimeOffset.UtcNow;
                }
                else
                {
                    status = BuildStatusForAttempt(attempt, parseResult);
                    capturedAt = EnsureUtc(parseResult.FetchResult.CapturedAtUtc);
                    evidenceHash = parseResult.FetchResult.RawHash;
                }

                results.Add(new AttemptResult(attempt, status, capturedAt, evidenceHash));
            }

            return results;
        }

        private List<CrawlerQaRow> BuildQaRows(IReadOnlyList<AttemptResult> attemptResults)
        {
            var qaRows = new List<CrawlerQaRow>(attemptResults.Count);

            foreach (var result in attemptResults)
            {
                qaRows.Add(new CrawlerQaRow
                {
                    SnappshopId = (result.Attempt.Row.SnappShopId ?? string.Empty).Trim(),
                    Hsin = (result.Attempt.Row.TapsiShopHsin ?? string.Empty).Trim(),
                    SupplierName = ResolveSupplierDisplayName(result.Attempt),
                    Link = result.Attempt.NormalizedLink ?? result.Attempt.OriginalLink ?? string.Empty,
                    Color = string.IsNullOrWhiteSpace(result.Attempt.SupplierColorRaw)
                        ? result.Status.ColorForKey ?? string.Empty
                        : result.Attempt.SupplierColorRaw,
                    Warranty = FormatWarrantyMonths(result.Attempt.Warranty.WarrantyMonths),
                    Price = result.Status.Price,
                    LastCrawledAtUtc = result.LastCrawledAtUtc,
                    StatusOrError = ComposeStatusText(result.Status)
                });
            }

            return qaRows;
        }

        private List<SupplierOfferPriceUpsert> BuildCanonicalRows(IReadOnlyList<AttemptResult> attemptResults)
        {
            var rows = new List<SupplierOfferPriceUpsert>(attemptResults.Count);

            foreach (var result in attemptResults)
            {
                var attempt = result.Attempt;
                var status = result.Status;
                rows.Add(new SupplierOfferPriceUpsert(
                    ResolveSupplierDisplayName(attempt),
                    attempt.NormalizedLink ?? attempt.OriginalLink,
                    ColorKeyNormalizer.Normalize(status.ColorForKey ?? attempt.SupplierColorRaw),
                    attempt.Warranty.WarrantyMonths,
                    status.Price,
                    status.SelectedProduct?.PriceUnit,
                    result.LastCrawledAtUtc,
                    status.StatusCode,
                    status.Detail,
                    result.EvidenceHash));
            }

            return rows;
        }

        private async Task PersistCrawlerRunsAsync(
            CrawlRunRequest baseRequest,
            List<ShopMapping> mappings,
            IReadOnlyDictionary<(Shop Shop, string Link), CrawlParseResult> crawlResults,
            IReadOnlyDictionary<Shop, CrawlRunSummary> summaries,
            CancellationToken cancellationToken)
        {
            foreach (var mapping in mappings)
            {
                var request = new CrawlRequest
                {
                    Shop = mapping.Shop,
                    Source = baseRequest.Source,
                    Max = baseRequest.Max,
                    Variants = baseRequest.Variants,
                    UseDb = baseRequest.UseDb,
                    RunKey = baseRequest.RunKey,
                    Environment = baseRequest.Environment,
                    RunId = baseRequest.RunId,
                    CorrelationId = baseRequest.CorrelationId,
                    IsSmokeRun = baseRequest.IsSmokeRun
                };

                var run = await _crawlRepository.StartRunAsync(request, cancellationToken);
                _runs[mapping.Shop] = run;
            }

            foreach (var entry in crawlResults)
            {
                var shop = entry.Key.Shop;
                if (!_runs.TryGetValue(shop, out var run))
                {
                    continue;
                }

                var parseResult = entry.Value;
                await _crawlRepository.UpsertPageAsync(run, parseResult.FetchResult, parseResult, cancellationToken);

                foreach (var product in parseResult.Products)
                {
                    var offer = _normalizer.Normalize(parseResult, product);
                    await _crawlRepository.UpsertItemAsync(run, parseResult.FetchResult, offer, cancellationToken);
                }
            }

            foreach (var mapping in mappings)
            {
                if (!_runs.TryGetValue(mapping.Shop, out var run))
                {
                    continue;
                }

                summaries.TryGetValue(mapping.Shop, out var summary);
                summary ??= new CrawlRunSummary();
                await _crawlRepository.CompleteRunAsync(run, summary, cancellationToken);
            }
        }

        private async Task PersistToNewSchemaAsync(
            IReadOnlyList<AttemptResult> attemptResults,
            CancellationToken cancellationToken)
        {
            try
            {
                var inputs = new List<NewSchemaInput>();

                foreach (var result in attemptResults)
                {
                    var attempt = result.Attempt;
                    if (attempt.Mapping.Profile == null || !attempt.Mapping.Profile.IsActive)
                        continue;

                    var url = attempt.NormalizedLink ?? attempt.OriginalLink;
                    if (string.IsNullOrWhiteSpace(url))
                        continue;

                    _runs.TryGetValue(attempt.Mapping.Shop, out var run);

                    var product = result.Status.SelectedProduct;
                    var colorKey = ColorKeyNormalizer.Normalize(
                        result.Status.ColorForKey ?? attempt.SupplierColorRaw);

                    inputs.Add(new NewSchemaInput
                    {
                        Shop = attempt.Mapping.Shop,
                        SupplierUrl = url,
                        ColorKey = colorKey,
                        ColorDisplay = result.Status.ColorForKey ?? attempt.SupplierColorRaw,
                        WarrantyMonths = attempt.Warranty.WarrantyMonths,
                        WarrantyDisplay = attempt.Warranty.WarrantyTitle,
                        Price = result.Status.Price,
                        PriceWithDiscount = product?.PriceWithDiscount,
                        Currency = product?.PriceUnit,
                        StatusCode = result.Status.StatusCode,
                        StatusDetail = result.Status.Detail,
                        StockStatus = product?.Status ?? (result.Status.Price.HasValue ? "InStock" : "Unknown"),
                        Title = product?.Name,
                        TitleEn = product?.EnName,
                        Brand = product?.Brand,
                        Category = product?.Category,
                        Seller = product?.Seller,
                        VendorKey = (attempt.Row.SnappShopId ?? string.Empty).Trim(),
                        EvidenceHash = result.EvidenceHash,
                        CapturedAtUtc = result.LastCrawledAtUtc,
                        CrawlerRunId = run?.Id ?? Guid.Empty
                    });
                }

                if (inputs.Count > 0)
                {
                    await _newSchemaPersister.PersistBatchAsync(inputs, cancellationToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "New schema dual-write failed — old schema writes already succeeded");
            }
        }

        private AttemptStatus BuildStatusForAttempt(
            RobotSheetAttemptContext attempt,
            CrawlParseResult parseResult)
        {
            if (!parseResult.FetchResult.IsSuccess)
            {
                var fetchStatus = BuildFetchStatus(parseResult.FetchResult);
                return new AttemptStatus(
                    null,
                    fetchStatus.Code,
                    fetchStatus.Detail,
                    null,
                    ResolveColorForKey(attempt, null));
            }

            if (!parseResult.IsSuccess)
            {
                return new AttemptStatus(
                    null,
                    "PARSE_FAILED",
                    ExtractWarningDetail(parseResult.Warnings),
                    null,
                    ResolveColorForKey(attempt, null));
            }

            var selection = _priceSelector.Select(
                attempt.Mapping.Shop,
                attempt.SnappColor,
                attempt.RequestedColor,
                attempt.SupplierColorProvided,
                attempt.Warranty.WarrantyTitle,
                attempt.Warranty.WarrantyMonths,
                attempt.SupplierPartNumber,
                parseResult.Products);

            _logger.LogDebug(
                "SupplierPriceSelection Shop={Shop} Url={Url} VariantMatchStatus={VariantMatchStatus} StatusCode={StatusCode} Detail={Detail}",
                attempt.Mapping.Shop,
                attempt.NormalizedLink ?? attempt.OriginalLink ?? string.Empty,
                selection.VariantMatchStatus,
                selection.StatusCode,
                selection.Detail ?? string.Empty);

            var colorForKey = ResolveColorForKey(attempt, selection.SelectedProduct?.Color);

            if (selection.StatusCode == "OK")
            {
                return new AttemptStatus(selection.Price, selection.StatusCode, selection.Detail, selection.SelectedProduct, colorForKey, selection.ColorMatchType);
            }

            return new AttemptStatus(
                null,
                selection.StatusCode,
                selection.Detail,
                selection.SelectedProduct,
                colorForKey,
                selection.ColorMatchType);
        }

        private static (string Code, string? Detail) BuildFetchStatus(CrawlFetchResult fetchResult)
        {
            if (fetchResult.ErrorType == CrawlErrorType.Http && fetchResult.HttpStatusCode.HasValue)
            {
                return ($"HTTP_{fetchResult.HttpStatusCode.Value}", fetchResult.ErrorMessage);
            }

            return fetchResult.ErrorType switch
            {
                CrawlErrorType.Timeout => ("TIMEOUT", fetchResult.ErrorMessage),
                CrawlErrorType.Blocked => ("BLOCKED", fetchResult.ErrorMessage),
                CrawlErrorType.Network => ("NETWORK", fetchResult.ErrorMessage),
                CrawlErrorType.Parse => ("PARSE_FAILED", fetchResult.ErrorMessage),
                CrawlErrorType.Unknown => ("UNKNOWN", fetchResult.ErrorMessage),
                _ => ("UNKNOWN", fetchResult.ErrorMessage)
            };
        }

        private static AttemptStatus CreateStaticStatus(RobotSheetAttemptContext attempt, string statusCode, string? detail)
        {
            var colorKey = ResolveColorForKey(attempt, null);
            return new AttemptStatus(null, statusCode, detail, null, colorKey);
        }

        private static string ComposeStatusText(AttemptStatus status)
        {
            if (string.IsNullOrWhiteSpace(status.Detail))
            {
                return status.StatusCode;
            }

            return $"{status.StatusCode}: {TrimDetail(status.Detail)}";
        }

        private static string FormatWarrantyMonths(int? warrantyMonths)
        {
            return warrantyMonths.HasValue
                ? warrantyMonths.Value.ToString(CultureInfo.InvariantCulture)
                : string.Empty;
        }

        private static string TrimDetail(string? detail)
        {
            if (string.IsNullOrWhiteSpace(detail))
            {
                return string.Empty;
            }

            var cleaned = detail.Replace("\r", " ").Replace("\n", " ").Trim();
            return cleaned.Length <= 256 ? cleaned : cleaned[..256];
        }

        private static string ResolveSupplierDisplayName(RobotSheetAttemptContext attempt)
        {
            if (attempt.Mapping.Profile != null)
            {
                return attempt.Mapping.Shop.ToString();
            }

            if (attempt.Supplier.Shop.HasValue)
            {
                return attempt.Supplier.Shop.Value.ToString();
            }

            if (!string.IsNullOrWhiteSpace(attempt.Supplier.SupplierKey))
            {
                return attempt.Supplier.SupplierKey;
            }

            return attempt.Supplier.SupplierName;
        }

        private static string? ExtractWarningDetail(IReadOnlyList<string> warnings)
        {
            if (warnings == null || warnings.Count == 0)
            {
                return null;
            }

            return warnings[0];
        }

        private static string ResolveColorForKey(RobotSheetAttemptContext attempt, string? matchedColor)
        {
            if (!string.IsNullOrWhiteSpace(matchedColor))
            {
                return matchedColor!;
            }

            if (attempt.SupplierColorProvided && !string.IsNullOrWhiteSpace(attempt.RequestedColor))
            {
                return attempt.RequestedColor;
            }

            if (!string.IsNullOrWhiteSpace(attempt.SnappColor))
            {
                return attempt.SnappColor;
            }

            return attempt.RequestedColor;
        }

        private async Task SafeQaWriteAsync(
            IReadOnlyDictionary<Shop, CrawlRunSummary> summaries,
            CancellationToken cancellationToken)
        {
            try
            {
                var aggregate = new CrawlRunSummary
                {
                    TotalPages = summaries.Values.Sum(s => s.TotalPages),
                    SuccessCount = summaries.Values.Sum(s => s.SuccessCount),
                    FailureCount = summaries.Values.Sum(s => s.FailureCount)
                };
                await _qaExporter.EndRunAsync(aggregate, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Crawler QA export finalization failed.");
            }
        }

        private async Task WriteQaAttemptAsync(
            CrawlPlan plan,
            CrawlAttempt attempt,
            CrawlParseResult parseResult,
            CancellationToken cancellationToken)
        {
            var record = CrawlersQaRecordBuilder.Build(plan, attempt, parseResult);
            try
            {
                await _qaExporter.WriteCrawlersQaRowAsync(record, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Crawler QA export failed for attempt.");
            }
        }

        private static DateTimeOffset EnsureUtc(DateTime timestamp)
            => DateTimeUtcConverter.EnsureUtc(timestamp);

        private sealed record AttemptStatus(
            decimal? Price,
            string StatusCode,
            string? Detail,
            ProductShopViewModel? SelectedProduct,
            string? ColorForKey,
            ColorMatchType ColorMatchType = ColorMatchType.NoMatch);

        private sealed record AttemptResult(
            RobotSheetAttemptContext Attempt,
            AttemptStatus Status,
            DateTimeOffset LastCrawledAtUtc,
            string? EvidenceHash);

        /// <summary>
        /// Build statistics summary from attempt results.
        /// </summary>
        private CrawlRunSummary BuildAttemptStatistics(IReadOnlyList<AttemptResult> attemptResults)
        {
            var summary = new CrawlRunSummary
            {
                TotalAttempts = attemptResults.Count
            };

            foreach (var result in attemptResults)
            {
                var statusCode = result.Status.StatusCode;

                switch (statusCode)
                {
                    case "OK":
                        summary.OkCount++;
                        summary.IncrementColorMatch(result.Status.ColorMatchType);
                        break;
                    case DuplicateSkippedStatusCode:
                        summary.DuplicateSkippedCount++;
                        break;
                    case "NOT_SUPPORTED":
                        summary.NotSupportedCount++;
                        break;
                    case "PARSE_FAILED":
                        summary.ParseFailedCount++;
                        break;
                    case "OUT_OF_STOCK":
                        summary.OutOfStockCount++;
                        break;
                    case "NOT_FOUND":
                        if (result.Status.Detail?.Contains("color", StringComparison.OrdinalIgnoreCase) == true)
                        {
                            summary.NotFoundColorCount++;
                        }
                        else
                        {
                            summary.NotFoundOtherCount++;
                        }
                        break;
                    default:
                        // HTTP errors, TIMEOUT, BLOCKED, etc.
                        summary.FailureCount++;
                        break;
                }

                // Track persistence statistics
                if (result.Status.Price.HasValue && result.Status.Price > 0)
                {
                    summary.PersistedWithPrice++;
                }
                if (statusCode == "OK")
                {
                    summary.PersistedStatusOk++;
                }
            }

            summary.PersistedTotal = attemptResults.Count;
            return summary;
        }

        /// <summary>
        /// Log summary statistics to console and structured logging.
        /// </summary>
        private void LogRunSummary(CrawlRunSummary summary)
        {
            _logger.LogWarning("=== CRAWLER RUN SUMMARY ===");
            _logger.LogWarning("Total attempts: {Total}", summary.TotalAttempts);
            _logger.LogWarning("Status breakdown:");
            _logger.LogWarning("  - OK: {Ok}", summary.OkCount);
            _logger.LogWarning("  - NOT_FOUND (color): {NotFoundColor}", summary.NotFoundColorCount);
            _logger.LogWarning("  - NOT_FOUND (other): {NotFoundOther}", summary.NotFoundOtherCount);
            _logger.LogWarning("  - PARSE_FAILED: {ParseFailed}", summary.ParseFailedCount);
            _logger.LogWarning("  - OUT_OF_STOCK: {OutOfStock}", summary.OutOfStockCount);
            _logger.LogWarning("  - DUPLICATE_SKIPPED: {DuplicateSkipped}", summary.DuplicateSkippedCount);
            _logger.LogWarning("  - NOT_SUPPORTED: {NotSupported}", summary.NotSupportedCount);
            _logger.LogWarning("Color match breakdown:");
            _logger.LogWarning("  - Canonical: {Canonical}", summary.MatchedByCanonical);
            _logger.LogWarning("  - Alias: {Alias}", summary.MatchedByAlias);
            _logger.LogWarning("  - Contains: {Contains}", summary.MatchedByContains);
            _logger.LogWarning("  - TokenOverlap: {TokenOverlap}", summary.MatchedByTokenOverlap);
            _logger.LogWarning("  - Fallback: {Fallback}", summary.MatchedByFallback);
            _logger.LogWarning("Persistence:");
            _logger.LogWarning("  - Total persisted: {Total}", summary.PersistedTotal);
            _logger.LogWarning("  - With price > 0: {WithPrice}", summary.PersistedWithPrice);
            _logger.LogWarning("  - Status = OK: {StatusOk}", summary.PersistedStatusOk);
            _logger.LogWarning("=== END SUMMARY ===");
        }
    }
}
