using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Application.Persistence;
using Crawler.Core;
using Crawler.Providers;
using Domains.Enums;
using Domains.Models.Calculator;
using Domains.Models.Crawler;
using Domains.ViewModels;
using GiliX.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Configuration;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Infrastructure;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Persistence;

namespace VWare.Crawler.Service.Orchestration
{
    public sealed class RobotSheetCrawler
    {
        private const string DuplicateSkippedStatusCode = "DUPLICATE_SKIPPED";
        private static readonly Regex WarrantyMonthsRegex = new(@"\d+", RegexOptions.Compiled);
        private readonly CrawlerServiceSettings _crawlerSettings;
        private readonly IOptionsMonitor<SettingsModel> _settingsMonitor;
        private readonly GoogleSheetRobotDataModelReader _dataReader;
        private readonly ShopMappingResolver _mappingResolver;
        private readonly ShopThrottle _throttle;
        private readonly INormalizer _normalizer;
        private readonly ICrawlRepository _crawlRepository;
        private readonly ApplicationDbContext _dbContext;
        private readonly SupplierOfferPricePersister _pricePersister;
        private readonly SupplierPriceSelector _priceSelector;
        private readonly ICrawlerQaExporter _qaExporter;
        private readonly ISnappShopWarrantyResolver _warrantyResolver;
        private readonly SnappShopWarrantyOptions _warrantyOptions;
        private readonly ILogger<RobotSheetCrawler> _logger;

        public RobotSheetCrawler(
            CrawlerServiceSettings crawlerSettings,
            IOptionsMonitor<SettingsModel> settingsMonitor,
            GoogleSheetRobotDataModelReader dataReader,
            ShopMappingResolver mappingResolver,
            ShopThrottle throttle,
            INormalizer normalizer,
            ICrawlRepository crawlRepository,
            ApplicationDbContext dbContext,
            SupplierOfferPricePersister pricePersister,
            SupplierPriceSelector priceSelector,
            ICrawlerQaExporter qaExporter,
            ISnappShopWarrantyResolver warrantyResolver,
            IOptions<SnappShopWarrantyOptions> warrantyOptions,
            ILogger<RobotSheetCrawler> logger)
        {
            _crawlerSettings = crawlerSettings;
            _settingsMonitor = settingsMonitor;
            _dataReader = dataReader;
            _mappingResolver = mappingResolver;
            _throttle = throttle;
            _normalizer = normalizer;
            _crawlRepository = crawlRepository;
            _dbContext = dbContext;
            _pricePersister = pricePersister;
            _priceSelector = priceSelector;
            _qaExporter = qaExporter;
            _warrantyResolver = warrantyResolver;
            _warrantyOptions = warrantyOptions.Value ?? new SnappShopWarrantyOptions();
            _logger = logger;
        }

