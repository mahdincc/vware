using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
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
            string shopCode,
            string? tokenOverride,
            string? userAgentOverride,
            int page,
            CancellationToken ct)
        {
            var opt = _options.Value;

            // Fallback order: overrides supplied by the controller (body) -> configured options
            var token = string.IsNullOrWhiteSpace(tokenOverride) ? opt.Token : tokenOverride;
            var ua    = string.IsNullOrWhiteSpace(userAgentOverride) ? opt.UserAgent : userAgentOverride;

            if (string.IsNullOrWhiteSpace(shopCode))
            {
                _logger.LogWarning("SnappshopClient.ListProductsAsync: missing shop code; request will not be sent.");
                throw new InvalidOperationException("Snappshop shopCode is required.");
            }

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

            var safePage = Math.Max(1, page);
            var requestUri = $"vendors/{shopCode}/products?page={safePage}";

            using var req = new HttpRequestMessage(HttpMethod.Get, requestUri);

            // REQUIRED headers for Snappshop on every call:
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            req.Headers.UserAgent.Clear();
            req.Headers.UserAgent.ParseAdd(ua);

            _logger.LogDebug("Calling Snappshop {Method} {Url} (Authorization={Authorization}, User-Agent={UserAgent})",
                req.Method, req.RequestUri, RedactToken(token), ua);

            var resp = await _httpClient.SendAsync(req, ct);

            _logger.LogDebug("Snappshop response {StatusCode} for {Url}", resp.StatusCode, req.RequestUri);

            return resp;
        }

        private static string RedactToken(string? token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                return "<none>";
            }

            var trimmed = token.Trim();
            var prefix = trimmed.Length <= 8 ? trimmed : trimmed.Substring(0, 8);
            return prefix + "...";
        }
    }
}
