using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace VWare.SnappShop.Service.Clients
{
    public class SnappshopClient
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<SnappshopClient> _logger;

        public SnappshopClient(IHttpClientFactory httpClientFactory, ILogger<SnappshopClient> logger)
        {
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        public async Task<string> GetProductsAsync(
            string shopCode,
            string token,
            string userAgent,
            int page,
            CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(shopCode))
            {
                _logger.LogWarning("SnappshopClient.GetProductsAsync: missing shop code; request will not be sent.");
                throw new InvalidOperationException("Snappshop shopCode is required.");
            }

            if (string.IsNullOrWhiteSpace(token))
            {
                _logger.LogWarning("SnappshopClient.GetProductsAsync: missing token; request will not be sent.");
                throw new InvalidOperationException("Snappshop token is required.");
            }

            if (string.IsNullOrWhiteSpace(userAgent))
            {
                _logger.LogWarning("SnappshopClient.GetProductsAsync: missing user-agent; request will not be sent.");
                throw new InvalidOperationException("Snappshop user-agent is required.");
            }

            var safePage = Math.Max(1, page);
            var requestUri = $"vendors/{shopCode}/products?page={safePage}";

            var client = _httpClientFactory.CreateClient("Snappshop");
            using var req = new HttpRequestMessage(HttpMethod.Get, requestUri);

            // REQUIRED headers for Snappshop on every call:
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            req.Headers.UserAgent.Clear();
            req.Headers.UserAgent.ParseAdd(userAgent);

            _logger.LogDebug("Calling Snappshop {Method} {Url} (Authorization={Authorization}, User-Agent={UserAgent})",
                req.Method, req.RequestUri, RedactToken(token), userAgent);

            var resp = await client.SendAsync(req, ct);

            _logger.LogDebug("Snappshop response {StatusCode} for {Url}", resp.StatusCode, req.RequestUri);

            var body = await resp.Content.ReadAsStringAsync(ct);

            return body;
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
