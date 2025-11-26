using Microsoft.Extensions.Logging;
using TapsiShop.ItemCreator.Models;

namespace TapsiShop.ItemCreator.Services
{
    public class TapsiItemCreatorService
    {
        private readonly TapsiTapsiApiClient _apiClient;
        private readonly ILogger<TapsiItemCreatorService> _logger;

        public TapsiItemCreatorService(
            TapsiTapsiApiClient apiClient,
            ILogger<TapsiItemCreatorService> logger)
        {
            _apiClient = apiClient;
            _logger = logger;
        }

        public async Task<bool> CreateAsync(IEnumerable<TapsiCreateSourceItem> sources, CancellationToken cancellationToken = default)
        {
            var sourceList = sources.ToList();
            if (sourceList.Count == 0)
            {
                _logger.LogWarning("No source items provided.");
                return false;
            }

            var items = new List<TapsiCreateItemRequestItem>();

            foreach (var source in sourceList)
            {
                var originalPrice = RoundDownTo10((long)Math.Round(source.BaseFinalPrice * 1.3));
                var finalPrice = originalPrice;

                items.Add(new TapsiCreateItemRequestItem
                {
                    SourceSimpleProductId = source.SourceSimpleProductId,
                    OriginalPrice = originalPrice,
                    FinalPrice = finalPrice,
                    OnHandQty = 1,
                    PreparationTimeOnHourlyBasis = 59,
                    NewMultiplicationEffectiveAttributesValues = new Dictionary<string, string>(),
                    ClientProductId = string.Empty
                });

                _logger.LogInformation("Prepared item {SourceId} with price {Price} and qty {Qty}.", source.SourceSimpleProductId, originalPrice, 1);
            }

            var request = new TapsiCreateItemRequest
            {
                Items = items
            };

            return await _apiClient.CreateItemsAsync(request, cancellationToken);
        }

        private static long RoundDownTo10(long value) => (value / 10) * 10;
    }
}
