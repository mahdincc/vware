using System.Text.Json;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Core.AI;

namespace VWare.Crawler.Service.Core.Enrichment.Handlers;

/// <summary>
/// Handler for generating human-readable match explanations.
/// </summary>
public sealed class MatchExplanationHandler : IEnrichmentHandler
{
    private readonly IOllamaClient _ollamaClient;
    private readonly ILogger<MatchExplanationHandler> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public MatchExplanationHandler(
        IOllamaClient ollamaClient,
        ILogger<MatchExplanationHandler> logger)
    {
        _ollamaClient = ollamaClient;
        _logger = logger;
    }

    public EnrichmentType HandlerType => EnrichmentType.MatchExplanation;

    public async Task<EnrichmentResult> HandleAsync(EnrichmentRequest request, CancellationToken cancellationToken)
    {
        if (request is not MatchExplanationRequest mer)
        {
            return MatchExplanationResult.Failed(request.CorrelationId, "Invalid request type");
        }

        var prompt = BuildPrompt(mer);

        try
        {
            var response = await _ollamaClient.SendChatAsync(prompt, cancellationToken);
            return ParseResponse(mer.CorrelationId, response);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex,
                "MatchExplanation parse failed correlationId={CorrelationId}",
                mer.CorrelationId);
            return MatchExplanationResult.Failed(mer.CorrelationId, "JSON parse error");
        }
    }

    public EnrichmentResult CreateFallback(EnrichmentRequest request)
    {
        if (request is not MatchExplanationRequest mer)
        {
            return MatchExplanationResult.Failed(request.CorrelationId, "Invalid request type");
        }

        var explanation = mer.PassesHardChecks
            ? $"Match score: {mer.Score:F1}/10. Products appear similar."
            : $"Products rejected (score: {mer.Score:F1}/10). Reasons: {string.Join(", ", mer.RejectionReasons)}";

        return MatchExplanationResult.Fallback(mer.CorrelationId, explanation);
    }

    private static string BuildPrompt(MatchExplanationRequest request)
    {
        var sourceVariants = request.SourceFeatures.Variants.Count > 0
            ? string.Join(", ", request.SourceFeatures.Variants)
            : "none";
        var candidateVariants = request.CandidateFeatures.Variants.Count > 0
            ? string.Join(", ", request.CandidateFeatures.Variants)
            : "none";

        return $$"""
            You are analyzing a product matching result for an Iranian e-commerce crawler.

            SOURCE PRODUCT:
            - Title: {{request.SourceFeatures.Title ?? "unknown"}}
            - Brand: {{request.SourceFeatures.Brand ?? "unknown"}}
            - Model: {{request.SourceFeatures.Model ?? "unknown"}}
            - Storage: {{(request.SourceFeatures.StorageGb.HasValue ? $"{request.SourceFeatures.StorageGb}GB" : "unknown")}}
            - RAM: {{(request.SourceFeatures.RamGb.HasValue ? $"{request.SourceFeatures.RamGb}GB" : "unknown")}}
            - Variants: {{sourceVariants}}

            CANDIDATE PRODUCT:
            - Title: {{request.CandidateFeatures.Title ?? "unknown"}}
            - Brand: {{request.CandidateFeatures.Brand ?? "unknown"}}
            - Model: {{request.CandidateFeatures.Model ?? "unknown"}}
            - Storage: {{(request.CandidateFeatures.StorageGb.HasValue ? $"{request.CandidateFeatures.StorageGb}GB" : "unknown")}}
            - RAM: {{(request.CandidateFeatures.RamGb.HasValue ? $"{request.CandidateFeatures.RamGb}GB" : "unknown")}}
            - Variants: {{candidateVariants}}

            MATCH RESULT:
            - Score: {{request.Score:F1}}/10
            - Passes Hard Checks: {{request.PassesHardChecks}}
            - Rejection Reasons: {{(request.RejectionReasons.Count > 0 ? string.Join(", ", request.RejectionReasons) : "none")}}

            Explain this match result in plain Persian/English for a QA reviewer.
            Respond with JSON only:
            {
              "explanation": "1-2 sentence explanation",
              "confidence": "high" | "medium" | "low",
              "keyFactors": ["factor1", "factor2"]
            }
            """;
    }

    private static MatchExplanationResult ParseResponse(string correlationId, string response)
    {
        using var doc = JsonDocument.Parse(response);
        var root = doc.RootElement;

        return new MatchExplanationResult
        {
            CorrelationId = correlationId,
            Success = true,
            Explanation = GetStringOrNull(root, "explanation"),
            Confidence = GetStringOrNull(root, "confidence"),
            KeyFactors = GetStringList(root, "keyFactors")
        };
    }

    private static string? GetStringOrNull(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String)
        {
            return prop.GetString();
        }
        return null;
    }

    private static List<string> GetStringList(JsonElement element, string propertyName)
    {
        var list = new List<string>();
        if (element.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in prop.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String && item.GetString() is { } value)
                {
                    list.Add(value);
                }
            }
        }
        return list;
    }
}
