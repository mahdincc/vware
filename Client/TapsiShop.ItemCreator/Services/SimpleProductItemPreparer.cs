using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TapsiShop.ItemCreator.Models;

namespace TapsiShop.ItemCreator.Services
{
    public class SimpleProductItemPreparer
    {
        private readonly ITapsiShopClient _tapsiShopClient;
        private readonly ILogger<SimpleProductItemPreparer> _logger;
        private readonly TapsiShopOptions _options;

        public SimpleProductItemPreparer(
            ITapsiShopClient tapsiShopClient,
            IOptions<TapsiShopOptions> options,
            ILogger<SimpleProductItemPreparer> logger)
        {
            _tapsiShopClient = tapsiShopClient;
            _logger = logger;
            _options = options.Value;
        }

        public async Task<PreparedItem> PrepareItemFromSimpleProductAsync(
            string simpleProductId,
            long? fixedPriceOverride,
            ILogger logger,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(simpleProductId))
            {
                throw new ArgumentException("simpleProductId is required.", nameof(simpleProductId));
            }

            var activeLogger = logger ?? _logger;

            activeLogger.LogInformation("Fetching siblings for SimpleProductId={SimpleProductId}.", simpleProductId);

            IReadOnlyList<TapsiShopSibling> siblings = Array.Empty<TapsiShopSibling>();
            try
            {
                siblings = await _tapsiShopClient.GetSimpleProductSiblingsAsync(simpleProductId, cancellationToken);
            }
            catch (Exception ex)
            {
                activeLogger.LogError(ex, "Failed to fetch siblings for SimpleProductId={SimpleProductId}.", simpleProductId);
                throw;
            }

            if (siblings.Count == 0)
            {
                throw new InvalidOperationException($"No siblings returned for SimpleProductId={simpleProductId}.");
            }

            var selectedSibling = siblings.FirstOrDefault(s => s.IsCurrent) ?? siblings.First();
            var chosenPrice = ResolvePriceFromSibling(selectedSibling, fixedPriceOverride, _options, activeLogger);

            var item = new TapsiCreateSourceItem
            {
                SourceSimpleProductId = selectedSibling.SimpleProductId,
                BaseFinalPrice = chosenPrice
            };

            activeLogger.LogInformation(
                "Prepared item from SimpleProductId={Id}. Title={Title}, Variant={Variant}, Price={Price}",
                selectedSibling.SimpleProductId,
                selectedSibling.Title,
                selectedSibling.VariantSummary,
                chosenPrice);

            return new PreparedItem(item, selectedSibling);
        }

        private static long ResolvePriceFromSibling(
            TapsiShopSibling sibling,
            long? fixedPriceOverride,
            TapsiShopOptions options,
            ILogger logger)
        {
            if (fixedPriceOverride.HasValue)
            {
                logger.LogInformation("Using fixed price override: {Price}", fixedPriceOverride.Value);
                return fixedPriceOverride.Value;
            }

            if (sibling.Price.HasValue && sibling.Price.Value > 0)
            {
                logger.LogInformation("Using sibling price: {Price}", sibling.Price.Value);
                return sibling.Price.Value;
            }

            if (options.DefaultPrice > 0)
            {
                logger.LogInformation("Using default configured price: {Price}", options.DefaultPrice);
                return options.DefaultPrice;
            }

            logger.LogWarning("[TapsiShop.ItemCreator] Warning: no price provided (sibling/default). Using 0 as default.");
            return 0;
        }
    }

    public sealed record PreparedItem(TapsiCreateSourceItem Item, TapsiShopSibling Sibling);
}