        public async Task RunAsync(RobotSheetRunRequest request, CancellationToken cancellationToken)
        {
            var settings = _settingsMonitor.CurrentValue;
            if (settings == null)
            {
                _logger.LogError("SettingsModel is not configured; aborting run.");
                return;
            }

            var runWatch = Stopwatch.StartNew();
            var dataModel = await _dataReader.ReadAsync(settings, cancellationToken);
            if (dataModel == null)
            {
                _logger.LogWarning("No data loaded from Robot sheet. Aborting run.");
                return;
            }

            var eligibleRows = dataModel.EligibleRows;
            if (request.MaxRows.HasValue && request.MaxRows.Value > 0)
            {
                eligibleRows = eligibleRows.Take(request.MaxRows.Value).ToList();
            }

            if (eligibleRows.Count == 0)
            {
                _logger.LogWarning("No rows eligible for crawling after filtering.");
                return;
            }

            var rowContexts = await BuildRowContextsAsync(eligibleRows, cancellationToken);
            var mappings = _mappingResolver.Build(settings, dataModel.Schema);
            var activeMappings = mappings.Values
                .Where(m => m.Creator != null && m.Creator.IsActive)
                .Where(m => !request.ShopFilter.HasValue || m.Shop == request.ShopFilter.Value)
                .ToList();

            if (activeMappings.Count == 0)
            {
                _logger.LogWarning("No active shop mappings found for crawling.");
                return;
            }

            var crawlRequest = new CrawlRequest
            {
                Shop = request.ShopFilter ?? Shop.SnappShop,
                Source = CrawlSource.Live,
                Max = request.MaxRows ?? eligibleRows.Count,
                UseDb = request.UseDb,
                OutputPath = request.OutputPath,
                RunKey = request.RunKey
            };

            await SafeQaBeginAsync(crawlRequest, cancellationToken);

            var attempts = BuildSupplierAttempts(rowContexts, dataModel.Schema, mappings, request.ShopFilter);
            if (attempts.Count == 0)
            {
                _logger.LogWarning("No supplier attempts discovered for eligible rows.");
            }

            var dedupSummary = ApplyAttemptDeduplication(attempts);
            var runnableAttempts = attempts.Count(a => a.ShouldCrawl && a.Mapping?.Creator?.IsActive == true && !a.IsDuplicate);
            var shopFilterLabel = request.ShopFilter?.ToString() ?? "All";
            _logger.LogInformation(
                "Supplier attempts discovered. EligibleRows={EligibleRows} Attempts={AttemptCount} Runnable={RunnableCount} UniqueKeys={UniqueKeys} DuplicatesSkipped={DuplicateCount} ShopFilter={ShopFilter}.",
                eligibleRows.Count,
                attempts.Count,
                runnableAttempts,
                dedupSummary.UniqueKeyCount,
                dedupSummary.DuplicateCount,
                shopFilterLabel);

            var crawlResults = new ConcurrentDictionary<(Shop Shop, string Link), CrawlParseResult>();
            var shopSummaries = new ConcurrentDictionary<Shop, CrawlRunSummary>();

            foreach (var mapping in activeMappings)
            {
                var shopAttempts = attempts
                    .Where(a => a.Mapping?.Shop == mapping.Shop && a.ShouldCrawl)
                    .ToList();
                if (shopAttempts.Count == 0)
                {
                    continue;
                }

                _logger.LogInformation(
                    "Starting crawl for {Shop}. Attempts={AttemptCount}.",
                    mapping.Shop,
                    shopAttempts.Count);

                cancellationToken.ThrowIfCancellationRequested();
                await CrawlShopAsync(mapping, shopAttempts, crawlResults, shopSummaries, cancellationToken);
            }

            var attemptResults = BuildAttemptResults(attempts, crawlResults);

            if (request.UseDb)
            {
                await PersistCrawlerRunsAsync(
                    crawlRequest,
                    activeMappings,
                    crawlResults,
                    shopSummaries,
                    cancellationToken);

                var canonicalRows = BuildCanonicalRows(attemptResults);
                await _pricePersister.UpsertAsync(canonicalRows, cancellationToken);
            }

            var qaRows = BuildQaRows(attemptResults);
            await SafeQaWriteAsync(qaRows, shopSummaries, cancellationToken);

            runWatch.Stop();
            var aggregateSummary = new CrawlRunSummary
            {
                TotalPages = shopSummaries.Values.Sum(s => s.TotalPages),
                SuccessCount = shopSummaries.Values.Sum(s => s.SuccessCount),
                FailureCount = shopSummaries.Values.Sum(s => s.FailureCount)
            };
            var outcomeSummary = SummarizeCrawlResults(crawlResults);

            _logger.LogInformation(
                "Robot sheet crawl run completed. EligibleRows={EligibleRows} Attempts={AttemptCount} Runnable={RunnableCount} DuplicatesSkipped={DuplicateCount} UniqueAttempts={UniqueAttempts} Ok={Ok} Failed={Failed} Timeout={Timeout} CrawledPages={CrawledPages} Success={Success} FailedPages={FailedPages} Duration={Duration}.",
                eligibleRows.Count,
                attempts.Count,
                runnableAttempts,
                dedupSummary.DuplicateCount,
                outcomeSummary.Total,
                outcomeSummary.Ok,
                outcomeSummary.Failed,
                outcomeSummary.Timeout,
                aggregateSummary.TotalPages,
                aggregateSummary.SuccessCount,
                aggregateSummary.FailureCount,
                runWatch.Elapsed);
        }

