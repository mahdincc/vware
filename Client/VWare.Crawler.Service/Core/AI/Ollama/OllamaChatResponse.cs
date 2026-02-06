using System.Text.Json.Serialization;

namespace VWare.Crawler.Service.Core.AI.Ollama;

/// <summary>
/// Response from Ollama /api/chat endpoint.
/// </summary>
public sealed record OllamaChatResponse
{
    [JsonPropertyName("model")]
    public string Model { get; init; } = string.Empty;

    [JsonPropertyName("created_at")]
    public string CreatedAt { get; init; } = string.Empty;

    /// <summary>
    /// The assistant's response message.
    /// Content field contains the JSON response we need.
    /// </summary>
    [JsonPropertyName("message")]
    public OllamaChatMessage? Message { get; init; }

    /// <summary>
    /// IMPORTANT: Must be ignored. Contains model's reasoning trace.
    /// We only consume message.content for actual output.
    /// </summary>
    [JsonPropertyName("thinking")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Thinking { get; init; }

    /// <summary>
    /// Whether the response is complete.
    /// </summary>
    [JsonPropertyName("done")]
    public bool Done { get; init; }

    /// <summary>
    /// Total duration in nanoseconds.
    /// </summary>
    [JsonPropertyName("total_duration")]
    public long TotalDurationNs { get; init; }

    /// <summary>
    /// Time spent loading the model in nanoseconds.
    /// </summary>
    [JsonPropertyName("load_duration")]
    public long LoadDurationNs { get; init; }

    /// <summary>
    /// Number of tokens in the prompt.
    /// </summary>
    [JsonPropertyName("prompt_eval_count")]
    public int PromptEvalCount { get; init; }

    /// <summary>
    /// Time spent evaluating the prompt in nanoseconds.
    /// </summary>
    [JsonPropertyName("prompt_eval_duration")]
    public long PromptEvalDurationNs { get; init; }

    /// <summary>
    /// Number of tokens in the response.
    /// </summary>
    [JsonPropertyName("eval_count")]
    public int EvalCount { get; init; }

    /// <summary>
    /// Time spent generating the response in nanoseconds.
    /// </summary>
    [JsonPropertyName("eval_duration")]
    public long EvalDurationNs { get; init; }

    /// <summary>
    /// Gets the content from the message, or null if not available.
    /// This is the primary accessor for LLM output.
    /// </summary>
    public string? GetContent() => Message?.Content;

    /// <summary>
    /// Total duration in milliseconds (converted from nanoseconds).
    /// </summary>
    public long TotalDurationMs => TotalDurationNs / 1_000_000;

    /// <summary>
    /// Total tokens (prompt + response).
    /// </summary>
    public int TotalTokens => PromptEvalCount + EvalCount;
}
