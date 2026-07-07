using Microsoft.Extensions.Diagnostics.HealthChecks;
using VWare.Crawler.Service.Core.AI;

namespace VWare.Crawler.Service.Infrastructure;

/// <summary>
/// Health check for GapGPT service availability.
/// </summary>
public sealed class GapGptHealthCheck : IHealthCheck
{
    private readonly IGapGptClient _client;

    public GapGptHealthCheck(IGapGptClient client)
    {
        _client = client;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (!_client.IsConfigured)
        {
            return HealthCheckResult.Degraded("GapGPT is not configured");
        }

        if (!_client.IsAvailable)
        {
            return HealthCheckResult.Unhealthy(
                $"GapGPT circuit breaker is {_client.CircuitState}");
        }

        try
        {
            var isHealthy = await _client.HealthCheckAsync(cancellationToken);

            return isHealthy
                ? HealthCheckResult.Healthy("GapGPT is responsive")
                : HealthCheckResult.Degraded("GapGPT health check failed");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("GapGPT health check failed", ex);
        }
    }
}
