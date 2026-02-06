namespace VWare.Crawler.Service.Core.Enrichment.Handlers;

/// <summary>
/// Interface for enrichment request handlers.
/// Each handler processes a specific type of enrichment request.
/// </summary>
public interface IEnrichmentHandler
{
    /// <summary>
    /// The type of enrichment this handler processes.
    /// </summary>
    EnrichmentType HandlerType { get; }

    /// <summary>
    /// Handle the enrichment request using the LLM.
    /// </summary>
    /// <param name="request">The enrichment request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The enrichment result.</returns>
    Task<EnrichmentResult> HandleAsync(EnrichmentRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Create a fallback result when LLM is unavailable.
    /// </summary>
    /// <param name="request">The original request.</param>
    /// <returns>A fallback result with default values.</returns>
    EnrichmentResult CreateFallback(EnrichmentRequest request);
}
