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
    public class TapsiItemCreatorService
    {
        private readonly TapsiTapsiApiClient _apiClient;
        private readonly ILogger<TapsiItemCreatorService> _logger;
        private readonly ICreatedItemsStore _createdItemsStore;
        private readonly decimal _markupMultiplier;

        public TapsiItemCreatorService(
            TapsiTapsiApiClient apiClient,
            ILogger<TapsiItemCreatorService> logger,
            ICreatedItemsStore createdItemsStore,
            IOptions<TapsiShopOptions> options)
        {
            _apiClient = apiClient;
            _logger = logger;
            _createdItemsStore = createdItemsStore;
            _markupMultiplier = 1m + (options.Value.MarkupPercent / 100m);
        }

        public async Task<bool> CreateAsync(
            IEnumerable<TapsiCreateSourceItem> sources,
            IReadOnlyList<ProductDetailFailure> productDetailFailures,
            CancellationToken cancellationToken = default,
            CreateSummaryContext? summaryContext = null)
        {
            var sourceList = sources.ToList();
            if (sourceList.Count == 0)
            {
                _logger.LogWarning("No source items provided.");
                return false;
            }

            summaryContext ??= new CreateSummaryContext
            {
                TotalInputCount = sourceList.Count,
                PreparationFailures = new List<PreCreationFailure>()
            };

            var preparationFailures = summaryContext.PreparationFailures ?? Array.Empty<PreCreationFailure>();
            var totalInputCount = summaryContext.TotalInputCount ?? sourceList.Count;

            var items = new List<TapsiCreateItemRequestItem>();

            foreach (var source in sourceList)
            {
                var baseFinalPriceToman = (decimal)source.BaseFinalPrice;
                var priceWithMarkupToman = baseFinalPriceToman * _markupMultiplier;
                var priceWithMarkupRialRaw = priceWithMarkupToman * 10m;
                var priceWithMarkupRial = RoundDownTo10((long)Math.Floor(priceWithMarkupRialRaw));
                var finalPriceTomanRounded = priceWithMarkupRial / 10m;
                var colorLabel = string.IsNullOrWhiteSpace(source.ColorName) ? "default" : source.ColorName;

                items.Add(new TapsiCreateItemRequestItem
                {
                    SourceSimpleProductId = source.SourceSimpleProductId,
                    OriginalPrice = priceWithMarkupRial,
                    FinalPrice = priceWithMarkupRial,
                    OnHandQty = 1,
                    PreparationTimeOnHourlyBasis = 59,
                    NewMultiplicationEffectiveAttributesValues = new Dictionary<string, string>(),
                    ClientProductId = source.ColorName ?? string.Empty
                });

                _logger.LogInformation(
                    "Prepared item {SourceId} ({ColorLabel}) with base price {BasePriceToman} Toman, final price {FinalPriceToman} Toman (mapped to {FinalPriceRial} Rial), qty {Qty}.",
                    source.SourceSimpleProductId,
                    colorLabel,
                    baseFinalPriceToman,
                    finalPriceTomanRounded,
                    priceWithMarkupRial,
                    1);
            }

            var createdItems = new List<(string SourceId, string? NewId)>();
            var failedItems = new List<(string SourceId, string Reason)>();
            var alreadyExistsItems = new List<(string SourceId, string Reason)>();
            string? lastExceptionsMessage = null;
            var aggregatedMessages = new List<string>();

            var createdIds = await _createdItemsStore.LoadAsync(cancellationToken);

            foreach (var item in items)
            {
                var sourceId = item.SourceSimpleProductId;
                if (long.TryParse(sourceId, out var parsedId) && createdIds.Contains(parsedId))
                {
                    var reason = "Already tracked as created.";
                    _logger.LogInformation("[Dedup] Skipping SourceId={SourceId} because it already exists.", sourceId);
                    alreadyExistsItems.Add((sourceId, reason));
                    continue;
                }

                var singleRequest = new TapsiCreateItemRequest
                {
                    Items = new List<TapsiCreateItemRequestItem> { item }
                };

                _logger.LogInformation("Sending create items request with 1 item(s): {Id}:{Price}", sourceId, item.FinalPrice);
                var result = await _apiClient.CreateItemsAsync(singleRequest, cancellationToken);
                if (!string.IsNullOrWhiteSpace(result.ExceptionsMessages))
                {
                    lastExceptionsMessage = result.ExceptionsMessages;
                }

                if (result.Messages != null)
                {
                    aggregatedMessages.AddRange(result.Messages.Where(m => !string.IsNullOrWhiteSpace(m)));
                }

                _logger.LogInformation(
                    "Tapsi create items response. StatusCode: {StatusCode}, Failed: {Failed}, Success: {Success}, Exceptions: {Exceptions}",
                    result.StatusCode,
                    string.Join(",", result.FailedToCloneProductsIdList ?? Array.Empty<string>()),
                    string.Join(",", result.SuccessfullyCloneProductsIdList ?? Array.Empty<string>()),
                    result.ExceptionsMessages ?? "(none)");

                var failedSet = new HashSet<string>(result.FailedToCloneProductsIdList ?? Array.Empty<string>());
                var successList = result.SuccessfullyCloneProductsIdList ?? Array.Empty<string>();

                if (failedSet.Contains(sourceId))
                {
                    var reason = BuildFailureReason(result);
                    if (IsAlreadyExists(reason))
                    {
                        alreadyExistsItems.Add((sourceId, reason));
                        if (long.TryParse(sourceId, out parsedId))
                        {
                            createdIds.Add(parsedId);
                        }
                    }
                    else
                    {
                        failedItems.Add((sourceId, reason));
                    }

                    continue;
                }

                if (successList.Length > 0)
                {
                    createdItems.Add((sourceId, successList[0]));
                    if (long.TryParse(sourceId, out parsedId))
                    {
                        createdIds.Add(parsedId);
                    }

                    continue;
                }

                var fallbackReason = BuildFailureReason(result);
                if (IsAlreadyExists(fallbackReason))
                {
                    alreadyExistsItems.Add((sourceId, fallbackReason));
                    if (long.TryParse(sourceId, out parsedId))
                    {
                        createdIds.Add(parsedId);
                    }
                }
                else
                {
                    failedItems.Add((sourceId, fallbackReason));
                }
            }

            await _createdItemsStore.SaveAsync(createdIds, cancellationToken);

            LogSummary(
                totalInputCount,
                sourceList.Count,
                createdItems,
                alreadyExistsItems,
                failedItems,
                preparationFailures,
                productDetailFailures,
                lastExceptionsMessage,
                aggregatedMessages.ToArray());

            return createdItems.Count > 0;
        }

        private static long RoundDownTo10(long value) => (value / 10) * 10;

        private static bool IsAlreadyExists(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                return false;
            }

            reason = reason.ToLowerInvariant();
            return reason.Contains("exist") || reason.Contains("already") || reason.Contains("эдэз") || reason.Contains("в?йЯй?");
        }

        private static string BuildFailureReason(TapsiCreateItemsResult result)
        {
            if (!string.IsNullOrWhiteSpace(result.ExceptionsMessages))
            {
                return result.ExceptionsMessages;
            }

            if (result.Messages?.Length > 0)
            {
                return string.Join(" | ", result.Messages);
            }

            return "Not reported as successful by API.";
        }

        private void LogSummary(
            int totalInput,
            int parsedSourceCount,
            List<(string SourceId, string? NewId)> createdItems,
            List<(string SourceId, string Reason)> alreadyExistsItems,
            List<(string SourceId, string Reason)> failedItems,
            IReadOnlyList<PreCreationFailure> preCreationFailures,
            IReadOnlyList<ProductDetailFailure> productDetailFailures,
            string? exceptionsMessages,
            string[]? messages)
        {
            var createdCount = createdItems.Count;
            var alreadyExistsCount = alreadyExistsItems.Count;
            var preCreationFailureCount = preCreationFailures.Count;
            var failedCount = failedItems.Count + preCreationFailureCount;

            _logger.LogInformation("==== TapsiShop ItemCreator Summary ====");
            _logger.LogInformation("Total input products: {Total}", totalInput);
            _logger.LogInformation("Parsed source items: {Parsed}", parsedSourceCount);
            _logger.LogInformation("Created: {Created}", createdCount);
            _logger.LogInformation("Already existed (skipped): {Skipped}", alreadyExistsCount);
            _logger.LogInformation("Failed: {Failed}", failedCount);

            Console.WriteLine("==== TapsiShop ItemCreator Summary ====");
            Console.WriteLine($"Total input products: {totalInput}");
            Console.WriteLine($"Parsed source items: {parsedSourceCount}");
            Console.WriteLine($"Created: {createdCount}");
            Console.WriteLine($"Already existed (skipped): {alreadyExistsCount}");
            Console.WriteLine($"Failed: {failedCount}");

            if (preCreationFailures.Count > 0)
            {
                _logger.LogInformation("Preparation failures: {Count}", preCreationFailureCount);
                Console.WriteLine();
                Console.WriteLine("Preparation failures:");
                foreach (var failure in preCreationFailures)
                {
                    _logger.LogInformation("- SourceId: {SourceId} (reason: {Reason})", failure.SourceId, failure.Reason);
                    Console.WriteLine($"- SourceId: {failure.SourceId} (reason: {failure.Reason})");
                    if (!string.IsNullOrWhiteSpace(failure.Context))
                    {
                        _logger.LogInformation("  Context: {Context}", failure.Context);
                    }
                }
            }

            if (productDetailFailures.Count > 0)
            {
                var guestTokenFailures = productDetailFailures.Count(f => f.IsGuestTokenMissing);
                var networkFailures = productDetailFailures.Count(f => f.IsNetworkFailure && !f.IsGuestTokenMissing);
                var apiFailures = productDetailFailures.Count - guestTokenFailures - networkFailures;

                _logger.LogInformation(
                    "Product detail failures: total={Total}, guestTokenMissing={GuestTokenMissing}, network={NetworkCount}, api={ApiCount}",
                    productDetailFailures.Count,
                    guestTokenFailures,
                    networkFailures,
                    apiFailures);

                Console.WriteLine();
                Console.WriteLine("Product detail failures:");
                Console.WriteLine($"- Guest token missing: {guestTokenFailures}");
                Console.WriteLine($"- Network errors: {networkFailures}");
                Console.WriteLine($"- API errors: {apiFailures}");

                foreach (var failure in productDetailFailures)
                {
                    var typeLabel = failure.IsGuestTokenMissing ? "guest token missing" :
                        failure.IsNetworkFailure ? "network" :
                        "api";
                    _logger.LogInformation(
                        "- HSIN={Hsin}, StoreId={StoreId}, Type={Type}. Reason: {Reason}",
                        failure.Hsin,
                        failure.StoreId,
                        typeLabel,
                        failure.Reason);
                    Console.WriteLine($"- HSIN: {failure.Hsin}, StoreId: {failure.StoreId}, Type: {typeLabel}. Reason: {failure.Reason}");
                }
            }

            if (!string.IsNullOrWhiteSpace(exceptionsMessages) || (messages?.Length ?? 0) > 0)
            {
                Console.WriteLine();
                Console.WriteLine("Exception messages:");
                _logger.LogInformation("Exception messages:");
                if (!string.IsNullOrWhiteSpace(exceptionsMessages))
                {
                    Console.WriteLine($"- {exceptionsMessages}");
                    _logger.LogInformation("- {Message}", exceptionsMessages);
                }

                if (messages != null)
                {
                    foreach (var msg in messages)
                    {
                        if (string.IsNullOrWhiteSpace(msg))
                        {
                            continue;
                        }
                        Console.WriteLine($"- {msg}");
                        _logger.LogInformation("- {Message}", msg);
                    }
                }
            }

            if (createdItems.Count > 0)
            {
                _logger.LogInformation("Created items:");
                Console.WriteLine();
                Console.WriteLine("Created items:");
                foreach (var item in createdItems)
                {
                    _logger.LogInformation("- SourceId: {SourceId} -> NewId: {NewId}", item.SourceId, item.NewId ?? "(unknown)");
                    Console.WriteLine($"- SourceId: {item.SourceId} -> NewId: {item.NewId ?? "(unknown)"}");
                }
            }

            if (alreadyExistsItems.Count > 0)
            {
                _logger.LogInformation("Already existed (skipped):");
                Console.WriteLine();
                Console.WriteLine("Already existed (skipped):");
                foreach (var item in alreadyExistsItems)
                {
                    _logger.LogInformation("- SourceId: {SourceId} (reason: {Reason})", item.SourceId, item.Reason);
                    Console.WriteLine($"- SourceId: {item.SourceId} (reason: {item.Reason})");
                }
            }

            if (failedItems.Count > 0)
            {
                _logger.LogInformation("Failed items:");
                Console.WriteLine();
                Console.WriteLine("Failed items:");
                foreach (var item in failedItems)
                {
                    _logger.LogInformation("- SourceId: {SourceId} (reason: {Reason})", item.SourceId, item.Reason);
                    Console.WriteLine($"- SourceId: {item.SourceId} (reason: {item.Reason})");
                }
            }

            Console.WriteLine("=======================================");
            _logger.LogInformation("=======================================");
        }
    }
}
