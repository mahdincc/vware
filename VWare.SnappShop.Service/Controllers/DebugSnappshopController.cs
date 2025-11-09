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

        public DebugSnappshopController(IHttpClientFactory httpClientFactory, IOptions<SnappshopOptions> options, ILogger<DebugSnappshopController> logger)
        {
            _httpClientFactory = httpClientFactory;
            _options = options;
            _logger = logger;
        }

        [HttpGet("vendors")]
        public async Task<IActionResult> Vendors(CancellationToken ct)
        {
            var client = _httpClientFactory.CreateClient("Snappshop");

            var auth = Request.Headers["Authorization"].ToString();
            var token = auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? auth.Substring("Bearer ".Length).Trim()
                : auth?.Trim();

            if (string.IsNullOrWhiteSpace(token))
            {
                token = _options.Value.Token;
            }

            var ua = Request.Headers.UserAgent.ToString();
            if (string.IsNullOrWhiteSpace(ua))
            {
                ua = _options.Value.UserAgent;
            }

            if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(ua))
            {
                _logger.LogWarning("DebugSnappshopController: missing token or user-agent (Authorization={Authorization}).", RedactToken(token));
                return BadRequest(new { error = "Snappshop token and user-agent are required via headers or configuration." });
            }

            using var req = new HttpRequestMessage(HttpMethod.Get, "vendors");
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            req.Headers.UserAgent.Clear();
            req.Headers.UserAgent.ParseAdd(ua);

            _logger.LogDebug("Proxying Snappshop vendors request (Authorization={Authorization}, User-Agent={UserAgent}).", RedactToken(token), ua);

            var resp = await client.SendAsync(req, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);

            return Ok(new { ok = resp.IsSuccessStatusCode, statusCode = (int)resp.StatusCode, body });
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
