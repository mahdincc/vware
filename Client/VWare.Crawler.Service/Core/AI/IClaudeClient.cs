namespace VWare.Crawler.Service.Core.AI;

/// <summary>
/// Interface for Claude AI operations in the crawler service.
/// </summary>
public interface IClaudeClient
{
    /// <summary>
    /// Extracts product features from title and available metadata using AI.
    /// </summary>
    /// <param name="title">Product title.</param>
    /// <param name="metadata">Optional additional metadata (attributes, specs).</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Extracted product features.</returns>
    Task<ProductFeatures> ExtractFeaturesAsync(
        string title,
        IDictionary<string, string>? metadata = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Compares two products and returns a match score.
    /// </summary>
    /// <param name="source">Source product features.</param>
    /// <param name="candidate">Candidate product features.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Match result with score and reasoning.</returns>
    Task<FeatureMatchResult> CompareProductsAsync(
        ProductFeatures source,
        ProductFeatures candidate,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Generates search queries for finding a product on a target shop.
    /// </summary>
    /// <param name="features">Source product features.</param>
    /// <param name="targetShop">Target shop name for query optimization.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>List of search queries to try, ordered by specificity.</returns>
    Task<IReadOnlyList<string>> GenerateSearchQueriesAsync(
        ProductFeatures features,
        string targetShop,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Analyzes HTML content to extract product information.
    /// </summary>
    /// <param name="html">HTML content of product page.</param>
    /// <param name="url">URL of the page.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Extracted product features.</returns>
    Task<ProductFeatures> ExtractFromHtmlAsync(
        string html,
        string url,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks if the Claude client is available and configured.
    /// </summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Sends a raw prompt to Claude and returns the response.
    /// </summary>
    /// <param name="prompt">The prompt to send.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Claude's response text.</returns>
    Task<string> SendPromptAsync(
        string prompt,
        CancellationToken cancellationToken = default);
}
