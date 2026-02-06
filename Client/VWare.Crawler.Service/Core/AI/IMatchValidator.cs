namespace VWare.Crawler.Service.Core.AI;

/// <summary>
/// Secondary validation layer for product matches.
/// Validates candidates found by the primary matcher (ClaudeLinkMatcher or UnifiedSupplierMatcher)
/// using a cheaper/faster LLM (GapGPT) to catch false positives.
/// </summary>
public interface IMatchValidator
{
    /// <summary>
    /// Whether the validator is available and ready to process requests.
    /// Returns false if GapGPT is unavailable or validation is disabled.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Validates whether a candidate match is correct.
    /// </summary>
    /// <param name="request">The validation request containing source and candidate details.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Validation result with approval/rejection and confidence score.</returns>
    Task<MatchValidationResult> ValidateMatchAsync(
        MatchValidationRequest request,
        CancellationToken cancellationToken = default);
}
