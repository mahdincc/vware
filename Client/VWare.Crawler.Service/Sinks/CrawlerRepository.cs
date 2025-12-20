using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.Persistence;
using Domains;
using Domains.Enums;
using Microsoft.EntityFrameworkCore;
using VWare.Crawler.Service.Domain;
using VWare.Crawler.Service.Interfaces;

namespace VWare.Crawler.Service.Sinks
{
    public sealed class CrawlerRepository : ICrawlRepository
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly JsonSerializerOptions _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        public CrawlerRepository(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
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
            run.Status = summary.FailureCount > 0 ? CrawlerRunStatus.Failed : CrawlerRunStatus.Completed;
            run.CompletedAtUtc = DateTime.UtcNow;
            run.TotalPages = summary.TotalPages;
            run.SuccessCount = summary.SuccessCount;
            run.FailureCount = summary.FailureCount;

            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