        private async Task<List<RowContext>> BuildRowContextsAsync(
            IReadOnlyList<RobotDataModelRow> rows,
            CancellationToken cancellationToken)
        {
            var contexts = new List<RowContext>(rows.Count);
            foreach (var row in rows)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var warranty = await ResolveWarrantyAsync(row, cancellationToken);
                contexts.Add(new RowContext(row, warranty));
            }

            return contexts;
        }

        private async Task<WarrantyResolution> ResolveWarrantyAsync(
            RobotDataModelRow row,
            CancellationToken cancellationToken)
        {
            var sheetMonths = ExtractWarrantyMonths(row.SnappShopGuarantee);
            if (sheetMonths.HasValue)
            {
                var resolution = new WarrantyResolution(
                    row.SnappShopGuarantee,
                    sheetMonths,
                    "sheet",
                    null);

                if (_warrantyOptions.ValidateWithApi)
                {
                    var validation = await _warrantyResolver.ResolveAsync(
                        row.SnappShopId,
                        row.SnappShopLink,
                        row.SnappShopColor,
                        allowApiFallback: true,
                        cancellationToken);

                    if (validation.WarrantyMonths.HasValue &&
                        validation.WarrantyMonths.Value != sheetMonths.Value)
                    {
                        _logger.LogWarning(
                            "Sheet warranty ({SheetMonths}) differs from SnappShop ({ResolverMonths}) for SnappShopId={SnappShopId}.",
                            sheetMonths,
                            validation.WarrantyMonths,
                            row.SnappShopId);
                    }
                }

                return resolution;
            }

            if (!_warrantyOptions.AllowApiFallbackWhenSheetMissing)
            {
                return new WarrantyResolution(
                    row.SnappShopGuarantee,
                    null,
                    "sheet",
                    "warranty-missing",
                    ShouldCrawl: false);
            }

            var warranty = await _warrantyResolver.ResolveAsync(
                row.SnappShopId,
                row.SnappShopLink,
                row.SnappShopColor,
                allowApiFallback: _warrantyOptions.AllowApiFallbackWhenSheetMissing,
                cancellationToken);

            if (!warranty.WarrantyMonths.HasValue)
            {
                return warranty with { ShouldCrawl = false };
            }

            return warranty;
        }

        private List<SupplierAttempt> BuildSupplierAttempts(
            IReadOnlyList<RowContext> rows,
            RobotDataModelSchema schema,
            IReadOnlyDictionary<Shop, ShopMapping> mappings,
            Shop? shopFilter)
        {
            var attempts = new List<SupplierAttempt>();

            foreach (var context in rows)
            {
                foreach (var supplier in schema.SupplierColumns)
                {
                    if (shopFilter.HasValue &&
                        (!supplier.Shop.HasValue || supplier.Shop.Value != shopFilter.Value))
                    {
                        continue;
                    }

                    var rawLink = context.Row.GetSupplierLink(supplier);
                    if (string.IsNullOrWhiteSpace(rawLink))
                    {
                        continue;
                    }

                    var normalizedLink = NormalizeLinkForShop(supplier.Shop, rawLink);
                    if (string.IsNullOrWhiteSpace(normalizedLink))
                    {
                        continue;
                    }

                    var supplierColor = context.Row.GetSupplierColor(supplier);
                    var hasSupplierColor = !string.IsNullOrWhiteSpace(supplierColor);
                    var supplierColorRaw = hasSupplierColor ? supplierColor!.Trim() : string.Empty;
                    var requestedColor = hasSupplierColor
                        ? supplierColorRaw
                        : context.Row.SnappShopColor ?? string.Empty;

                    var snappColor = context.Row.SnappShopColor ?? string.Empty;
                    string? supplierPartNumber = null; // Placeholder until part-number columns are wired.

                    ShopMapping? mapping = null;
                    if (supplier.Shop.HasValue && mappings.TryGetValue(supplier.Shop.Value, out var resolved))
                    {
                        mapping = resolved;
                    }

                    attempts.Add(new SupplierAttempt(
                        context.Row,
                        supplier,
                        mapping,
                        rawLink.Trim(),
                        normalizedLink,
                        requestedColor ?? string.Empty,
                        hasSupplierColor,
                        supplierColorRaw,
                        snappColor,
                        supplierPartNumber,
                        context.Warranty,
                        context.Warranty.ShouldCrawl));
                }
            }

            return attempts;
        }

