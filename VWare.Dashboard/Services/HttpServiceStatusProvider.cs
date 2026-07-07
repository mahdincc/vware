using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services
{
    /// <summary>
    /// Generic HTTP-based status provider that reads from a configurable health endpoint.
    /// </summary>
    public abstract class HttpServiceStatusProvider : IServiceStatusProvider
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger _logger;
        private readonly ServiceEndpointOptions _options;

        protected HttpServiceStatusProvider(
            string name,
            ServiceEndpointOptions options,
            IHttpClientFactory httpClientFactory,
            ILogger logger)
        {
            Name = name;
            _options = options ?? new ServiceEndpointOptions();
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        public string Name { get; }

        public async Task<ServiceStatusDto> GetStatusAsync(CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(_options?.BaseUrl))
            {
                return new ServiceStatusDto
                {
                    Name = Name,
                    IsConfigured = false,
                    IsHealthy = false,
                    Notes = "BaseUrl not configured"
                };
            }

            var healthPath = _options.HealthPath ?? "/api/dashboard/status";
            var healthUrl = CombineUrl(_options.BaseUrl!, healthPath);

            var status = new ServiceStatusDto
            {
                Name = Name,
                IsConfigured = true,
                Notes = _options.Notes
            };

            try
            {
                using var client = _httpClientFactory.CreateClient();
                using var response = await client.GetAsync(healthUrl, cancellationToken);
                status.IsHealthy = response.IsSuccessStatusCode;
                if (!response.IsSuccessStatusCode)
                {
                    status.LastErrorUtc = DateTime.UtcNow;
                    status.Notes = $"Health endpoint returned {(int)response.StatusCode}";
                    return status;
                }

                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                using var json = JsonDocument.Parse(content);

                // best effort parsing
                if (json.RootElement.TryGetProperty("running", out var runningProp) && runningProp.ValueKind == JsonValueKind.True)
                {
                    status.IsHealthy = true;
                }
                if (json.RootElement.TryGetProperty("lastRunUtc", out var lastRun))
                {
                    status.LastRunUtc = TryParseDate(lastRun);
                }
                if (json.RootElement.TryGetProperty("lastRun", out var lastRunAlt))
                {
                    status.LastRunUtc ??= TryParseDate(lastRunAlt);
                }
                if (json.RootElement.TryGetProperty("lastSuccessUtc", out var lastSuccess))
                {
                    status.LastSuccessUtc = TryParseDate(lastSuccess);
                }
                if (json.RootElement.TryGetProperty("lastErrorUtc", out var lastError))
                {
                    status.LastErrorUtc = TryParseDate(lastError);
                }
                if (json.RootElement.TryGetProperty("pendingJobs", out var pending) && pending.TryGetInt32(out var pendingJobs))
                {
                    status.PendingJobs = pendingJobs;
                }
                if (json.RootElement.TryGetProperty("errorCountLast24Hours", out var errors24) && errors24.TryGetInt32(out var errCount))
                {
                    status.ErrorCountLast24Hours = errCount;
                }
                if (json.RootElement.TryGetProperty("environment", out var env))
                {
                    status.Notes = $"Env: {env.GetString()}";
                }
            }
            catch (Exception ex)
            {
                status.IsHealthy = false;
                status.LastErrorUtc = DateTime.UtcNow;
                status.Notes = $"Health check failed: {ex.Message}";
                _logger.LogError(ex, "Health check failed for service {Service}", Name);
            }

            return status;
        }

        public async Task<bool> TryRunAsync(CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(_options?.BaseUrl) || string.IsNullOrWhiteSpace(_options.RunPath))
                return false;

            var runUrl = CombineUrl(_options.BaseUrl!, _options.RunPath!);
            try
            {
                using var client = _httpClientFactory.CreateClient();
                using var response = await client.PostAsync(runUrl, content: null, cancellationToken);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Run request failed for {Service}", Name);
                return false;
            }
        }

        private static string CombineUrl(string baseUrl, string path)
        {
            if (string.IsNullOrEmpty(baseUrl))
                return path;

            if (string.IsNullOrEmpty(path))
                return baseUrl;

            return $"{baseUrl.TrimEnd('/')}/{path.TrimStart('/')}";
        }

        private static DateTime? TryParseDate(JsonElement element)
        {
            try
            {
                if (element.ValueKind == JsonValueKind.String && DateTime.TryParse(element.GetString(), out var dt))
                    return dt.ToUniversalTime();
            }
            catch
            {
                // ignore
            }
            return null;
        }
    }
}
