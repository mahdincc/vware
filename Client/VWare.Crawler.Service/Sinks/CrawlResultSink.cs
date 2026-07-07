using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domains.Enums;
using Domains.ViewModels;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Diagnostics;
using VWare.Crawler.Service.Sources;
using VWare.Crawler.Service.Infrastructure;
using VWare.Crawler.Service.Diagnostics;

namespace VWare.Crawler.Service.Sinks
{
    public sealed class CrawlResultSink : IResultSink, IAsyncDisposable
    {
        private readonly ICrawlRepository _repository;
        private readonly INormalizer _normalizer;
        private readonly ICrawlerQaExporter _qaExporter;
        private readonly KpiEvaluator _kpiEvaluator;
        private readonly ILogger<CrawlResultSink> _logger;

        private readonly Dictionary<Shop, Domains.CrawlerRun> _runs = new();
        private ICrawlRepository _activeRepository = NullCrawlRepository.Instance;
        private ICrawlResultWriter _writer = NullResultWriter.Instance;
        private DateTimeOffset? _runStartedAtUtc;

        public CrawlResultSink(
            ICrawlRepository repository,
            INormalizer normalizer,
            ICrawlerQaExporter qaExporter,
            KpiEvaluator kpiEvaluator,
            ILogger<CrawlResultSink> logger)
        {
            _repository = repository;
            _normalizer = normalizer;
            _qaExporter = qaExporter;
            _kpiEvaluator = kpiEvaluator;
            _logger = logger;
        }