        private AttemptDeduplicationSummary ApplyAttemptDeduplication(List<SupplierAttempt> attempts)
        {
            var duplicates = 0;
            var keys = new Dictionary<SupplierAttemptDedupeKey, int>();

            for (var i = 0; i < attempts.Count; i++)
            {
                var attempt = attempts[i];
                if (!IsDedupCandidate(attempt))
                {
                    continue;
                }

                var key = new SupplierAttemptDedupeKey(
                    attempt.Mapping!.Shop,
                    attempt.NormalizedLink,
                    attempt.SupplierColorRaw);

                if (keys.TryGetValue(key, out var canonicalIndex))
                {
                    attempts[i] = attempt with
                    {
                        IsDuplicate = true,
                        CanonicalAttemptIndex = canonicalIndex,
                        ShouldCrawl = false
                    };
                    duplicates++;
                }
                else
                {
                    keys[key] = i;
                }
            }

            return new AttemptDeduplicationSummary(duplicates, keys.Count);
        }

        private static bool IsDedupCandidate(SupplierAttempt attempt)
        {
            return attempt.ShouldCrawl &&
                   attempt.Mapping?.Creator != null &&
                   attempt.Mapping.Creator.IsActive &&
                   !string.IsNullOrWhiteSpace(attempt.NormalizedLink);
        }

        private List<AttemptResult> BuildAttemptResults(
            IReadOnlyList<SupplierAttempt> attempts,
            ConcurrentDictionary<(Shop Shop, string Link), CrawlParseResult> crawlResults)
        {
            var results = new List<AttemptResult>(attempts.Count);

            foreach (var attempt in attempts)
            {
                AttemptStatus status;
                DateTimeOffset capturedAt;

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
                else if (attempt.Mapping == null || attempt.Mapping.Creator == null || !attempt.Mapping.Creator.IsActive)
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
                }

                results.Add(new AttemptResult(attempt, status, capturedAt));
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
                    SupplierName = ResolveSupplierDisplayName(result.Attempt),
                    Link = result.Attempt.OriginalLink,
                    Color = result.Attempt.RequestedColor,
                    Warranty = result.Attempt.Warranty.WarrantyTitle ?? result.Attempt.Row.SnappShopGuarantee ?? string.Empty,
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
                if (attempt.IsDuplicate)
                {
                    continue;
                }
                var supplierName = ResolveSupplierDisplayName(attempt);
                var normalizedLink = attempt.NormalizedLink;
                var statusDetail = string.IsNullOrWhiteSpace(result.Status.Detail)
                    ? null
                    : TrimDetail(result.Status.Detail);

                rows.Add(new SupplierOfferPriceUpsert(
                    supplierName,
                    normalizedLink,
                    result.Status.ColorForKey,
                    attempt.Warranty.WarrantyMonths,
                    result.Status.Price,
                    result.Status.SelectedProduct?.PriceUnit,
                    result.LastCrawledAtUtc,
                    result.Status.StatusCode,
                    statusDetail,
                    null));
            }

