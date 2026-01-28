using System.Text.Json.Serialization;

namespace VWare.Crawler.Service.Core.AI.GapGpt;

/// <summary>
/// OpenAI-compatible chat completion request.
/// </summary>
public sealed record GapGptChatRequest
{
    [JsonPropertyName("model")]
    public required string Model { get; init; }

    [JsonPropertyName("messages")]
    public required IReadOnlyList<GapGptMessage> Messages { get; init; }

    [JsonPropertyName("max_tokens")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? MaxTokens { get; init; }

    [JsonPropertyName("temperature")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Temperature { get; init; }

    [JsonPropertyName("stream")]
    public bool Stream { get; init; } = false;

    [JsonPropertyName("response_format")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public GapGptResponseFormat? ResponseFormat { get; init; }

    public static GapGptChatRequest Create(
        string model,
        string userPrompt,
        double? temperature = null,
        int? maxTokens = null,
        bool jsonMode = false)
    {
        return new GapGptChatRequest
        {
            Model = model,
            Messages = [new GapGptMessage { Role = "user", Content = userPrompt }],
            Temperature = temperature,
            MaxTokens = maxTokens,
            ResponseFormat = jsonMode ? new GapGptResponseFormat { Type = "json_object" } : null
        };
    }

    public static GapGptChatRequest CreateWithSystem(
        string model,
        string systemPrompt,
        string userPrompt,
        double? temperature = null,
        int? maxTokens = null,
        bool jsonMode = false)
    {
        return new GapGptChatRequest
        {
            Model = model,
            Messages =
            [
                new GapGptMessage { Role = "system", Content = systemPrompt },
                new GapGptMessage { Role = "user", Content = userPrompt }
            ],
            Temperature = temperature,
            MaxTokens = maxTokens,
            ResponseFormat = jsonMode ? new GapGptResponseFormat { Type = "json_object" } : null
        };
    }
}

/// <summary>
/// Chat message in OpenAI format.
/// </summary>
public sealed record GapGptMessage
{
    [JsonPropertyName("role")]
    public required string Role { get; init; }

    [JsonPropertyName("content")]
    public required string Content { get; init; }
}

/// <summary>
/// Response format specification.
/// </summary>
public sealed record GapGptResponseFormat
{
    [JsonPropertyName("type")]
    public required string Type { get; init; }
}

/// <summary>
/// OpenAI-compatible chat completion response.
/// </summary>
public sealed record GapGptChatResponse
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = string.Empty;

    [JsonPropertyName("object")]
    public string Object { get; init; } = string.Empty;

    [JsonPropertyName("created")]
    public long Created { get; init; }

    [JsonPropertyName("model")]
    public string Model { get; init; } = string.Empty;

    [JsonPropertyName("choices")]
    public IReadOnlyList<GapGptChoice> Choices { get; init; } = [];

    [JsonPropertyName("usage")]
    public GapGptUsage? Usage { get; init; }

    /// <summary>
    /// Get the content of the first choice.
    /// </summary>
    public string? GetContent() => Choices.FirstOrDefault()?.Message?.Content;
}

/// <summary>
/// A completion choice.
/// </summary>
public sealed record GapGptChoice
{
    [JsonPropertyName("index")]
    public int Index { get; init; }

    [JsonPropertyName("message")]
    public GapGptMessage? Message { get; init; }

    [JsonPropertyName("finish_reason")]
    public string? FinishReason { get; init; }
}

/// <summary>
/// Token usage statistics.
/// </summary>
public sealed record GapGptUsage
{
    [JsonPropertyName("prompt_tokens")]
    public int PromptTokens { get; init; }

    [JsonPropertyName("completion_tokens")]
    public int CompletionTokens { get; init; }

    [JsonPropertyName("total_tokens")]
    public int TotalTokens { get; init; }
}

/// <summary>
/// OpenAI-compatible error response.
/// </summary>
public sealed record GapGptErrorResponse
{
    [JsonPropertyName("error")]
    public GapGptError? Error { get; init; }
}

/// <summary>
/// Error details.
/// </summary>
public sealed record GapGptError
{
    [JsonPropertyName("message")]
    public string Message { get; init; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; init; } = string.Empty;

    [JsonPropertyName("code")]
    public string? Code { get; init; }
}

/// <summary>
/// Result of a GapGPT API call with metadata.
/// </summary>
public sealed record GapGptResult
{
    /// <summary>
    /// Whether the request was successful.
    /// </summary>
    public required bool Success { get; init; }

    /// <summary>
    /// The response content if successful.
    /// </summary>
    public string? Content { get; init; }

    /// <summary>
    /// Error message if failed.
    /// </summary>
    public string? Error { get; init; }

    /// <summary>
    /// Which URL was used (primary or fallback).
    /// </summary>
    public string? UsedBaseUrl { get; init; }

    /// <summary>
    /// Whether fallback URL was used.
    /// </summary>
    public bool UsedFallback { get; init; }

    /// <summary>
    /// Total latency in milliseconds.
    /// </summary>
    public long LatencyMs { get; init; }

    /// <summary>
    /// Prompt tokens used.
    /// </summary>
    public int PromptTokens { get; init; }

    /// <summary>
    /// Completion tokens used.
    /// </summary>
    public int CompletionTokens { get; init; }

    /// <summary>
    /// Model used for the request.
    /// </summary>
    public string? Model { get; init; }

    public static GapGptResult Succeeded(
        string content,
        string usedBaseUrl,
        bool usedFallback,
        long latencyMs,
        GapGptUsage? usage,
        string? model) =>
        new()
        {
            Success = true,
            Content = content,
            UsedBaseUrl = usedBaseUrl,
            UsedFallback = usedFallback,
            LatencyMs = latencyMs,
            PromptTokens = usage?.PromptTokens ?? 0,
            CompletionTokens = usage?.CompletionTokens ?? 0,
            Model = model
        };

    public static GapGptResult Failed(string error, long latencyMs, bool usedFallback = false) =>
        new()
        {
            Success = false,
            Error = error,
            LatencyMs = latencyMs,
            UsedFallback = usedFallback
        };
}
