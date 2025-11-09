using System.Net.Http.Headers;
using System.Text.Json;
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

        public ProductController(
            IHttpClientFactory httpClientFactory,
            IConfiguration cfg,
            ILogger<ProductController> log)
        {
            _httpClientFactory = httpClientFactory;
            _cfg = cfg;
            _log = log;
        }

        // ===== DTOs =====
        public sealed class ListModel
        {
            public int page { get; set; } = 1;   // Snappshop uses 1-based paging
            public int? pageSize { get; set; }   // Ignored by Snappshop (kept for compat)
        }

        public sealed class ProductListRequest
        {
            public string? token { get; set; }      // raw JWT (no "Bearer")
            public string? shopCode { get; set; }   // e.g., "q7eWZN"
            public string? userAgent { get; set; }  // optional; header > body > config
            public ListModel? model { get; set; }
        }

        // ===== Envelope helpers (match your pattern) =====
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

        private static string Truncate(string? s, int max) =>
            string.IsNullOrEmpty(s) ? "" : (s.Length <= max ? s : s[..max] + "…");

        private string ResolveUserAgent(string? bodyUA)
        {
            var headerUA = Request.Headers.UserAgent.ToString();
            if (!string.IsNullOrWhiteSpace(headerUA)) return headerUA;
            if (!string.IsNullOrWhiteSpace(bodyUA)) return bodyUA!;
            return _cfg["Snappshop:UserAgent"] ?? string.Empty;
        }

        // ===== /api/product/list  (single page passthrough) =====
        /// <summary>
        /// Proxies GET vendors/{shopCode}/products?page={page}
        /// Accepts: { token, shopCode, userAgent?, model:{page} }
        /// Returns Snappshop raw JSON string inside your envelope.
        /// </summary>
        [AllowAnonymous]
        [HttpPost("list")]
        public async Task<IActionResult> ListAsync([FromBody] ProductListRequest? body, CancellationToken ct)
        {
            try
            {
                var token = body?.token?.Trim();
                var shop = body?.shopCode?.Trim();
                var page = Math.Max(1, body?.model?.page ?? 1);

                if (string.IsNullOrWhiteSpace(token)) return BadRequest(FailEnvelope("token is required."));
                if (string.IsNullOrWhiteSpace(shop)) return BadRequest(FailEnvelope("shopCode is required."));

                var ua = ResolveUserAgent(body?.userAgent);
                if (string.IsNullOrWhiteSpace(ua))
                    _log.LogWarning("User-Agent not provided; Snappshop may reject the request.");

                var client = _httpClientFactory.CreateClient("Snappshop");
                var url = $"vendors/{shop}/products?page={page}";

                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                req.Headers.UserAgent.Clear();
                if (!string.IsNullOrWhiteSpace(ua)) req.Headers.UserAgent.ParseAdd(ua);

                _log.LogInformation("Snappshop GET {Url} (UA:{UA})", url, Truncate(ua, 64));

                var resp = await client.SendAsync(req, ct);
                var bodyText = await resp.Content.ReadAsStringAsync(ct);

                if (!resp.IsSuccessStatusCode)
                {
                    _log.LogWarning("Snappshop non-200 ({Status}): {Snippet}", (int)resp.StatusCode, Truncate(bodyText, 400));
                    return Ok(FailEnvelope($"snappshop {(int)resp.StatusCode}", bodyText));
                }

                // Return raw JSON as string per current contract
                return Ok(OkEnvelope(bodyText));
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Error in /api/product/list");
                return StatusCode(500, FailEnvelope("internal error"));
            }
        }

        // ===== /api/product/list-all  (auto-paginate; returns flat array of items) =====
        /// <summary>
        /// Iterates all pages for vendors/{shopCode}/products and returns a flat array of items.
        /// Accepts: { token, shopCode, userAgent?, model:{page? startPage} }
        /// </summary>
        [AllowAnonymous]
        [HttpPost("list-all")]
        public async Task<IActionResult> ListAllAsync([FromBody] ProductListRequest? body, CancellationToken ct)
        {
            try
            {
                var token = body?.token?.Trim();
                var shop = body?.shopCode?.Trim();
                var page = Math.Max(1, body?.model?.page ?? 1);

                if (string.IsNullOrWhiteSpace(token)) return BadRequest(FailEnvelope("token is required."));
                if (string.IsNullOrWhiteSpace(shop)) return BadRequest(FailEnvelope("shopCode is required."));

                var ua = ResolveUserAgent(body?.userAgent);
                if (string.IsNullOrWhiteSpace(ua))
                    _log.LogWarning("User-Agent not provided; Snappshop may reject the request.");

                var client = _httpClientFactory.CreateClient("Snappshop");
                var results = new List<object>();

                while (true)
                {
                    var url = $"vendors/{shop}/products?page={page}";
                    using var req = new HttpRequestMessage(HttpMethod.Get, url);
                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    req.Headers.UserAgent.Clear();
                    if (!string.IsNullOrWhiteSpace(ua)) req.Headers.UserAgent.ParseAdd(ua);

                    _log.LogInformation("Snappshop GET {Url} (UA:{UA})", url, Truncate(ua, 64));

                    var resp = await client.SendAsync(req, ct);
                    var txt = await resp.Content.ReadAsStringAsync(ct);

                    if (!resp.IsSuccessStatusCode)
                    {
                        _log.LogWarning("Snappshop non-200 on page {Page} ({Status}): {Snippet}", page, (int)resp.StatusCode, Truncate(txt, 400));
                        return Ok(FailEnvelope($"snappshop {(int)resp.StatusCode}", $"page={page}", txt));
                    }

                    using var doc = JsonDocument.Parse(txt);
                    var root = doc.RootElement;

                    // append data[]
                    if (root.TryGetProperty("data", out var dataElem) &&
                        dataElem.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in dataElem.EnumerateArray())
                        {
                            // keep objects opaque (dictionary-like)
                            results.Add(JsonSerializer.Deserialize<object>(item.GetRawText())!);
                        }
                    }

                    // check next link
                    string? nextUrl = null;
                    if (root.TryGetProperty("meta", out var meta) &&
                        meta.TryGetProperty("pagination", out var pg) &&
                        pg.TryGetProperty("links", out var links) &&
                        links.TryGetProperty("next", out var nextElem) &&
                        nextElem.ValueKind == JsonValueKind.String)
                    {
                        nextUrl = nextElem.GetString();
                    }

                    if (string.IsNullOrWhiteSpace(nextUrl))
                        break; // no more pages

                    page++; // advance and loop
                }

                return Ok(OkEnvelope(results));
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Error in /api/product/list-all");
                return StatusCode(500, FailEnvelope("internal error"));
            }
        }
    }
}
