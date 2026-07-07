using System.Text.Json;
using Microsoft.Extensions.Logging;
using VWare.Crawler.Service.Core.AI;

namespace VWare.Crawler.Service.Core.Enrichment.Handlers;

/// <summary>
/// Handler for classifying and triaging crawl errors.
/// </summary>
public sealed class ErrorTriageHandler : IEnrichmentHandler
{
    private readonly IOllamaClient _ollamaClient;
    private readonly ILogger<ErrorTriageHandler> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public ErrorTriageHandler(
        IOllamaClient ollamaClient,
        ILogger<ErrorTriageHandler> logger)
    {
        _ollamaClient = ollamaClient;
        _logger = logger;
    }

    public EnrichmentType HandlerType => EnrichmentType.ErrorTriage;

    public async Task<EnrichmentResult> HandleAsync(EnrichmentRequest request, CancellationToken cancellationToken)
    {
        if (request is not ErrorTriageRequest etr)
        {
            return ErrorTriageResult.Failed(request.CorrelationId, "Invalid request type");
        }

        var prompt = BuildPrompt(etr);

        try
        {
            var response = await _ollamaClient.SendChatAsync(prompt, cancellationToken);
            return ParseResponse(etr.CorrelationId, response);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex,
                "ErrorTriage parse failed correlationId={CorrelationId}",
                etr.CorrelationId);
            return ErrorTriageResult.Failed(etr.CorrelationId, "JSON parse error");
        }
    }

    public EnrichmentResult CreateFallback(EnrichmentRequest request)
    {
        if (request is not ErrorTriageRequest etr)
        {
            return ErrorTriageResult.Failed(request.CorrelationId, "Invalid request type");
        }

        // Simple rule-based fallback
        var (category, severity, isTransient) = ClassifyBasic(etr);

        return new ErrorTriageResult
        {
            CorrelationId = etr.CorrelationId,
            Success = true,
            IsFallback = true,
            Category = category,
            Severity = severity,
            SuggestedAction = "Manual investigation required",
            IsTransient = isTransient
        };
    }

    private static (string category, string severity, bool isTransient) ClassifyBasic(ErrorTriageRequest request)
    {
        return request.HttpStatus switch
        {
            429 => ("rate_limiting", "medium", true),
            >= 500 and < 600 => ("server_error", "high", true),
            403 => ("blocked", "high", false),
            404 => ("not_found", "low", false),
            _ when request.ErrorType.Contains("Timeout", StringComparison.OrdinalIgnoreCase) =>
                ("timeout", "medium", true),
            _ when request.ErrorType.Contains("HttpRequest", StringComparison.OrdinalIgnoreCase) =>
                ("network_error", "medium", true),
            _ => ("unknown", "medium", false)
        };
    }

    private static string BuildPrompt(ErrorTriageRequest request)
    {
        return $$"""
            Classify this crawler error and suggest an action.

            Error Type: {{request.ErrorType}}
            HTTP Status: {{request.HttpStatus?.ToString() ?? "N/A"}}
            Message: {{request.ErrorMessage}}
            Shop: {{request.Shop}}
            URL: {{request.Url}}
            Attempt: {{request.AttemptNo}}/{{request.MaxAttempts}}
            Duration: {{request.DurationMs?.ToString() ?? "N/A"}}ms

            Categories: rate_limiting, network_error, parse_failure, blocked, timeout, server_error, not_found, unknown

            Respond with JSON only:
            {
              "category": "string",
              "severity": "low" | "medium" | "high" | "critical",
              "suggestedAction": "specific actionable suggestion",
              "isTransient": true | false
            }
            """;
    }

    private static ErrorTriageResult ParseResponse(string correlationId, string response)
    {
        using var doc = JsonDocument.Parse(response);
        var root = doc.RootElement;

        return new ErrorTriageResult
        {
            CorrelationId = correlationId,
            Success = true,
            Category = GetStringOrNull(root, "category"),
            Severity = GetStringOrNull(root, "severity"),
            SuggestedAction = GetStringOrNull(root, "suggestedAction"),
            IsTransient = GetBoolOrNull(root, "isTransient")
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
