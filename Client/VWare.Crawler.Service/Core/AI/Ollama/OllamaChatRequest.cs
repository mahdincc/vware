using System.Text.Json.Serialization;

namespace VWare.Crawler.Service.Core.AI.Ollama;

/// <summary>
/// Request payload for Ollama /api/chat endpoint.
/// </summary>
public sealed record OllamaChatRequest
{
    [JsonPropertyName("model")]
    public required string Model { get; init; }

    [JsonPropertyName("messages")]
    public required IReadOnlyList<OllamaChatMessage> Messages { get; init; }

    /// <summary>
    /// Response format. Use "json" to enforce JSON-only output.
    /// </summary>
    [JsonPropertyName("format")]
    public string Format { get; init; } = "json";

    /// <summary>
    /// Whether to stream the response. Always false for our use case.
    /// </summary>
    [JsonPropertyName("stream")]
    public bool Stream { get; init; } = false;

    [JsonPropertyName("options")]
    public OllamaChatOptions? Options { get; init; }

    /// <summary>
    /// Creates a standard chat request with JSON format enforced.
    /// </summary>
    public static OllamaChatRequest Create(
        string model,
        string prompt,
        double? temperature = null,
        int? maxTokens = null)
    {
        return new OllamaChatRequest
        {
            Model = model,
            Messages = [new OllamaChatMessage { Role = "user", Content = prompt }],
            Format = "json",
            Stream = false,
            Options = new OllamaChatOptions
            {
                Temperature = temperature,
                NumPredict = maxTokens
            }
        };
    }
}

/// <summary>
/// Chat message in Ollama format.
/// </summary>
public sealed record OllamaChatMessage
{
    [JsonPropertyName("role")]
    public required string Role { get; init; }

    [JsonPropertyName("content")]
    public required string Content { get; init; }
}

/// <summary>
/// Optional parameters for Ollama requests.
/// </summary>
public sealed record OllamaChatOptions
{
    /// <summary>
    /// Temperature for sampling (0.0 - 1.0).
    /// </summary>
    [JsonPropertyName("temperature")]
    public double? Temperature { get; init; }

    /// <summary>
    /// Maximum number of tokens to generate.
    /// </summary>
    [JsonPropertyName("num_predict")]
    public int? NumPredict { get; init; }

    /// <summary>
    /// Random seed for reproducibility.
    /// </summary>
    [JsonPropertyName("seed")]
    public int? Seed { get; init; }

    /// <summary>
    /// Top-p sampling threshold.
    /// </summary>
    [JsonPropertyName("top_p")]
    public double? TopP { get; init; }

    /// <summary>
    /// Top-k sampling limit.
    /// </summary>
    [JsonPropertyName("top_k")]
    public int? TopK { get; init; }
}
