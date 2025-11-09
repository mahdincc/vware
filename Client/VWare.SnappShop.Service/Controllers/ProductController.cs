using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VWare.SnappShop.Service.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public sealed class ProductController : ControllerBase
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _cfg;
        private readonly ILogger<ProductController> _log;

        public ProductController(IHttpClientFactory httpClientFactory, IConfiguration cfg, ILogger<ProductController> log)
        {
            _httpClientFactory = httpClientFactory;
            _cfg = cfg;
            _log = log;
        }

        // ------- Request DTOs -------
        public sealed class ListModel
        {
            public int page { get; set; } = 1;     // Snappshop page index (>=1)
            public int? pageSize { get; set; }     // Ignored by Snappshop (kept for compatibility)
        }

        public sealed class ProductListRequest
        {
            public string? token { get; set; }      // raw JWT (no "Bearer")
            public string? shopCode { get; set; }   // e.g., "q7eWZN"
            public string? userAgent { get; set; }  // optional; falls back to config
            public ListModel? model { get; set; }
        }

        // ------- Response envelope to match your current pattern -------
        private static object OkEnvelope(object? value) => new
        {
            value,
            isFailed = false,
            isSuccess = true,
            errors = Array.Empty<string>(),
            successes = Array.Empty<string>()
        };

        private static object FailEnvelope(params string[] errors) => new
        {
            value = (object?)null,
            isFailed = true,
            isSuccess = false,
            errors = errors ?? Array.Empty<string>(),
            successes = Array.Empty<string>()
        };

        /// <summary>
        /// Proxies to Snappshop: GET vendors/{shopCode}/products?page={page}
        /// Accepts: { token, shopCode, userAgent?, model: { page } }
        /// </summary>
        [AllowAnonymous]
        [HttpPost("list")]
        public async Task<IActionResult> ListAsync([FromBody] ProductListRequest? body, CancellationToken ct)
        {
            try
            {
                // ---- Validate inputs
                var token = body?.token?.Trim();
                var shop = body?.shopCode?.Trim();
                var page = Math.Max(1, body?.model?.page ?? 1);

                if (string.IsNullOrWhiteSpace(token))
                    return BadRequest(FailEnvelope("token is required."));
                if (string.IsNullOrWhiteSpace(shop))
                    return BadRequest(FailEnvelope("shopCode is required."));

                // ---- Resolve UA (header > body.userAgent > config)
                string? headerAuth = Request.Headers.Authorization.ToString();
                string? headerUA = Request.Headers.UserAgent.ToString();

                var effectiveUa = !string.IsNullOrWhiteSpace(headerUA)
                    ? headerUA
                    : (!string.IsNullOrWhiteSpace(body?.userAgent)
                        ? body!.userAgent!
                        : _cfg["Snappshop:UserAgent"]);

                // Optional: warn if UA missing (Snappshop usually requires it)
                if (string.IsNullOrWhiteSpace(effectiveUa))
                    _log.LogWarning("User-Agent not provided; request may be rejected by Snappshop.");

                // ---- Build and send request
                var client = _httpClientFactory.CreateClient("Snappshop");
                var url = $"vendors/{shop}/products?page={page}";
                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                req.Headers.UserAgent.Clear();
                if (!string.IsNullOrWhiteSpace(effectiveUa))
                    req.Headers.UserAgent.ParseAdd(effectiveUa);

                _log.LogInformation("Snappshop GET {Url} (UA:{UA})", url, Truncate(effectiveUa, 64));

                var resp = await client.SendAsync(req, ct);
                var bodyText = await resp.Content.ReadAsStringAsync(ct);

                if (!resp.IsSuccessStatusCode)
                {
                    _log.LogWarning("Snappshop non-200 ({Status}): {Snippet}", (int)resp.StatusCode, Truncate(bodyText, 400));
                    return Ok(FailEnvelope($"snappshop {(int)resp.StatusCode}", bodyText));
                }

                // Return raw JSON from Snappshop inside your envelope
                return Ok(OkEnvelope(bodyText));
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Error in /api/product/list");
                return StatusCode(500, FailEnvelope("internal error"));
            }
        }

        private static string Truncate(string? s, int max) =>
            string.IsNullOrEmpty(s) ? "" : (s.Length <= max ? s : s.Substring(0, max) + "…");
    }
}
