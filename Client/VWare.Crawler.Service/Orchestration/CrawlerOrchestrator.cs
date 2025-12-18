using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domains.Enums;
using Domains.ViewModels;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Configuration;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Providers;
using VWare.Crawler.Service.Utilities;

namespace VWare.Crawler.Service.Orchestration
{
    public sealed class CrawlerOrchestrator
    {
        private readonly CrawlerServiceSettings _settings;
        private readonly ShopParserRegistry _parserRegistry;
        private readonly INormalizer _normalizer;
        private readonly ShopThrottle _throttle;
        private readonly ILogger<CrawlerOrchestrator> _logger;
        private readonly FixtureCrawlProvider _fixtureProvider;

        public CrawlerOrchestrator(
            CrawlerServiceSettings settings,
            ShopParserRegistry parserRegistry,
            INormalizer normalizer,
            ShopThrottle throttle,
            FixtureCrawlProvider fixtureProvider,
            ILogger<CrawlerOrchestrator> logger)
        {
            _settings = settings;
            _parserRegistry = parserRegistry;
            _normalizer = normalizer;
            _throttle = throttle;
            _fixtureProvider = fixtureProvider;
            _logger = logger;
        }

        public async Task<CrawlRunSummary> RunAsync(
            CrawlRequest request,
            ICrawlRepository repository,
            ICrawlResultWriter writer,
            ICrawlerQaExporter qaExporter,
            CancellationToken cancellationToken)
        {
            var profile = ResolveProfile(request.Shop);
            if (profile == null || !profile.Enabled)
            {
                _logger.LogError("Shop {Shop} is not configured or disabled.", request.Shop);
                return new CrawlRunSummary { TotalPages = 0, SuccessCount = 0, FailureCount = 1 };
            }

            var targets = request.Source == CrawlSource.Fixtures
                ? FixtureCatalog.LoadTargets(ResolveFixturesPath(request), request.Shop, request.Max)
                : ResolveLiveTargets(request.Shop, profile, request.Max);

            if (targets.Count == 0)
            {
                _logger.LogError("No targets resolved for {Shop} with source {Source}.", request.Shop, request.Source);
                return new CrawlRunSummary { TotalPages = 0, SuccessCount = 0, FailureCount = 1 };
            }

            try
            {
                await qaExporter.BeginRunAsync(request, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Crawler QA export initialization failed.");
            }

            var retryPolicy = new CrawlRetryPolicy(profile.RetryPolicy ?? _settings.RetryPolicy, _logger);
            var provider = request.Source == CrawlSource.Fixtures
                ? (ICrawlProvider)_fixtureProvider
                : CreateLiveProvider(request.Shop, profile, retryPolicy);

            var run = await repository.StartRunAsync(request, cancellationToken);

            var summary = new CrawlRunSummary();
            var stopwatch = Stopwatch.StartNew();
            var qaRows = new List<CrawlerQaRow>();

            foreach (var target in targets)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var lease = await _throttle.AcquireAsync(request.Shop, profile.MinDelayMs, profile.MaxConcurrency, cancellationToken);

                var fetchResult = await provider.FetchAsync(target, cancellationToken);
                var parseResult = await ParseAsync(fetchResult, request.Source, cancellationToken);

                summary.TotalPages++;

                if (!fetchResult.IsSuccess || !parseResult.IsSuccess)
                {
                    summary.FailureCount++;
                    await repository.UpsertPageAsync(run, fetchResult, parseResult, cancellationToken);
                    await writer.WriteAsync(CreateFailureEntry(request, fetchResult, parseResult), cancellationToken);
                    qaRows.Add(CreateFailureQaRow(request, fetchResult, parseResult));
                    continue;
                }

                summary.SuccessCount++;
                await repository.UpsertPageAsync(run, fetchResult, parseResult, cancellationToken);

                foreach (var product in parseResult.Products)
                {
                    var offer = _normalizer.Normalize(parseResult, product);
                    offer = ApplyFixtureExpectations(target, offer);
                    await repository.UpsertItemAsync(run, fetchResult, offer, cancellationToken);
                    await writer.WriteAsync(CreateItemEntry(request, fetchResult, offer), cancellationToken);
                    qaRows.Add(CreateOfferQaRow(request, fetchResult, offer));
                }
            }

            stopwatch.Stop();
            await repository.CompleteRunAsync(run, summary, cancellationToken);

            await writer.WriteSummaryAsync(new CrawlSummaryLogEntry
            {
                Total = summary.TotalPages,
                Success = summary.SuccessCount,
                Failed = summary.FailureCount,
                DurationSeconds = stopwatch.Elapsed.TotalSeconds,
                Timestamp = DateTimeOffset.UtcNow
            }, cancellationToken);

            try
            {
                await qaExporter.WriteRowsAsync(qaRows, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Crawler QA export failed.");
            }

            try
            {
                await qaExporter.EndRunAsync(summary, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Crawler QA export finalization failed.");
            }

            return summary;
        }

        private ShopCrawlProfile? ResolveProfile(Shop shop)
        {
            return _settings.Shops.TryGetValue(shop.ToString(), out var profile) ? profile : null;
        }

        private IReadOnlyList<CrawlTarget> ResolveLiveTargets(Shop shop, ShopCrawlProfile profile, int max)
        {
            if (profile.Seeds == null || profile.Seeds.Count == 0)
            {
                return Array.Empty<CrawlTarget>();
            }

            return profile.Seeds
                .Where(url => !string.IsNullOrWhiteSpace(url))
                .Take(Math.Max(max, 1))
                .Select(url => new CrawlTarget
                {
                    Shop = shop,
                    Url = url.Trim(),
                    UrlKind = CrawlUrlKind.Product
                })
                .ToList();
        }

        private static string ResolveFixturesPath(CrawlRequest request)
        {
            if (!string.IsNullOrWhiteSpace(request.FixturesPath))
            {
                return request.FixturesPath!;
            }

            return Path.Combine(AppContext.BaseDirectory, "Fixtures");
        }

        private async Task<CrawlParseResult> ParseAsync(CrawlFetchResult fetchResult, CrawlSource source, CancellationToken cancellationToken)
        {
            if (fetchResult.ParsedProducts != null)
            {
                return new CrawlParseResult
                {
                    FetchResult = fetchResult,
                    Products = fetchResult.ParsedProducts.ToList(),
                    Warnings = new List<string>(),
                    IsSuccess = fetchResult.ParsedProducts.Count > 0
                };
            }

            var parser = _parserRegistry.Resolve(fetchResult.Target.Shop);
            if (parser == null)
            {
                return new CrawlParseResult
                {
                    FetchResult = fetchResult,
                    Products = new List<ProductShopViewModel>(),
                    Warnings = new List<string> { "parser-missing" },
                    IsSuccess = false
                };
            }

            return await parser.ParseAsync(fetchResult, cancellationToken);
        }

        private ICrawlProvider CreateLiveProvider(Shop shop, ShopCrawlProfile profile, CrawlRetryPolicy retryPolicy)
        {
            var provider = ShopProviderFactory.Create(shop, profile);
            if (provider == null)
            {
                throw new InvalidOperationException($"No provider registered for {shop}.");
            }

            return new LiveShopProvider(provider, retryPolicy, _logger);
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

        private static CrawlLogEntry CreateItemEntry(CrawlRequest request, CrawlFetchResult fetchResult, NormalizedOffer offer)
        {
            return new CrawlLogEntry
            {
                Shop = request.Shop.ToString(),
                Url = offer.SourceUrl,
                UrlKind = fetchResult.Target.UrlKind.ToString().ToLowerInvariant(),
                Outcome = "success",
                Source = request.Source.ToString().ToLowerInvariant(),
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

        private static CrawlLogEntry CreateFailureEntry(CrawlRequest request, CrawlFetchResult fetchResult, CrawlParseResult parseResult)
        {
            var errorType = fetchResult.ErrorType;
            if (errorType == CrawlErrorType.None && !parseResult.IsSuccess)
            {
                errorType = CrawlErrorType.Parse;
            }

            return new CrawlLogEntry
            {
                Shop = request.Shop.ToString(),
                Url = fetchResult.Target.Url,
                UrlKind = fetchResult.Target.UrlKind.ToString().ToLowerInvariant(),
                Outcome = "error",
                Source = request.Source.ToString().ToLowerInvariant(),
                ErrorType = errorType.ToString().ToLowerInvariant(),
                ErrorMessage = fetchResult.ErrorMessage,
                RawHash = fetchResult.RawHash,
                FixturePath = fetchResult.Target.FixturePath,
                ParseWarnings = parseResult.Warnings,
                Timestamp = DateTimeOffset.UtcNow
            };
        }

        private static CrawlerQaRow CreateFailureQaRow(
            CrawlRequest request,
            CrawlFetchResult fetchResult,
            CrawlParseResult parseResult)
        {
            return new CrawlerQaRow
            {
                SupplierName = request.Shop.ToString(),
                Link = fetchResult.Target.Url,
                Color = string.Empty,
                Warranty = string.Empty,
                Price = null,
                LastCrawledAtUtc = EnsureUtc(fetchResult.CapturedAtUtc),
                StatusOrError = BuildFailureStatus(fetchResult, parseResult)
            };
        }

        private static CrawlerQaRow CreateOfferQaRow(
            CrawlRequest request,
            CrawlFetchResult fetchResult,
            NormalizedOffer offer)
        {
            var color = ExtractAttribute(offer, "color");
            var warranty = ExtractAttribute(offer, "warranty");
            var status = offer.Price.HasValue
                ? "OK"
                : AppendDetail("NOT_FOUND", ExtractWarningDetail(offer.ParseWarnings));

            return new CrawlerQaRow
            {
                SupplierName = request.Shop.ToString(),
                Link = offer.SourceUrl,
                Color = color,
                Warranty = warranty,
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

        private static string BuildFailureStatus(CrawlFetchResult fetchResult, CrawlParseResult parseResult)
        {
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
