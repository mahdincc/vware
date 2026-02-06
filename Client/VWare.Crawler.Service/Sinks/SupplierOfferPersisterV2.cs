using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Persistence;
using Domains;
using Domains.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Sinks
{
    /// <summary>
    /// New-schema persister that upserts SupplierOffers (current state)
    /// and appends SupplierPriceEvents (history) on price changes.
    /// </summary>
    public sealed class SupplierOfferPersisterV2
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<SupplierOfferPersisterV2> _logger;

        public SupplierOfferPersisterV2(
            ApplicationDbContext dbContext,
            ILogger<SupplierOfferPersisterV2> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        public async Task UpsertAsync(
            Guid variantId,
            NewSchemaInput input,
            CancellationToken cancellationToken)
        {
            // 1. Find or create SupplierOffer
            var offer = await _dbContext.SupplierOffers
                .FirstOrDefaultAsync(
                    o => o.VWareProductVariantId == variantId
                         && o.Shop == input.Shop
                         && o.Link == input.SupplierUrl,
                    cancellationToken);

            bool isNew = offer == null;
            bool priceChanged = false;

            // DUPLICATE_SKIPPED means "this URL was already crawled in another row of the
            // same run." It is NOT a real crawl result — skip the offer upsert entirely
            // so we don't overwrite a previous OK status with a non-result.
            if (!isNew && input.StatusCode == "DUPLICATE_SKIPPED")
            {
                _logger.LogDebug(
                    "Skipping offer upsert for {Shop} {Url}: DUPLICATE_SKIPPED (existing status={Status})",
                    input.Shop, input.SupplierUrl, offer!.Status);
                await _dbContext.SaveChangesAsync(cancellationToken);
                return;
            }

            if (isNew)
            {
                offer = new SupplierOffer
                {
                    VWareProductVariantId = variantId,
                    VendorKey = input.VendorKey,
                    Shop = input.Shop,
                    Seller = input.Seller,
                    Link = input.SupplierUrl,
                    ColorRaw = input.ColorDisplay,
                    WarrantyRaw = input.WarrantyDisplay,
                    Price = input.Price ?? 0,
                    PriceWithDiscount = input.PriceWithDiscount,
                };
                _dbContext.SupplierOffers.Add(offer);
            }
            else
            {
                priceChanged = offer!.Price != (input.Price ?? 0);
            }

            // 2. Update current state (hot data)
            offer.Price = input.Price ?? 0;
            offer.PriceWithDiscount = input.PriceWithDiscount;
            offer.WarrantyRaw = input.WarrantyDisplay;
            offer.Currency = string.IsNullOrWhiteSpace(input.Currency) ? "IRR" : input.Currency;
            offer.StockStatus = input.StockStatus;
            offer.LastCrawledAtUtc = input.CapturedAtUtc.UtcDateTime;
            offer.Status = input.StatusCode;
            offer.StatusDetail = input.StatusDetail;
            offer.CrawlerRunId = input.CrawlerRunId;

            if (input.StatusCode == "OK")
            {
                offer.LastSuccessAtUtc = input.CapturedAtUtc.UtcDateTime;
                offer.ConsecutiveFailures = 0;
            }
            else
            {
                offer.ConsecutiveFailures++;
            }

            // 3. Append price event only if new or price changed
            if (isNew || priceChanged)
            {
                _dbContext.SupplierPriceEvents.Add(new SupplierPriceEvent
                {
                    OfferId = offer.Id,
                    Price = input.Price,
                    StockStatus = input.StockStatus ?? "Unknown",
                    Status = input.StatusCode,
                    EventAtUtc = input.CapturedAtUtc.UtcDateTime,
                    CrawlerRunId = input.CrawlerRunId
                });
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            // 4. Update variant's denormalized best price
            await UpdateVariantBestPriceAsync(variantId, cancellationToken);
        }

        private async Task UpdateVariantBestPriceAsync(Guid variantId, CancellationToken cancellationToken)
        {
            var bestOffer = await _dbContext.SupplierOffers
                .Where(o => o.VWareProductVariantId == variantId
                            && o.Status == "OK"
                            && o.Price > 0
                            && o.StockStatus != "OutOfStock")
                .OrderBy(o => o.Price)
                .FirstOrDefaultAsync(cancellationToken);

            if (bestOffer != null)
            {
                var variant = await _dbContext.VWareProductVariants
                    .FindAsync(new object[] { variantId }, cancellationToken);

                if (variant != null)
                {
                    variant.CurrentBestPrice = bestOffer.Price;
                    variant.CurrentBestSupplier = bestOffer.Shop.ToString();
                    variant.PriceUpdatedAtUtc = DateTime.UtcNow;
                    await _dbContext.SaveChangesAsync(cancellationToken);
                }
            }
        }
    }
}
