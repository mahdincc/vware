namespace VWare.Calculator.Service.Infrastructure.BuyBox.Publisher;

/// <summary>
/// Configuration for the SnappShop price publisher.
/// </summary>
public class PublisherConfiguration
{
    /// <summary>
    /// Allow publishing for non-success decisions (not recommended).
    /// </summary>
    public bool AllowNonSuccessPublish { get; set; } = false;

    /// <summary>
    /// Allow publishing when minimum profit is violated (not recommended).
    /// </summary>
    public bool AllowMinProfitViolationPublish { get; set; } = false;

    /// <summary>
    /// The VWare vendor ID for the SnappShop API.
    /// </summary>
    public string VendorId { get; set; } = "";
}

/// <summary>
/// Request to publish a BuyBox decision to SnappShop.
/// </summary>
public record BuyBoxPublishRequest(
    string VendorProductInfoId,
    string ProductId,
    BuyBoxSelectionResult Decision);

/// <summary>
/// Result of building a publish payload.
/// </summary>
public class PublishResult
{
    /// <summary>
    /// Items approved for publishing.
    /// </summary>
    public List<PriceUpdateItem> Approved { get; set; } = new();

    /// <summary>
    /// Items rejected by safety guards.
    /// </summary>
    public List<RejectedItem> Rejected { get; set; } = new();

    /// <summary>
    /// Approved items split into batches of max 100.
    /// </summary>
    public List<List<PriceUpdateItem>> Batches { get; set; } = new();
}

/// <summary>
/// A single price update item for the PATCH payload.
/// </summary>
public class PriceUpdateItem
{
    /// <summary>
    /// Vendor product info ID from SnappShop.
    /// </summary>
    public string VendorProductInfoId { get; set; } = "";

    /// <summary>
    /// Rounded price in Toman.
    /// </summary>
    public decimal Price { get; set; }

    /// <summary>
    /// Original recommended price before rounding.
    /// </summary>
    public decimal OriginalRecommendedPrice { get; set; }
}

/// <summary>
/// An item rejected by safety guards.
/// </summary>
public record RejectedItem(BuyBoxPublishRequest Request, string Reason);

/// <summary>
/// Result of validating a publish request.
/// </summary>
public class ValidationResult
{
    /// <summary>
    /// Whether the request is valid for publishing.
    /// </summary>
    public bool IsValid { get; private set; }

    /// <summary>
    /// Reason for rejection if not valid.
    /// </summary>
    public string Reason { get; private set; } = "";

    /// <summary>
    /// Creates a valid result.
    /// </summary>
    public static ValidationResult Valid() => new() { IsValid = true };

    /// <summary>
    /// Creates an invalid result with a reason.
    /// </summary>
    public static ValidationResult Invalid(string reason) => new() { IsValid = false, Reason = reason };
}

/// <summary>
/// Result of publishing a batch.
/// </summary>
public class BatchResult
{
    /// <summary>
    /// Whether the batch was published successfully.
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Number of items in the batch.
    /// </summary>
    public int ItemCount { get; set; }

    /// <summary>
    /// Whether the batch was skipped (e.g., no client configured).
    /// </summary>
    public bool Skipped { get; set; }

    /// <summary>
    /// Error message if failed.
    /// </summary>
    public string? Error { get; set; }
}
