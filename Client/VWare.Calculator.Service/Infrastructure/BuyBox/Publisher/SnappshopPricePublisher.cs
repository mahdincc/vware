using Serilog;

namespace VWare.Calculator.Service.Infrastructure.BuyBox.Publisher;

/// <summary>
/// Safely publishes BuyBox decisions to SnappShop Vendor Automation API.
/// Enforces safety guards: blocked reasons, min profit validation, rounding, batching.
/// </summary>
public class SnappshopPricePublisher
{
    private readonly PublisherConfiguration _config;
    private static readonly Serilog.ILogger _logger = Log.ForContext<SnappshopPricePublisher>();

    /// <summary>
    /// Maximum items per PATCH request.
    /// </summary>
    public const int MaxBatchSize = 100;

    /// <summary>
    /// Minimum valid price after rounding.
    /// </summary>
    public const decimal MinimumValidPrice = 1000m;

    /// <summary>
    /// Reasons that block publishing by default.
    /// </summary>
    private static readonly HashSet<BuyBoxSelectionReason> BlockedReasons = new()
    {
        BuyBoxSelectionReason.NoOffers,
        BuyBoxSelectionReason.NoMatchingOffers,
        BuyBoxSelectionReason.MinProfitViolation,
        BuyBoxSelectionReason.NoMatchingVariants
    };

    public SnappshopPricePublisher(PublisherConfiguration config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
    }

    /// <summary>
    /// Builds a PATCH payload from BuyBox decisions, applying all safety guards.
    /// </summary>
    /// <param name="requests">The publish requests to process.</param>
    /// <returns>Result containing approved items, rejected items, and batches.</returns>
    public PublishResult BuildPayload(IEnumerable<BuyBoxPublishRequest> requests)
    {
        var approved = new List<PriceUpdateItem>();
        var rejected = new List<RejectedItem>();

        foreach (var request in requests)
        {
            var validation = ValidateRequest(request);
            if (!validation.IsValid)
            {
                rejected.Add(new RejectedItem(request, validation.Reason));
                continue;
            }

            var roundedPrice = RoundTo1000(request.Decision.RecommendedPrice!.Value);

            // Reject if rounded price is below minimum
            if (roundedPrice < MinimumValidPrice)
            {
                rejected.Add(new RejectedItem(request,
                    $"Rounded price {roundedPrice} is below minimum {MinimumValidPrice}"));
                continue;
            }

            approved.Add(new PriceUpdateItem
            {
                VendorProductInfoId = request.VendorProductInfoId,
                Price = roundedPrice,
                OriginalRecommendedPrice = request.Decision.RecommendedPrice!.Value
            });
        }

        // Split into batches of max 100
        var batches = approved
            .Select((item, index) => new { item, index })
            .GroupBy(x => x.index / MaxBatchSize)
            .Select(g => g.Select(x => x.item).ToList())
            .ToList();

        return new PublishResult
        {
            Approved = approved,
            Rejected = rejected,
            Batches = batches
        };
    }

    /// <summary>
    /// Validates a publish request against all safety guards.
    /// </summary>
    /// <param name="request">The request to validate.</param>
    /// <returns>Validation result indicating if the request can be published.</returns>
    public ValidationResult ValidateRequest(BuyBoxPublishRequest request)
    {
        var decision = request.Decision;

        // Guard 1: Check VendorProductInfoId
        if (string.IsNullOrWhiteSpace(request.VendorProductInfoId))
        {
            return ValidationResult.Invalid("VendorProductInfoId is required");
        }

        // Guard 2: Check blocked reasons (based on Reason enum, not Success boolean)
        if (BlockedReasons.Contains(decision.Reason))
        {
            if (decision.Reason == BuyBoxSelectionReason.MinProfitViolation &&
                _config.AllowMinProfitViolationPublish)
            {
                // Allow if explicitly configured
            }
            else if (!decision.Success && _config.AllowNonSuccessPublish)
            {
                // Allow if explicitly configured for non-success
            }
            else
            {
                return ValidationResult.Invalid($"Blocked reason: {decision.Reason}");
            }
        }

        // Guard 3: RecommendedPrice must exist and be > 0
        if (!decision.RecommendedPrice.HasValue)
        {
            return ValidationResult.Invalid("RecommendedPrice is null");
        }

        if (decision.RecommendedPrice.Value <= 0)
        {
            return ValidationResult.Invalid($"RecommendedPrice {decision.RecommendedPrice} must be > 0");
        }

        // Guard 4: RecommendedPrice must be >= MinProfitPrice when both exist
        if (decision.RecommendedPrice.HasValue && decision.MinProfitPrice.HasValue)
        {
            if (decision.RecommendedPrice.Value < decision.MinProfitPrice.Value)
            {
                return ValidationResult.Invalid(
                    $"RecommendedPrice {decision.RecommendedPrice} < MinProfitPrice {decision.MinProfitPrice}");
            }
        }

        // Guard 5: Pre-check rounding - will the rounded price be >= minimum?
        var roundedPrice = RoundTo1000(decision.RecommendedPrice.Value);
        if (roundedPrice < MinimumValidPrice)
        {
            return ValidationResult.Invalid(
                $"Rounded price {roundedPrice} would be below minimum {MinimumValidPrice}");
        }

        return ValidationResult.Valid();
    }

    /// <summary>
    /// Rounds a price to the nearest 1000 (floor).
    /// </summary>
    /// <param name="price">The price to round.</param>
    /// <returns>Price rounded down to nearest 1000.</returns>
    public static decimal RoundTo1000(decimal price)
    {
        if (price <= 0) return 0;
        return Math.Floor(price / 1000m) * 1000m;
    }

    /// <summary>
    /// Checks if a reason is blocked by default.
    /// </summary>
    /// <param name="reason">The reason to check.</param>
    /// <returns>True if the reason blocks publishing.</returns>
    public static bool IsBlockedReason(BuyBoxSelectionReason reason)
    {
        return BlockedReasons.Contains(reason);
    }

    /// <summary>
    /// Logs the publish result for auditing.
    /// </summary>
    public void LogPublishResult(PublishResult result)
    {
        _logger.Information(
            "Publish payload built: {ApprovedCount} approved, {RejectedCount} rejected, {BatchCount} batches",
            result.Approved.Count,
            result.Rejected.Count,
            result.Batches.Count);

        foreach (var rejected in result.Rejected)
        {
            _logger.Warning(
                "Rejected publish request: {ProductId} ({VendorProductInfoId}) - {Reason}",
                rejected.Request.ProductId,
                rejected.Request.VendorProductInfoId,
                rejected.Reason);
        }
    }
}
