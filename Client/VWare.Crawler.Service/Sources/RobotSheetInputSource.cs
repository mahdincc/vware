using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Domains.Enums;
using Domains.Models.Calculator;
using GiliX.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.Crawler.Service.Configuration;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;
using VWare.Crawler.Service.Execution;
using VWare.Crawler.Service.Sinks;
using VWare.Crawler.Service.Shops;

namespace VWare.Crawler.Service.Sources
{
    public sealed class RobotSheetInputSource : IInputSource
    {
        private static readonly Regex WarrantyMonthsRegex = new(@"\d+", RegexOptions.Compiled);

        private readonly IOptionsMonitor<SettingsModel> _settingsMonitor;
        private readonly GoogleSheetRobotDataModelReader _dataReader;
        private readonly ShopRuntimeProfileResolver _profileResolver;
        private readonly ShopMappingResolver _mappingResolver;
        private readonly RobotSheetResultSink _resultSink;
        private readonly ISnappShopWarrantyResolver _warrantyResolver;
        private readonly SnappShopWarrantyOptions _warrantyOptions;
        private readonly ILogger<RobotSheetInputSource> _logger;

        public RobotSheetInputSource(
            IOptionsMonitor<SettingsModel> settingsMonitor,
            GoogleSheetRobotDataModelReader dataReader,
            ShopRuntimeProfileResolver profileResolver,
            ShopMappingResolver mappingResolver,
            RobotSheetResultSink resultSink,
            ISnappShopWarrantyResolver warrantyResolver,
            IOptions<SnappShopWarrantyOptions> warrantyOptions,
            ILogger<RobotSheetInputSource> logger)
        {
            _settingsMonitor = settingsMonitor;
            _dataReader = dataReader;
            _profileResolver = profileResolver;
            _mappingResolver = mappingResolver;
            _resultSink = resultSink;
            _warrantyResolver = warrantyResolver;
            _warrantyOptions = warrantyOptions.Value ?? new SnappShopWarrantyOptions();
            _logger = logger;
        }

        public CrawlSource Source => CrawlSource.Live;

