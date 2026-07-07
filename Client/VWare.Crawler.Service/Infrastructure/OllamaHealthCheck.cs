using Microsoft.Extensions.Diagnostics.HealthChecks;
using VWare.Crawler.Service.Core.AI;

namespace VWare.Crawler.Service.Infrastructure;

/// <summary>
/// Health check for Ollama service availability.
/// Reports degraded (not unhealthy) when Ollama is down to allow graceful degradation.
/// </summary>
public sealed class OllamaHealthCheck : IHealthCheck
{
    private readonly IOllamaClient _ollamaClient;

    public OllamaHealthCheck(IOllamaClient ollamaClient)
    {
        _ollamaClient = ollamaClient;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        // If not configured, report healthy (not a required dependency)
        if (!_ollamaClient.IsConfigured)
        {
            return HealthCheckResult.Healthy("Ollama is disabled in configuration");
        }

        try
        {
            var status = await _ollamaClient.HealthCheckAsync(cancellationToken);

            if (status.IsHealthy)
            {
                return HealthCheckResult.Healthy(
                    $"Ollama is responsive (latency: {status.LatencyMs}ms)",
                    new Dictionary<string, object>
                    {
                        ["latencyMs"] = status.LatencyMs,
                        ["availableModels"] = status.AvailableModels.Count,
                        ["circuitState"] = _ollamaClient.CircuitState.ToString()
                    });
            }

            // Model not found or other issue - degraded but not unhealthy
            return HealthCheckResult.Degraded(
                status.Error ?? "Ollama check failed",
                data: new Dictionary<string, object>
                {
                    ["latencyMs"] = status.LatencyMs,
                    ["error"] = status.Error ?? "unknown",
                    ["circuitState"] = _ollamaClient.CircuitState.ToString()
                });
        }
        catch (Exception ex)
        {
            // Ollama being down is degraded, not unhealthy (graceful degradation)
            return HealthCheckResult.Degraded(
                $"Ollama health check failed: {ex.Message}",
                ex,
                new Dictionary<string, object>
                {
                    ["circuitState"] = _ollamaClient.CircuitState.ToString(),
                    ["exceptionType"] = ex.GetType().Name
                });
        }
    }
}
