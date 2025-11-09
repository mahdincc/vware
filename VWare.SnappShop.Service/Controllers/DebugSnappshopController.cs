using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VWare.SnappShop.Service.Options;

namespace VWare.SnappShop.Service.Controllers
{
    [ApiController]
    [Route("debug/snappshop")]
    public class DebugSnappshopController : ControllerBase
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IOptions<SnappshopOptions> _options;
        private readonly ILogger<DebugSnappshopController> _logger;

        public DebugSnappshopController(
            IHttpClientFactory httpClientFactory,
            IOptions<SnappshopOptions> options,
            ILogger<DebugSnappshopController> logger)
        {
            _httpClientFactory = httpClientFactory;
            _options = options;
            _logger = logger;
        }

        [HttpGet("vendors")]
        public async Task<IActionResult> GetVendors(CancellationToken ct)
        {
            var opt = _options.Value;

            var (headerToken, headerUserAgent) = ExtractHeaders();

            var token = !string.IsNullOrWhiteSpace(headerToken) ? headerToken : opt.Token;
            var userAgent = !string.IsNullOrWhiteSpace(headerUserAgent) ? headerUserAgent : opt.UserAgent;

            if (string.IsNullOrWhiteSpace(token))
            {
                return BadRequest(new { error = "Missing Snappshop token. Provide Authorization header or configure Snappshop:Token." });
            }

            if (string.IsNullOrWhiteSpace(userAgent))
            {
                return BadRequest(new { error = "Missing User-Agent. Provide header or configure Snappshop:UserAgent." });
            }

            var client = _httpClientFactory.CreateClient("Snappshop");
            using var request = new HttpRequestMessage(HttpMethod.Get, "vendors");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Headers.UserAgent.Clear();
            request.Headers.UserAgent.ParseAdd(userAgent);

            _logger.LogDebug(
                "DebugSnappshopController sending GET {Url} (Authorization={Authorization}, User-Agent={UserAgent})",
                request.RequestUri,
                RedactToken(token),
                userAgent);

            using var response = await client.SendAsync(request, ct);
            var responseBody = await response.Content.ReadAsStringAsync(ct);

            var payload = new
            {
                ok = response.IsSuccessStatusCode,
                statusCode = (int)response.StatusCode,
                body = responseBody
            };

            return StatusCode((int)response.StatusCode, payload);
        }

        private (string? token, string? userAgent) ExtractHeaders()
        {
            string? token = null;

            if (Request.Headers.TryGetValue("Authorization", out var authValues))
            {
                var raw = authValues.ToString();
                if (AuthenticationHeaderValue.TryParse(raw, out var header) &&
                    string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase))
                {
                    token = header.Parameter;
                }
            }

            string? userAgent = null;
            if (Request.Headers.TryGetValue("User-Agent", out var userAgentValues))
            {
                userAgent = userAgentValues.ToString();
            }

            return (token, userAgent);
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