        public async Task<CrawlPlan> BuildPlanAsync(CrawlRunRequest request, CancellationToken cancellationToken)
        {
            var settings = _settingsMonitor.CurrentValue;
            if (settings == null)
            {
                _logger.LogError("SettingsModel is not configured; aborting run.");
                return new CrawlPlan
                {
                    Request = request,
                    Attempts = Array.Empty<CrawlAttempt>(),
                    ResultSink = _resultSink
                };
            }

            var dataModel = await _dataReader.ReadAsync(settings, cancellationToken);
            if (dataModel == null)
            {
                _logger.LogWarning("No data loaded from Robot sheet. Aborting run.");
                return new CrawlPlan
                {
                    Request = request,
                    Attempts = Array.Empty<CrawlAttempt>(),
                    ResultSink = _resultSink
                };
            }

            var eligibleRows = dataModel.EligibleRows;
            if (request.Max > 0)
            {
                eligibleRows = eligibleRows.Take(request.Max).ToList();
            }

            if (eligibleRows.Count == 0)
            {
                _logger.LogWarning("No rows eligible for crawling after filtering.");
                return new CrawlPlan
                {
                    Request = request,
                    Attempts = Array.Empty<CrawlAttempt>(),
                    ResultSink = _resultSink
                };
            }

            var rowContexts = await BuildRowContextsAsync(eligibleRows, cancellationToken);
            var profiles = _profileResolver.Build(settings);
            var mappings = _mappingResolver.Build(profiles, dataModel.Schema);

            var supportedMappings = mappings.Values.Count(mapping => mapping.Profile != null);
            _logger.LogInformation(
                "Robot sheet mappings resolved. SupportedSuppliers={SupportedCount}.",
                supportedMappings);

            var attempts = BuildSupplierAttempts(rowContexts, dataModel.Schema, mappings, request.ShopFilter);
            if (attempts.Count == 0)
            {
                _logger.LogWarning("No supplier attempts discovered for eligible rows.");
            }

            var dedupSummary = ApplyAttemptDeduplication(attempts);
            var runnableAttempts = attempts.Count(a => a.ShouldCrawl && a.Mapping?.Profile?.IsActive == true && !a.IsDuplicate);
            var shopFilterLabel = request.ShopFilter?.ToString() ?? "All";
            _logger.LogInformation(
                "Supplier attempts discovered. EligibleRows={EligibleRows} Attempts={AttemptCount} Runnable={RunnableCount} UniqueKeys={UniqueKeys} DuplicatesSkipped={DuplicateCount} ShopFilter={ShopFilter}.",
                eligibleRows.Count,
                attempts.Count,
                runnableAttempts,
                dedupSummary.UniqueKeyCount,
                dedupSummary.DuplicateCount,
                shopFilterLabel);

            var crawlAttempts = attempts.Select(attempt =>
            {
                var profile = attempt.Mapping?.Profile;
                var target = new CrawlTarget
                {
                    Shop = attempt.Mapping!.Shop,
                    Url = attempt.NormalizedLink,
                    UrlKind = CrawlUrlKind.Product
                };

                return new CrawlAttempt
                {
                    Target = target,
                    ShopProfile = profile!,
                    NormalizedLink = attempt.NormalizedLink,
                    ShouldCrawl = attempt.ShouldCrawl,
                    RobotSheetContext = attempt,
                    UrlHash = CrawlAttempt.ComputeUrlHash(attempt.NormalizedLink)
                };
            }).ToList();

            return new CrawlPlan
            {
                Request = request,
                Attempts = crawlAttempts,
                ResultSink = _resultSink
            };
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

        private static int? ExtractWarrantyMonths(string? warranty)
        {
            if (string.IsNullOrWhiteSpace(warranty))
            {
                return null;
            }

            var match = WarrantyMonthsRegex.Match(warranty);
            if (match.Success && int.TryParse(match.Value, out var months))
            {
                return months;
            }

            return null;
        }

        private List<RobotSheetAttemptContext> BuildSupplierAttempts(
            IReadOnlyList<RowContext> rows,
            RobotDataModelSchema schema,
            IReadOnlyDictionary<Shop, ShopMapping> mappings,
            Shop? shopFilter)
        {
            var attempts = new List<RobotSheetAttemptContext>();
            var eligibleMappings = mappings.Values
                .Where(mapping => mapping.Profile != null)
                .Where(mapping => !shopFilter.HasValue || mapping.Shop == shopFilter.Value)
                .ToList();

            foreach (var context in rows)
            {
                foreach (var mapping in eligibleMappings)
                {
                    if (!schema.TryGetSupplier(mapping.Shop, out var supplier) || supplier == null)
                    {
                        continue;
                    }

                    var rawLink = context.Row.GetSupplierLink(supplier);
                    if (string.IsNullOrWhiteSpace(rawLink))
                    {
                        continue;
                    }

                    if (!TryNormalizeSupplierLink(mapping.Shop, rawLink, out var normalizedLink))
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
                    var partNumberRaw = context.Row.GetSupplierPartNumber(supplier);
                    var supplierPartNumber = string.IsNullOrWhiteSpace(partNumberRaw) ? null : partNumberRaw.Trim();

                    attempts.Add(new RobotSheetAttemptContext(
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

        private AttemptDeduplicationSummary ApplyAttemptDeduplication(List<RobotSheetAttemptContext> attempts)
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
                    attempt.Mapping.Shop,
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

        private static bool IsDedupCandidate(RobotSheetAttemptContext attempt)
        {
            return attempt.ShouldCrawl &&
                   attempt.Mapping.Profile?.IsActive == true &&
                   !string.IsNullOrWhiteSpace(attempt.NormalizedLink);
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

        private static bool TryNormalizeSupplierLink(Shop shop, string rawLink, out string normalized)
        {
            normalized = string.Empty;
            var candidate = NormalizeLinkForShop(shop, rawLink);
            if (string.IsNullOrWhiteSpace(candidate))
            {
                return false;
            }

            if (Uri.TryCreate(candidate, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                normalized = candidate;
                return true;
            }

            return false;
        }

        private sealed record RowContext(RobotDataModelRow Row, WarrantyResolution Warranty);

        private sealed record AttemptDeduplicationSummary(int DuplicateCount, int UniqueKeyCount);

        private readonly struct SupplierAttemptDedupeKey : IEquatable<SupplierAttemptDedupeKey>
        {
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
