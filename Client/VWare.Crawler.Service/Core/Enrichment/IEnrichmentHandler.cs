namespace VWare.Crawler.Service.Core.Enrichment;

/// <summary>
/// Handler for processing enrichment requests of a specific type.
/// </summary>
public interface IEnrichmentHandler
{
    /// <summary>
    /// The type of enrichment this handler processes.
    /// </summary>
    EnrichmentType HandlerType { get; }

    /// <summary>
    /// Process an enrichment request.
    /// </summary>
    /// <param name="request">The request to process.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The enrichment result.</returns>
    Task<EnrichmentResult> HandleAsync(EnrichmentRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Generate a fallback result when LLM is unavailable.
    /// </summary>
    /// <param name="request">The original request.</param>
    /// <returns>A fallback result.</returns>
    EnrichmentResult CreateFallback(EnrichmentRequest request);
}
