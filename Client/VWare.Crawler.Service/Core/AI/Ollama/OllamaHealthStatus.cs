using System.Text.Json.Serialization;

namespace VWare.Crawler.Service.Core.AI.Ollama;

/// <summary>
/// Response from Ollama health/version endpoints.
/// </summary>
public sealed record OllamaHealthStatus
{
    /// <summary>
    /// Whether the service is reachable and responding.
    /// </summary>
    public bool IsHealthy { get; init; }

    /// <summary>
    /// Ollama version if available.
    /// </summary>
    public string? Version { get; init; }

    /// <summary>
    /// Error message if health check failed.
    /// </summary>
    public string? Error { get; init; }

    /// <summary>
    /// Time taken for health check in milliseconds.
    /// </summary>
    public long LatencyMs { get; init; }

    /// <summary>
    /// List of available models if queried.
    /// </summary>
    public IReadOnlyList<string> AvailableModels { get; init; } = [];

    public static OllamaHealthStatus Healthy(string? version, long latencyMs) =>
        new()
        {
            IsHealthy = true,
            Version = version,
            LatencyMs = latencyMs
        };

    public static OllamaHealthStatus Unhealthy(string error, long latencyMs) =>
        new()
        {
            IsHealthy = false,
            Error = error,
            LatencyMs = latencyMs
        };
}

/// <summary>
/// Response from /api/tags endpoint listing available models.
/// </summary>
public sealed record OllamaModelsResponse
{
    [JsonPropertyName("models")]
    public IReadOnlyList<OllamaModelInfo> Models { get; init; } = [];
}

/// <summary>
/// Individual model information from Ollama.
/// </summary>
public sealed record OllamaModelInfo
{
    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    [JsonPropertyName("model")]
    public string Model { get; init; } = string.Empty;

    [JsonPropertyName("modified_at")]
    public string ModifiedAt { get; init; } = string.Empty;

    [JsonPropertyName("size")]
    public long Size { get; init; }

    [JsonPropertyName("digest")]
    public string Digest { get; init; } = string.Empty;
}
