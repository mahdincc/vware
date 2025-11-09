using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.SnappShop.Service.Options;

namespace VWare.SnappShop.Service.Clients
{
    public class SnappshopClient
    {
        private readonly HttpClient _httpClient;
        private readonly IOptions<SnappshopOptions> _options;
        private readonly ILogger<SnappshopClient> _logger;

        public SnappshopClient(HttpClient httpClient, IOptions<SnappshopOptions> options, ILogger<SnappshopClient> logger)
        {
            _httpClient = httpClient;
            _options = options;
            _logger = logger;
        }

        // Example: list products. tokenOverride and userAgentOverride are optional and may be null/empty.
        public async Task<HttpResponseMessage> ListProductsAsync(
            string? tokenOverride,
            string? userAgentOverride,
            object body,
            CancellationToken ct)
        {
            var opt = _options.Value;

            using var req = new HttpRequestMessage(HttpMethod.Post, "products/list")
            {
                Content = new StringContent(JsonSerializer.Serialize(body),
                                            Encoding.UTF8, "application/json")
            };

            // Fallback order: overrides (header/body) -> options (controller extracts header first)
            var token = string.IsNullOrWhiteSpace(tokenOverride) ? opt.Token : tokenOverride;
            var ua    = string.IsNullOrWhiteSpace(userAgentOverride) ? opt.UserAgent : userAgentOverride;

            if (string.IsNullOrWhiteSpace(token))
            {
                _logger.LogWarning("SnappshopClient.Send: missing token; request will not be sent.");
                throw new InvalidOperationException("Snappshop token is required.");
            }

            if (string.IsNullOrWhiteSpace(ua))
            {
                _logger.LogWarning("SnappshopClient.Send: missing user-agent; request will not be sent.");
                throw new InvalidOperationException("Snappshop user-agent is required.");
            }

            // REQUIRED headers for Snappshop on every call:
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            req.Headers.UserAgent.Clear();
            req.Headers.UserAgent.ParseAdd(ua);

            _logger.LogDebug("Calling Snappshop {Method} {Url} (Authorization=REDACTED, User-Agent={UserAgent})",
                req.Method, req.RequestUri, ua);

            var resp = await _httpClient.SendAsync(req, ct);

            _logger.LogDebug("Snappshop response {StatusCode} for {Url}", resp.StatusCode, req.RequestUri);

            return resp;
        }

        // Generic helper if you need other endpoints (GET/POST). Keep same header logic.
        public async Task<HttpResponseMessage> PostAsync(string relativeUri, string? tokenOverride, string? userAgentOverride, object body, CancellationToken ct)
        {
            var opt = _options.Value;

            using var req = new HttpRequestMessage(HttpMethod.Post, relativeUri)
            {
                Content = new StringContent(JsonSerializer.Serialize(body),
                                            Encoding.UTF8, "application/json")
            };

            var token = string.IsNullOrWhiteSpace(tokenOverride) ? opt.Token : tokenOverride;
            var ua    = string.IsNullOrWhiteSpace(userAgentOverride) ? opt.UserAgent : userAgentOverride;

            if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(ua))
                throw new InvalidOperationException("Snappshop token and user-agent are required.");

            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            req.Headers.UserAgent.Clear();
            req.Headers.UserAgent.ParseAdd(ua);

            _logger.LogDebug("POST {Uri} -> (Authorization=REDACTED, User-Agent={UA})", relativeUri, ua);

            return await _httpClient.SendAsync(req, ct);
        }
    }
}