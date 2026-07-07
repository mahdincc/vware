using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.Persistence;
using Domains;
using Domains.Enums;
using EFCore.BulkExtensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Sinks
{
    public sealed class CrawlerRepository : ICrawlRepository
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly BulkOperationsHelper _bulkHelper;
        private readonly ILogger<CrawlerRepository>? _logger;
        private readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        // Batch buffers for bulk operations
        private readonly List<CrawlerPage> _pageBuffer = new();
        private readonly List<CrawlerNormalizedItem> _itemBuffer = new();
        private readonly object _bufferLock = new();
        private const int DefaultBatchSize = 100;

        public CrawlerRepository(ApplicationDbContext dbContext, ILogger<CrawlerRepository>? logger = null)
        {
            _dbContext = dbContext;
            _logger = logger;
            _bulkHelper = new BulkOperationsHelper(dbContext);
        }

        public async Task<CrawlerRun> StartRunAsync(CrawlRequest request, CancellationToken cancellationToken)
        {
            var run = new CrawlerRun
            {
                Source = request.Source.ToString(),
                Shop = request.Shop,
                Status = CrawlerRunStatus.Running,
                StartedAtUtc = DateTime.UtcNow,
                RunKey = request.RunKey,
                OptionsJson = JsonSerializer.Serialize(new
                {
                    request.Source,
                    request.Max,
                    request.Variants,
                    request.Environment,
                    request.RunId,
                    request.CorrelationId,
                    request.IsSmokeRun
                }, _jsonOptions)
            };

            _dbContext.CrawlerRuns.Add(run);
            await _dbContext.SaveChangesAsync(cancellationToken);
            return run;
        }

        public async Task UpsertPageAsync(CrawlerRun run, CrawlFetchResult fetchResult, CrawlParseResult parseResult, CancellationToken cancellationToken)
        {
            if (run == null)
            {
                return;
            }

            var rawHash = string.IsNullOrWhiteSpace(fetchResult.RawHash) ? null : fetchResult.RawHash;
            if (!string.IsNullOrWhiteSpace(rawHash))
            {
                var existing = await _dbContext.CrawlerPages
                    .AsNoTracking()
                    .FirstOrDefaultAsync(page => page.CrawlerRunId == run.Id && page.SourceUrl == fetchResult.Target.Url && page.RawHash == rawHash, cancellationToken);

                if (existing != null)
                {
                    return;
                }
            }

            var page = new CrawlerPage
            {
                CrawlerRunId = run.Id,
                UrlKind = fetchResult.Target.UrlKind,
                SourceShop = fetchResult.Target.Shop,
                SourceUrl = fetchResult.Target.Url,
                CapturedAtUtc = fetchResult.CapturedAtUtc,
                HttpStatusCode = fetchResult.HttpStatusCode,
                ContentType = fetchResult.ContentType,
                RawHtml = fetchResult.RawContent,
                RawHash = rawHash,
                ErrorType = fetchResult.ErrorType,
                ErrorMessage = fetchResult.ErrorMessage,
                ParseWarningsJson = parseResult.Warnings.Count > 0 ? JsonSerializer.Serialize(parseResult.Warnings, _jsonOptions) : null,
                FixturePath = fetchResult.Target.FixturePath
            };

            _dbContext.CrawlerPages.Add(page);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        public async Task UpsertItemAsync(CrawlerRun run, CrawlFetchResult fetchResult, NormalizedOffer offer, CancellationToken cancellationToken)
        {
            if (run == null)
            {
                return;
            }

            var existing = await _dbContext.CrawlerNormalizedItems
                .FirstOrDefaultAsync(item =>
                    item.SourceShop == offer.SourceShop &&
                    item.SourceUrl == offer.SourceUrl &&
                    item.VariantKey == offer.VariantKey,
                    cancellationToken);

            var warningsJson = offer.ParseWarnings.Count > 0 ? JsonSerializer.Serialize(offer.ParseWarnings, _jsonOptions) : null;
            var variantJson = offer.VariantAttributes.Count > 0 ? JsonSerializer.Serialize(offer.VariantAttributes, _jsonOptions) : null;

            if (existing == null)
            {
                var entity = new CrawlerNormalizedItem
                {
                    CrawlerRunId = run.Id,
                    SourceShop = offer.SourceShop,
                    SourceUrl = offer.SourceUrl,
                    ExternalId = offer.ExternalId,
                    Title = offer.Title,
                    Brand = offer.Brand,
                    Seller = offer.Seller,
                    VariantKey = offer.VariantKey,
                    VariantAttributesJson = variantJson,
                    Price = offer.Price,
                    PriceWithDiscount = offer.PriceWithDiscount,
                    StockStatus = offer.StockStatus,
                    Quantity = offer.Quantity,
                    Currency = offer.Currency,
                    CapturedAtUtc = offer.CapturedAtUtc,
                    RawHash = offer.RawHash,
                    NormalizedHash = offer.NormalizedHash,
                    ParseWarningsJson = warningsJson
                };

                _dbContext.CrawlerNormalizedItems.Add(entity);
                await _dbContext.SaveChangesAsync(cancellationToken);
                return;
            }

            if (string.Equals(existing.NormalizedHash, offer.NormalizedHash, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            existing.ExternalId = offer.ExternalId;
            existing.Title = offer.Title;
            existing.Brand = offer.Brand;
            existing.Seller = offer.Seller;
            existing.VariantAttributesJson = variantJson;
            existing.Price = offer.Price;
            existing.PriceWithDiscount = offer.PriceWithDiscount;
            existing.StockStatus = offer.StockStatus;
            existing.Quantity = offer.Quantity;
            existing.Currency = offer.Currency;
            existing.CapturedAtUtc = offer.CapturedAtUtc;
            existing.RawHash = offer.RawHash;
            existing.NormalizedHash = offer.NormalizedHash;
            existing.ParseWarningsJson = warningsJson;

            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        public async Task CompleteRunAsync(CrawlerRun run, CrawlRunSummary summary, CancellationToken cancellationToken)
        {
            // Flush any remaining buffered items before completing the run
            await FlushBuffersAsync(cancellationToken);

            run.Status = summary.FailureCount > 0 ? CrawlerRunStatus.Failed : CrawlerRunStatus.Completed;
            run.CompletedAtUtc = DateTime.UtcNow;
            run.TotalPages = summary.TotalPages;
            run.SuccessCount = summary.SuccessCount;
            run.FailureCount = summary.FailureCount;

            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        public async Task SaveKpiSnapshotAsync(CrawlRunKpiSnapshot snapshot, CancellationToken cancellationToken)
        {
            _dbContext.CrawlRunKpiSnapshots.Add(snapshot);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        #region Bulk Operations

        /// <summary>
        /// Buffers a page for bulk insert. Call FlushBuffersAsync() to persist.
        /// </summary>
        public void BufferPage(CrawlerRun run, CrawlFetchResult fetchResult, CrawlParseResult parseResult)
        {
            if (run == null)
            {
                return;
            }

            var rawHash = string.IsNullOrWhiteSpace(fetchResult.RawHash) ? null : fetchResult.RawHash;

            var page = new CrawlerPage
            {
                CrawlerRunId = run.Id,
                UrlKind = fetchResult.Target.UrlKind,
                SourceShop = fetchResult.Target.Shop,
                SourceUrl = fetchResult.Target.Url,
                CapturedAtUtc = fetchResult.CapturedAtUtc,
                HttpStatusCode = fetchResult.HttpStatusCode,
                ContentType = fetchResult.ContentType,
                RawHtml = fetchResult.RawContent,
                RawHash = rawHash,
                ErrorType = fetchResult.ErrorType,
                ErrorMessage = fetchResult.ErrorMessage,
                ParseWarningsJson = parseResult.Warnings.Count > 0 ? JsonSerializer.Serialize(parseResult.Warnings, _jsonOptions) : null,
                FixturePath = fetchResult.Target.FixturePath
            };

            lock (_bufferLock)
            {
                _pageBuffer.Add(page);
            }
        }

        /// <summary>
        /// Buffers an item for bulk insert/upsert. Call FlushBuffersAsync() to persist.
        /// </summary>
        public void BufferItem(CrawlerRun run, NormalizedOffer offer)
        {
            if (run == null)
            {
                return;
            }

            var warningsJson = offer.ParseWarnings.Count > 0 ? JsonSerializer.Serialize(offer.ParseWarnings, _jsonOptions) : null;
            var variantJson = offer.VariantAttributes.Count > 0 ? JsonSerializer.Serialize(offer.VariantAttributes, _jsonOptions) : null;

            var entity = new CrawlerNormalizedItem
            {
                CrawlerRunId = run.Id,
                SourceShop = offer.SourceShop,
                SourceUrl = offer.SourceUrl,
                ExternalId = offer.ExternalId,
                Title = offer.Title,
                Brand = offer.Brand,
                Seller = offer.Seller,
                VariantKey = offer.VariantKey,
                VariantAttributesJson = variantJson,
                Price = offer.Price,
                PriceWithDiscount = offer.PriceWithDiscount,
                StockStatus = offer.StockStatus,
                Quantity = offer.Quantity,
                Currency = offer.Currency,
                CapturedAtUtc = offer.CapturedAtUtc,
                RawHash = offer.RawHash,
                NormalizedHash = offer.NormalizedHash,
                ParseWarningsJson = warningsJson
            };

            lock (_bufferLock)
            {
                _itemBuffer.Add(entity);
            }
        }

        /// <summary>
        /// Flushes all buffered pages and items to the database using bulk insert.
        /// Call this periodically during crawling and at the end of a run.
        /// </summary>
        public async Task FlushBuffersAsync(CancellationToken cancellationToken)
        {
            List<CrawlerPage> pagesToFlush;
            List<CrawlerNormalizedItem> itemsToFlush;

            lock (_bufferLock)
            {
                if (_pageBuffer.Count == 0 && _itemBuffer.Count == 0)
                {
                    return;
                }

                pagesToFlush = new List<CrawlerPage>(_pageBuffer);
                itemsToFlush = new List<CrawlerNormalizedItem>(_itemBuffer);
                _pageBuffer.Clear();
                _itemBuffer.Clear();
            }

            // Bulk insert pages (no deduplication needed - raw hash is just metadata)
            if (pagesToFlush.Count > 0)
            {
                await _bulkHelper.BulkInsertAsync(pagesToFlush, cancellationToken);
                _logger?.LogInformation("Bulk inserted {Count} crawler pages", pagesToFlush.Count);
            }

            // Bulk upsert items by composite key (SourceShop, SourceUrl, VariantKey)
            if (itemsToFlush.Count > 0)
            {
                await _bulkHelper.BulkUpsertByPropertiesAsync(
                    itemsToFlush,
                    updateByProperties: new List<string> { "SourceShop", "SourceUrl", "VariantKey" },
                    excludePropertiesFromUpdate: new List<string> { "Id", "CrawlerRunId" },
                    cancellationToken: cancellationToken);
                _logger?.LogInformation("Bulk upserted {Count} normalized items", itemsToFlush.Count);
            }
        }

        /// <summary>
        /// Flushes buffers if they exceed the threshold.
        /// Call this after each item to maintain memory efficiency.
        /// </summary>
        public async Task FlushIfNeededAsync(CancellationToken cancellationToken, int threshold = DefaultBatchSize)
        {
            bool shouldFlush;
            lock (_bufferLock)
            {
                shouldFlush = _pageBuffer.Count >= threshold || _itemBuffer.Count >= threshold;
            }

            if (shouldFlush)
            {
                await FlushBuffersAsync(cancellationToken);
            }
        }

        /// <summary>
        /// Bulk inserts multiple pages at once. More efficient than individual UpsertPageAsync calls.
        /// </summary>
        public async Task BulkInsertPagesAsync(IList<CrawlerPage> pages, CancellationToken cancellationToken)
        {
            if (pages == null || pages.Count == 0)
            {
                return;
            }

            await _bulkHelper.BulkInsertAsync(pages, cancellationToken);
        }

        /// <summary>
        /// Bulk upserts multiple normalized items at once.
        /// </summary>
        public async Task BulkUpsertItemsAsync(IList<CrawlerNormalizedItem> items, CancellationToken cancellationToken)
        {
            if (items == null || items.Count == 0)
            {
                return;
            }

            await _bulkHelper.BulkUpsertByPropertiesAsync(
                items,
                updateByProperties: new List<string> { "SourceShop", "SourceUrl", "VariantKey" },
                excludePropertiesFromUpdate: new List<string> { "Id", "CrawlerRunId" },
                cancellationToken: cancellationToken);
        }

        #endregion
    }
}
