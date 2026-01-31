using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Domain;

namespace VWare.Crawler.Service.Sinks
{
    /// <summary>
    /// Orchestrates writes to the new canonical schema:
    /// 1. Resolves VWareProductVariant
    /// 2. Upserts SupplierOffer + appends SupplierPriceEvent
    /// 3. Records CrawlAttempt
    ///
    /// Failures are logged but do NOT propagate — the old schema is source of truth
    /// during the migration period.
    /// </summary>
    public sealed class NewSchemaPersister
    {
        private readonly VariantResolver _variantResolver;
        private readonly SupplierOfferPersisterV2 _offerPersister;
        private readonly CrawlAttemptWriter _attemptWriter;
        private readonly ILogger<NewSchemaPersister> _logger;

        public NewSchemaPersister(
            VariantResolver variantResolver,
            SupplierOfferPersisterV2 offerPersister,
            CrawlAttemptWriter attemptWriter,
            ILogger<NewSchemaPersister> logger)
        {
            _variantResolver = variantResolver;
            _offerPersister = offerPersister;
            _attemptWriter = attemptWriter;
            _logger = logger;
        }

        public async Task PersistBatchAsync(
            IReadOnlyList<NewSchemaInput> inputs,
            CancellationToken cancellationToken)
        {
            int successCount = 0;
            int failureCount = 0;

            foreach (var input in inputs)
            {
                try
                {
                    await PersistSingleAsync(input, cancellationToken);
                    successCount++;
                }
                catch (Exception ex)
                {
                    failureCount++;
                    _logger.LogWarning(
                        ex,
                        "New schema persist failed for {Shop} {Url} — old schema write already succeeded",
                        input.Shop, input.SupplierUrl);
                }
            }

            _logger.LogInformation(
                "New schema batch complete: {Success} succeeded, {Failed} failed out of {Total}",
                successCount, failureCount, inputs.Count);
        }

        private async Task PersistSingleAsync(NewSchemaInput input, CancellationToken cancellationToken)
        {
            // 1. Resolve or create variant
            var variant = await _variantResolver.ResolveOrCreateAsync(input, cancellationToken);

            // 2. Upsert supplier offer + append price event
            await _offerPersister.UpsertAsync(variant.Id, input, cancellationToken);

            // 3. Record crawl attempt
            await _attemptWriter.WriteAsync(variant.Id, input, cancellationToken);
        }
    }
}