            return rows;
        }

        private static CrawlOutcomeSummary SummarizeCrawlResults(
            ConcurrentDictionary<(Shop Shop, string Link), CrawlParseResult> crawlResults)
        {
            var ok = 0;
            var failed = 0;
            var timeout = 0;

            foreach (var result in crawlResults.Values)
            {
                if (result.FetchResult.ErrorType == CrawlErrorType.Timeout)
                {
                    timeout++;
                    continue;
                }

                if (result.FetchResult.IsSuccess && result.IsSuccess)
                {
                    ok++;
                }
                else
                {
                    failed++;
                }
            }

            return new CrawlOutcomeSummary(crawlResults.Count, ok, failed, timeout);
        }

        private static int? ExtractWarrantyMonths(string? warranty)
        {
            if (string.IsNullOrWhiteSpace(warranty))
            {
                return null;
            }

            var normalized = warranty.PersianToEnglish();
            var match = WarrantyMonthsRegex.Match(normalized);
            if (match.Success && int.TryParse(match.Value, out var months) && months > 0)
            {
                return months;
            }

            return null;
        }

        private sealed record RowContext(RobotDataModelRow Row, WarrantyResolution Warranty);

        private sealed record SupplierAttempt(
            RobotDataModelRow Row,
            SupplierColumnDefinition Supplier,
            ShopMapping? Mapping,
            string OriginalLink,
            string NormalizedLink,
            string RequestedColor,
            bool SupplierColorProvided,
            string SupplierColorRaw,
            string SnappColor,
            string? SupplierPartNumber,
            WarrantyResolution Warranty,
            bool ShouldCrawl,
            bool IsDuplicate = false,
            int? CanonicalAttemptIndex = null);

        private sealed record AttemptStatus(
            decimal? Price,
            string StatusCode,
            string? Detail,
            ProductShopViewModel? SelectedProduct,
            string ColorForKey);

        private sealed record AttemptResult(
            SupplierAttempt Attempt,
            AttemptStatus Status,
            DateTimeOffset LastCrawledAtUtc);

        private sealed record AttemptDeduplicationSummary(int DuplicateCount, int UniqueKeyCount);

        private sealed record CrawlAttemptContext(string Link, SupplierAttempt Attempt);

        private sealed record CrawlOutcomeSummary(int Total, int Ok, int Failed, int Timeout);

        private async Task CrawlShopAsync(
            ShopMapping mapping,
            List<SupplierAttempt> attempts,
            ConcurrentDictionary<(Shop Shop, string Link), CrawlParseResult> crawlResults,
            ConcurrentDictionary<Shop, CrawlRunSummary> shopSummaries,
            CancellationToken cancellationToken)
        {
            var shop = mapping.Shop;
            var creator = mapping.Creator!;
            var linkContexts = attempts
                .GroupBy(a => a.NormalizedLink, StringComparer.OrdinalIgnoreCase)
                .Select(g => new CrawlAttemptContext(g.Key, g.First()))
                .ToList();

            if (linkContexts.Count == 0)
            {
                _logger.LogInformation("No links found for {Shop}. Skipping.", shop);
                return;
            }

            var retryOptions = BuildRetryOptions(creator.Options, _crawlerSettings.RetryPolicy);
            var retryPolicy = new CrawlRetryPolicy(retryOptions, _logger);
            var attemptTimeout = ResolveAttemptTimeout();

            if (shop == Shop.GooshiOnline)
            {
                GooshiOnlineProvider.RequestTimeoutOverride = attemptTimeout + TimeSpan.FromSeconds(5);
            }

            var summary = new CrawlRunSummary();
            var watch = Stopwatch.StartNew();
            var totalAttempts = linkContexts.Count;

            var tasks = linkContexts.Select(async (context, index) =>
            {
                var attempt = context.Attempt;
                var attemptIndex = index + 1;
                _logger.LogInformation(
                    "AttemptStart shop={Shop} i={Index}/{Total} url={Url} color={Color} row={Row}",
                    shop,
                    attemptIndex,
                    totalAttempts,
                    context.Link,
                    attempt.SupplierColorRaw,
                    attempt.Row.RowNumber);

                var attemptWatch = Stopwatch.StartNew();
                CrawlParseResult parseResult;
                try
                {
                    using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    attemptCts.CancelAfter(attemptTimeout);
                    using var lease = await _throttle.AcquireAsync(shop, ToDelayMs(creator.Options), GetMaxConcurrency(creator.Options), attemptCts.Token);

                    var remaining = attemptTimeout - attemptWatch.Elapsed;
                    if (remaining <= TimeSpan.Zero)
                    {
                        parseResult = BuildTimeoutParseResult(shop, context.Link, "attempt-timeout");
                    }
                    else
                    {
                        parseResult = await CrawlLinkWithTimeoutAsync(shop, context.Link, creator, retryPolicy, remaining, attemptCts.Token);
                    }
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    parseResult = BuildTimeoutParseResult(shop, context.Link, "attempt-timeout");
                }
                catch (Exception ex)
                {
                    parseResult = BuildFailureParseResult(shop, context.Link, ex);
                }

                attemptWatch.Stop();
                crawlResults.TryAdd((shop, context.Link), parseResult);

                var statusCode = ResolveAttemptStatusCode(parseResult);
                _logger.LogInformation(
                    "AttemptEnd shop={Shop} i={Index}/{Total} url={Url} status={Status} durationMs={DurationMs}",
                    shop,
                    attemptIndex,
                    totalAttempts,
                    context.Link,
                    statusCode,
                    attemptWatch.ElapsedMilliseconds);

                summary.TotalPages++;
                if (parseResult.FetchResult.IsSuccess && parseResult.IsSuccess)
                {
                    summary.SuccessCount++;
                }
                else
                {
                    summary.FailureCount++;
                }
            }).ToList();

            await Task.WhenAll(tasks);
            watch.Stop();

            shopSummaries[shop] = summary;
            _logger.LogInformation(
                "Shop crawl completed. Shop={Shop} Total={Total} Success={Success} Failed={Failed} Duration={Duration}",
                shop,
                summary.TotalPages,
                summary.SuccessCount,
                summary.FailureCount,
                watch.Elapsed);
        }

        private TimeSpan ResolveAttemptTimeout()
        {
            var seconds = _crawlerSettings.AttemptTimeoutSeconds;
            if (seconds <= 0)
            {
                seconds = 60;
            }

            return TimeSpan.FromSeconds(seconds);
        }

        private static string ResolveSupplierDisplayName(SupplierAttempt attempt)
        {
            return attempt.Supplier.Shop?.ToString() ?? attempt.Supplier.SupplierName;
        }

        private AttemptStatus CreateStaticStatus(SupplierAttempt attempt, string statusCode, string? detail)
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

        private static string TrimDetail(string? detail)
        {
            if (string.IsNullOrWhiteSpace(detail))
            {
                return string.Empty;
            }

            var cleaned = detail.Replace("\r", " ").Replace("\n", " ").Trim();
            return cleaned.Length <= 256 ? cleaned : cleaned[..256];
        }

        private async Task<CrawlParseResult> CrawlLinkAsync(
            Shop shop,
            string link,
            ShopCreator creator,
            CrawlRetryPolicy retryPolicy,
            CancellationToken cancellationToken)
        {
            var target = new CrawlTarget
            {
                Shop = shop,
                Url = link,
                UrlKind = CrawlUrlKind.Product
            };

            try
            {
                var products = await retryPolicy.ExecuteAsync(
                    _ => creator.GetDataAsync(link, cancellationToken),
                    cancellationToken);

                var fetchResult = new CrawlFetchResult
                {
                    Target = target,
                    CapturedAtUtc = DateTime.UtcNow,
                    ParsedProducts = products
                };

                var warnings = products.Count == 0 ? new List<string> { "no-products" } : new List<string>();
                return new CrawlParseResult
                {
                    FetchResult = fetchResult,
                    Products = products,
                    Warnings = warnings,
                    IsSuccess = products.Count > 0
                };
            }
            catch (OperationCanceledException ex)
            {
                return BuildTimeoutParseResult(shop, link, ex.Message);
            }
            catch (Exception ex)
            {
                var fetchResult = new CrawlFetchResult
                {
                    Target = target,
                    CapturedAtUtc = DateTime.UtcNow,
                    ErrorType = CrawlErrorClassifier.Classify(ex),
                    ErrorMessage = ex.Message
                };

                return new CrawlParseResult
                {
                    FetchResult = fetchResult,
                    Products = Array.Empty<ProductShopViewModel>(),
                    Warnings = new List<string> { "fetch-failed" },
                    IsSuccess = false
                };
            }
        }

        private async Task<CrawlParseResult> CrawlLinkWithTimeoutAsync(
            Shop shop,
            string link,
            ShopCreator creator,
            CrawlRetryPolicy retryPolicy,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            if (timeout <= TimeSpan.Zero)
            {
                return await CrawlLinkAsync(shop, link, creator, retryPolicy, cancellationToken);
            }

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeout);

            var crawlTask = CrawlLinkAsync(shop, link, creator, retryPolicy, timeoutCts.Token);
            var delayTask = Task.Delay(timeout, cancellationToken);

            var completed = await Task.WhenAny(crawlTask, delayTask);
            if (completed == crawlTask)
            {
                return await crawlTask;
            }

            ObserveLateFaults(crawlTask, shop, link);

            if (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(cancellationToken);
            }

            return BuildTimeoutParseResult(shop, link, $"timeout-after-{(int)timeout.TotalSeconds}s");
        }

        private void ObserveLateFaults(Task<CrawlParseResult> crawlTask, Shop shop, string link)
        {
            _ = crawlTask.ContinueWith(
                task => _logger.LogWarning(
                    task.Exception,
                    "Crawl task faulted after timeout. Shop={Shop} Url={Url}",
                    shop,
                    link),
                TaskContinuationOptions.OnlyOnFaulted);
        }

        private static CrawlParseResult BuildTimeoutParseResult(Shop shop, string link, string? message)
        {
            return BuildErrorParseResult(shop, link, CrawlErrorType.Timeout, message);
        }

        private static CrawlParseResult BuildFailureParseResult(Shop shop, string link, Exception ex)
        {
            var errorType = CrawlErrorClassifier.Classify(ex);
            return BuildErrorParseResult(shop, link, errorType, ex.Message);
        }

        private static CrawlParseResult BuildErrorParseResult(Shop shop, string link, CrawlErrorType errorType, string? message)
        {
            var target = new CrawlTarget
            {
                Shop = shop,
                Url = link,
                UrlKind = CrawlUrlKind.Product
            };

            var fetchResult = new CrawlFetchResult
            {
                Target = target,
                CapturedAtUtc = DateTime.UtcNow,
                ErrorType = errorType,
                ErrorMessage = message
            };

            return new CrawlParseResult
            {
                FetchResult = fetchResult,
                Products = Array.Empty<ProductShopViewModel>(),
                Warnings = new List<string> { "fetch-failed" },
                IsSuccess = false
            };
        }

        private async Task PersistCrawlerRunsAsync(
            CrawlRequest baseRequest,
            List<ShopMapping> mappings,
            ConcurrentDictionary<(Shop Shop, string Link), CrawlParseResult> crawlResults,
            ConcurrentDictionary<Shop, CrawlRunSummary> summaries,
            CancellationToken cancellationToken)
        {
            var runs = new Dictionary<Shop, Domains.CrawlerRun>();

            foreach (var mapping in mappings)
            {
                var request = new CrawlRequest
                {
                    Shop = mapping.Shop,
                    Source = baseRequest.Source,
                    Max = baseRequest.Max,
                    Variants = baseRequest.Variants,
                    UseDb = baseRequest.UseDb,
                    RunKey = baseRequest.RunKey
                };

                var run = await _crawlRepository.StartRunAsync(request, cancellationToken);
                runs[mapping.Shop] = run;
            }

            foreach (var entry in crawlResults)
            {
                var shop = entry.Key.Shop;
                if (!runs.TryGetValue(shop, out var run))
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
                if (!runs.TryGetValue(mapping.Shop, out var run))
                {
                    continue;
                }

                summaries.TryGetValue(mapping.Shop, out var summary);
                summary ??= new CrawlRunSummary();
                await _crawlRepository.CompleteRunAsync(run, summary, cancellationToken);
            }
        }


        private AttemptStatus BuildStatusForAttempt(
            SupplierAttempt attempt,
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
                attempt.Mapping!.Shop,
                attempt.SnappColor,
                attempt.RequestedColor,
                attempt.SupplierColorProvided,
                attempt.Warranty.WarrantyTitle,
                attempt.Warranty.WarrantyMonths,
                parseResult.Products);

            var colorForKey = ResolveColorForKey(attempt, selection.SelectedProduct?.Color);

            if (selection.StatusCode == "OK")
            {
                return new AttemptStatus(selection.Price, selection.StatusCode, null, selection.SelectedProduct, colorForKey);
            }

            return new AttemptStatus(
                null,
                selection.StatusCode,
                selection.Detail,
                selection.SelectedProduct,
                colorForKey);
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

        private static string ResolveAttemptStatusCode(CrawlParseResult parseResult)
        {
            if (!parseResult.FetchResult.IsSuccess)
            {
                return BuildFetchStatus(parseResult.FetchResult).Code;
            }

            if (!parseResult.IsSuccess)
            {
                return "PARSE_FAILED";
            }

            return "OK";
        }

        private static string? ExtractWarningDetail(IReadOnlyList<string> warnings)
        {
            if (warnings == null || warnings.Count == 0)
            {
                return null;
            }

            return warnings[0];
        }

        private static string ResolveColorForKey(SupplierAttempt attempt, string? matchedColor)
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

        private async Task SafeQaBeginAsync(CrawlRequest request, CancellationToken cancellationToken)
        {
            try
            {
                await _qaExporter.BeginRunAsync(request, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Crawler QA export initialization failed.");
            }
        }

        private async Task SafeQaWriteAsync(
            IReadOnlyList<CrawlerQaRow> rows,
            ConcurrentDictionary<Shop, CrawlRunSummary> summaries,
            CancellationToken cancellationToken)
        {
            try
            {
                await _qaExporter.WriteRowsAsync(rows, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Crawler QA export failed.");
            }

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

        private static string? NormalizeLinkForShop(Shop? shop, string? rawLink)
        {
            if (string.IsNullOrWhiteSpace(rawLink))
            {
                return null;
            }

            var trimmed = rawLink.Trim();
            if (trimmed == "-" || trimmed == "_")
            {
                return null;
            }

            if (shop.HasValue && shop.Value == Shop.Zitro)
            {
                return trimmed;
            }

            var normalized = trimmed.UrlCorrection();
            return string.IsNullOrWhiteSpace(normalized) ? null : normalized.ToLowerInvariant();
        }

        private static RetryPolicyOptions BuildRetryOptions(CrawlerOptions? options, RetryPolicyOptions defaults)
        {
            var resolved = new RetryPolicyOptions
            {
                MaxAttempts = defaults.MaxAttempts,
                BaseDelayMs = defaults.BaseDelayMs,
                MaxDelayMs = defaults.MaxDelayMs,
                JitterMs = defaults.JitterMs
            };

            if (options != null && options.RepeatCount > 0)
            {
                resolved.MaxAttempts = options.RepeatCount;
            }

            return resolved;
        }

        private static int? ToDelayMs(CrawlerOptions? options)
        {
            if (options == null)
            {
                return null;
            }

            if (options.Delay <= 0)
            {
                return 0;
            }

            return (int)(options.Delay * 1000);
        }

        private static int? GetMaxConcurrency(CrawlerOptions? options)
        {
            if (options == null || options.BatchSizeForRunTasks <= 0)
            {
                return null;
            }

            return options.BatchSizeForRunTasks;
        }

        private static DateTimeOffset EnsureUtc(DateTime timestamp)
        {
            if (timestamp.Kind == DateTimeKind.Utc)
            {
                return new DateTimeOffset(timestamp);
            }

            var utc = timestamp.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(timestamp, DateTimeKind.Utc)
                : timestamp.ToUniversalTime();

            return new DateTimeOffset(utc);
        }

        private readonly struct SupplierAttemptDedupeKey : IEquatable<SupplierAttemptDedupeKey>
        {
            // TODO: Extend this key with supplier part numbers when the schema exposes them.
            public SupplierAttemptDedupeKey(Shop shop, string link, string color)
            {
                Shop = shop;
                Link = link ?? string.Empty;
                Color = color ?? string.Empty;
            }

            public Shop Shop { get; }

            public string Link { get; }

            public string Color { get; }

            public bool Equals(SupplierAttemptDedupeKey other)
            {
                return Shop == other.Shop &&
                       string.Equals(Link, other.Link, StringComparison.OrdinalIgnoreCase) &&
                       string.Equals(Color, other.Color, StringComparison.Ordinal);
            }

            public override bool Equals(object? obj)
            {
                return obj is SupplierAttemptDedupeKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    var hash = ((int)Shop * 397) ^ StringComparer.OrdinalIgnoreCase.GetHashCode(Link);
                    hash = (hash * 397) ^ StringComparer.Ordinal.GetHashCode(Color);
                    return hash;
                }
            }
        }

    }
}
