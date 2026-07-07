using System.Text.Json;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Core.AI;

namespace VWare.Crawler.Service.Core.Enrichment.Handlers;

/// <summary>
/// Handler for enriching QA records with summaries.
/// </summary>
public sealed class QaEnrichmentHandler : IEnrichmentHandler
{
    private readonly IOllamaClient _ollamaClient;
    private readonly ILogger<QaEnrichmentHandler> _logger;

    public QaEnrichmentHandler(
        IOllamaClient ollamaClient,
        ILogger<QaEnrichmentHandler> logger)
    {
        _ollamaClient = ollamaClient;
        _logger = logger;
    }

    public EnrichmentType HandlerType => EnrichmentType.QaEnrichment;

    public async Task<EnrichmentResult> HandleAsync(EnrichmentRequest request, CancellationToken cancellationToken)
    {
        if (request is not QaEnrichmentRequest qer)
        {
            return QaEnrichmentResult.Failed(request.CorrelationId, "Invalid request type");
        }

        var prompt = BuildPrompt(qer);

        try
        {
            var response = await _ollamaClient.SendChatAsync(prompt, cancellationToken);
            return ParseResponse(qer.CorrelationId, response);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex,
                "QaEnrichment parse failed correlationId={CorrelationId}",
                qer.CorrelationId);
            return QaEnrichmentResult.Failed(qer.CorrelationId, "JSON parse error");
        }
    }

    public EnrichmentResult CreateFallback(EnrichmentRequest request)
    {
        if (request is not QaEnrichmentRequest qer)
        {
            return QaEnrichmentResult.Failed(request.CorrelationId, "Invalid request type");
        }

        var category = qer.Outcome.ToLowerInvariant() switch
        {
            "ok" or "success" => "success",
            "timeout" => "transient_error",
            "failed" when qer.HttpStatus is 429 or >= 500 => "transient_error",
            "failed" => "persistent_error",
            _ => "investigation_needed"
        };

        return QaEnrichmentResult.Fallback(qer.CorrelationId, category);
    }

    private static string BuildPrompt(QaEnrichmentRequest request)
    {
        return $$"""
            Summarize this QA record for quick review.

            Title: {{request.Title}}
            Shop: {{request.Shop}}
            Outcome: {{request.Outcome}}
            Error: {{request.ErrorType ?? "N/A"}}
            HTTP Status: {{request.HttpStatus?.ToString() ?? "N/A"}}
            Notes: {{request.Notes ?? "N/A"}}

            Respond with JSON only:
            {
              "summary": "1 sentence summary",
              "actionRequired": true | false,
              "category": "success" | "transient_error" | "persistent_error" | "investigation_needed"
            }
            """;
    }

    private static QaEnrichmentResult ParseResponse(string correlationId, string response)
    {
        using var doc = JsonDocument.Parse(response);
        var root = doc.RootElement;

        return new QaEnrichmentResult
        {
            CorrelationId = correlationId,
            Success = true,
            Summary = GetStringOrNull(root, "summary"),
            ActionRequired = GetBoolOrNull(root, "actionRequired"),
            Category = GetStringOrNull(root, "category")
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

    private static bool? GetBoolOrNull(JsonElement element, string propertyName)
    {
        if (element.TryGetProperty(propertyName, out var prop))
        {
            if (prop.ValueKind == JsonValueKind.True) return true;
            if (prop.ValueKind == JsonValueKind.False) return false;
        }
        return null;
    }
}