        public async Task BeginRunAsync(CrawlPlan plan, CancellationToken cancellationToken)
        {
            _runStartedAtUtc = DateTimeOffset.UtcNow;
            _activeRepository = plan.Request.UseDb ? _repository : NullCrawlRepository.Instance;
            _writer = CreateWriter(plan.Request.OutputPath);

            try
            {
                await _qaExporter.BeginRunAsync(BuildQaRequest(plan), cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Crawler QA export initialization failed.");
            }

            foreach (var shop in plan.Attempts.Select(a => a.Target.Shop).Distinct())
            {
                var request = BuildShopRequest(plan, shop);
                var run = await _activeRepository.StartRunAsync(request, cancellationToken);
                _runs[shop] = run;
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
            foreach (var attempt in plan.Attempts)
            {
                if (!_runs.TryGetValue(attempt.Target.Shop, out var run))
                {
                    continue;
                }

                if (!crawlResults.TryGetValue((attempt.Target.Shop, attempt.ResultKey), out var parseResult))
                {
                    continue;
                }

                await _activeRepository.UpsertPageAsync(run, parseResult.FetchResult, parseResult, cancellationToken);

                if (!parseResult.FetchResult.IsSuccess || !parseResult.IsSuccess)
                {
                    await _writer.WriteAsync(CreateFailureEntry(plan.Request.Source, attempt, parseResult), cancellationToken);
                    continue;
                }

                foreach (var product in parseResult.Products)
                {
                    var offer = _normalizer.Normalize(parseResult, product);
                    offer = ApplyFixtureExpectations(attempt.Target, offer);

                    await _activeRepository.UpsertItemAsync(run, parseResult.FetchResult, offer, cancellationToken);
                    await _writer.WriteAsync(CreateItemEntry(plan.Request.Source, attempt, parseResult.FetchResult, offer), cancellationToken);
                }
            }

            foreach (var entry in _runs)
            {
                summaries.TryGetValue(entry.Key, out var summary);
                summary ??= new CrawlRunSummary();
                await _activeRepository.CompleteRunAsync(entry.Value, summary, cancellationToken);
            }

            var aggregate = new CrawlRunSummary
            {
                TotalPages = summaries.Values.Sum(s => s.TotalPages),
                SuccessCount = summaries.Values.Sum(s => s.SuccessCount),
                FailureCount = summaries.Values.Sum(s => s.FailureCount)
            };

            var durationSeconds = 0d;
            if (_runStartedAtUtc.HasValue)
            {
                durationSeconds = (DateTimeOffset.UtcNow - _runStartedAtUtc.Value).TotalSeconds;
            }

            await _writer.WriteSummaryAsync(new CrawlSummaryLogEntry
            {
                Total = aggregate.TotalPages,
                Success = aggregate.SuccessCount,
                Failed = aggregate.FailureCount,
                DurationSeconds = durationSeconds,
                Timestamp = DateTimeOffset.UtcNow
            }, cancellationToken);

            try
            {
                await _qaExporter.EndRunAsync(aggregate, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Crawler QA export finalization failed.");
            }

            // KPI evaluation and persistence
            try
            {
                var duration = _runStartedAtUtc.HasValue
                    ? DateTimeOffset.UtcNow - _runStartedAtUtc.Value
                    : TimeSpan.Zero;

                var qaStats = _qaExporter.GetExportStats();
                var kpiSnapshot = _kpiEvaluator.Evaluate(
                    aggregate,
                    plan,
                    qaStats,
                    duration,
                    _runs.Count);

                // Link to the first run if available
                var firstRun = _runs.Values.FirstOrDefault();
                if (firstRun != null)
                {
                    kpiSnapshot.CrawlRunId = firstRun.Id;
                }

                await _activeRepository.SaveKpiSnapshotAsync(kpiSnapshot, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "KPI snapshot evaluation or persistence failed.");
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (_writer is IAsyncDisposable asyncDisposable)
            {
                await asyncDisposable.DisposeAsync();
            }
        }

        private static CrawlRequest BuildQaRequest(CrawlPlan plan)
        {
            var shop = plan.Request.ShopFilter ?? plan.Attempts.First().Target.Shop;
            var max = plan.Request.Max > 0 ? plan.Request.Max : plan.Attempts.Count;
            return new CrawlRequest
            {
                Shop = shop,
                Source = plan.Request.Source,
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

        private static CrawlRequest BuildShopRequest(CrawlPlan plan, Shop shop)
        {
            return new CrawlRequest
            {
                Shop = shop,
                Source = plan.Request.Source,
                Max = plan.Request.Max > 0 ? plan.Request.Max : plan.Attempts.Count,
                UseDb = plan.Request.UseDb,
                OutputPath = plan.Request.OutputPath,
                RunKey = plan.Request.RunKey,
                Environment = plan.Request.Environment,
                RunId = plan.Request.RunId,
                CorrelationId = plan.Request.CorrelationId,
                IsSmokeRun = plan.Request.IsSmokeRun
            };
        }

        private static ICrawlResultWriter CreateWriter(string? outputPath)
        {
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                return NullResultWriter.Instance;
            }

            var resolved = Path.GetFullPath(outputPath);
            return new JsonlResultWriter(resolved);
        }

        private NormalizedOffer ApplyFixtureExpectations(CrawlTarget target, NormalizedOffer offer)
        {
            var expected = target.FixtureMetadata?.Expected;
            if (expected == null)
            {
                return offer;
            }

            var extraWarnings = FixtureExpectationValidator.Validate(offer, expected);
            if (extraWarnings.Count == 0)
            {
                return offer;
            }

            var combined = offer.ParseWarnings.ToList();
            combined.AddRange(extraWarnings);

            return new NormalizedOffer
            {
                SourceShop = offer.SourceShop,
                SourceUrl = offer.SourceUrl,
                ExternalId = offer.ExternalId,
                Title = offer.Title,
                Brand = offer.Brand,
                Seller = offer.Seller,
                VariantKey = offer.VariantKey,
                VariantAttributes = offer.VariantAttributes,
                Price = offer.Price,
                PriceWithDiscount = offer.PriceWithDiscount,
                StockStatus = offer.StockStatus,
                Currency = offer.Currency,
                CapturedAtUtc = offer.CapturedAtUtc,
                RawHash = offer.RawHash,
                NormalizedHash = offer.NormalizedHash,
                ParseWarnings = combined
            };
        }

        private static CrawlLogEntry CreateItemEntry(CrawlSource source, CrawlAttempt attempt, CrawlFetchResult fetchResult, NormalizedOffer offer)
        {
            return new CrawlLogEntry
            {
                Shop = attempt.Target.Shop.ToString(),
                Url = offer.SourceUrl,
                UrlKind = fetchResult.Target.UrlKind.ToString().ToLowerInvariant(),
                Outcome = "success",
                Source = source.ToString().ToLowerInvariant(),
                VariantKey = offer.VariantKey,
                Price = offer.Price,
                Currency = offer.Currency,
                StockStatus = offer.StockStatus,
                RawHash = offer.RawHash,
                NormalizedHash = offer.NormalizedHash,
                FixturePath = fetchResult.Target.FixturePath,
                ParseWarnings = offer.ParseWarnings,
                Timestamp = DateTimeOffset.UtcNow
            };
        }

        private static CrawlLogEntry CreateFailureEntry(CrawlSource source, CrawlAttempt attempt, CrawlParseResult parseResult)
        {
            var fetchResult = parseResult.FetchResult;
            var errorType = fetchResult.ErrorType;
            if (errorType == CrawlErrorType.None && !parseResult.IsSuccess)
            {
                errorType = CrawlErrorType.Parse;
            }

            return new CrawlLogEntry
            {
                Shop = attempt.Target.Shop.ToString(),
                Url = fetchResult.Target.Url,
                UrlKind = fetchResult.Target.UrlKind.ToString().ToLowerInvariant(),
                Outcome = "error",
                Source = source.ToString().ToLowerInvariant(),
                ErrorType = errorType.ToString().ToLowerInvariant(),
                ErrorMessage = fetchResult.ErrorMessage,
                RawHash = fetchResult.RawHash,
                FixturePath = fetchResult.Target.FixturePath,
                ParseWarnings = parseResult.Warnings,
                Timestamp = DateTimeOffset.UtcNow
            };
        }

        private static CrawlerQaRow CreateFailureQaRow(CrawlAttempt attempt, CrawlParseResult parseResult)
        {
            return new CrawlerQaRow
            {
                SnappshopId = string.Empty,
                Hsin = string.Empty,
                SupplierName = attempt.Target.Shop.ToString(),
                Link = parseResult.FetchResult.Target.Url ?? string.Empty,
                Color = string.Empty,
                Warranty = string.Empty,
                Price = null,
                LastCrawledAtUtc = EnsureUtc(parseResult.FetchResult.CapturedAtUtc),
                StatusOrError = BuildFailureStatus(parseResult)
            };
        }

        private static CrawlerQaRow CreateOfferQaRow(CrawlAttempt attempt, CrawlFetchResult fetchResult, NormalizedOffer offer)
        {
            var color = ExtractAttribute(offer, "color");
            var warranty = ExtractAttribute(offer, "warranty");
            var status = offer.Price.HasValue
                ? "OK"
                : AppendDetail("NOT_FOUND", ExtractWarningDetail(offer.ParseWarnings));

            return new CrawlerQaRow
            {
                SnappshopId = string.Empty,
                Hsin = string.Empty,
                SupplierName = attempt.Target.Shop.ToString(),
                Link = offer.SourceUrl ?? string.Empty,
                Color = color,
                Warranty = NormalizeWarranty(warranty),
                Price = offer.Price,
                LastCrawledAtUtc = EnsureUtc(fetchResult.CapturedAtUtc),
                StatusOrError = status
            };
        }

        private static string ExtractAttribute(NormalizedOffer offer, string key)
        {
            if (offer.VariantAttributes.TryGetValue(key, out var value) &&
                !string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }

            return string.Empty;
        }

        private static string NormalizeWarranty(string? warrantyText)
        {
            if (string.IsNullOrWhiteSpace(warrantyText))
            {
                return string.Empty;
            }

            var digits = new string(warrantyText.Where(char.IsDigit).ToArray());
            return string.IsNullOrWhiteSpace(digits) ? string.Empty : digits;
        }

        private static DateTimeOffset EnsureUtc(DateTime timestamp)
            => DateTimeUtcConverter.EnsureUtc(timestamp);

        private static string BuildFailureStatus(CrawlParseResult parseResult)
        {
            var fetchResult = parseResult.FetchResult;
            if (!fetchResult.IsSuccess)
            {
                return BuildFetchStatus(fetchResult);
            }

            if (!parseResult.IsSuccess)
            {
                return AppendDetail("PARSE_FAILED", ExtractWarningDetail(parseResult.Warnings));
            }

            return "UNKNOWN";
        }

        private static string BuildFetchStatus(CrawlFetchResult fetchResult)
        {
            if (fetchResult.ErrorType == CrawlErrorType.Http && fetchResult.HttpStatusCode.HasValue)
            {
                return AppendDetail($"HTTP_{fetchResult.HttpStatusCode.Value}", fetchResult.ErrorMessage);
            }

            return fetchResult.ErrorType switch
            {
                CrawlErrorType.Timeout => AppendDetail("TIMEOUT", fetchResult.ErrorMessage),
                CrawlErrorType.Blocked => AppendDetail("BLOCKED", fetchResult.ErrorMessage),
                CrawlErrorType.Network => AppendDetail("NETWORK", fetchResult.ErrorMessage),
                CrawlErrorType.Parse => AppendDetail("PARSE_FAILED", fetchResult.ErrorMessage),
                CrawlErrorType.Unknown => AppendDetail("UNKNOWN", fetchResult.ErrorMessage),
                _ => AppendDetail("UNKNOWN", fetchResult.ErrorMessage)
            };
        }

        private static string AppendDetail(string code, string? detail)
        {
            if (string.IsNullOrWhiteSpace(detail))
            {
                return code;
            }

            var cleaned = detail.Replace("\r", " ").Replace("\n", " ").Trim();
            if (cleaned.Length > 120)
            {
                cleaned = cleaned[..120];
            }

            return $"{code}: {cleaned}";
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

        private static string? ExtractWarningDetail(IReadOnlyList<string> warnings)
        {
            if (warnings == null || warnings.Count == 0)
            {
                return null;
            }

            return warnings[0];
        }
    }
}
