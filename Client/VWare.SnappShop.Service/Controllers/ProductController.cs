using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace VWare.SnappShop.Service.Controllers
{
    [ApiController]
    [Route("api/snappshop/products")]
    public class ProductController : ControllerBase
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

        // ---------- DTOs ----------
        public sealed class ListModel
        {
            public int page { get; set; } = 1;
            public int? pageSize { get; set; }

            public int? startPage { get; set; }
            public int? maxPages { get; set; }
            public int? delayMs { get; set; }
            public int? stopAtTotal { get; set; }
        }

        public sealed class ProductListRequest
        {
            public string? token { get; set; }
            public string? shopCode { get; set; }
            public string? userAgent { get; set; }
            public ListModel? model { get; set; }
        }

        // ---------- Envelope helpers ----------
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

        // ========== Single-page proxy (POST) ==========
        [AllowAnonymous]
        [HttpPost("list")]
        public async Task<IActionResult> ListAsync(
            [FromBody] ProductListRequest? body,
            CancellationToken ct)
        {
            try
            {
                var token = body?.token?.Trim();
                var shop = body?.shopCode?.Trim();
                var page = Math.Max(1, body?.model?.page ?? 1);

                if (string.IsNullOrWhiteSpace(token))
                    return BadRequest(FailEnvelope("token is required."));

                if (string.IsNullOrWhiteSpace(shop))
                    return BadRequest(FailEnvelope("shopCode is required."));

                var ua = ResolveUserAgent(body);
                if (string.IsNullOrWhiteSpace(ua))
                    _log.LogWarning("User-Agent not provided; Snappshop may reject the call.");

                var client = _httpClientFactory.CreateClient("Snappshop");
                var url = $"vendors/{shop}/products?page={page}";

                using var req = new HttpRequestMessage(HttpMethod.Get, url);
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                req.Headers.UserAgent.Clear();
                if (!string.IsNullOrWhiteSpace(ua))
                    req.Headers.UserAgent.ParseAdd(ua);

                var resp = await client.SendAsync(req, ct);
                var bodyText = await resp.Content.ReadAsStringAsync(ct);

                if (!resp.IsSuccessStatusCode)
                    return Ok(FailEnvelope($"snappshop {(int)resp.StatusCode}", bodyText));

                return Ok(OkEnvelope(bodyText));
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Error in /api/snappshop/products/list");
                return StatusCode(500, FailEnvelope("internal error"));
            }
        }

        // ========== Multi-page crawl (POST) ==========
        [AllowAnonymous]
        [HttpPost("list-all")]
        public async Task<IActionResult> ListAllAsync(
            [FromBody] ProductListRequest? body,
            CancellationToken ct)
        {
            try
            {
                var token = body?.token?.Trim();
                var shop = body?.shopCode?.Trim();

                if (string.IsNullOrWhiteSpace(token))
                    return BadRequest(FailEnvelope("token is required."));

                if (string.IsNullOrWhiteSpace(shop))
                    return BadRequest(FailEnvelope("shopCode is required."));

                var ua = ResolveUserAgent(body);

                var startPage = Math.Max(1, body?.model?.startPage ?? 1);
                var maxPages = Math.Max(1, body?.model?.maxPages ?? 100);
                var delayMs = Math.Max(0, body?.model?.delayMs ?? 200);
                var stopAt = Math.Max(0, body?.model?.stopAtTotal ?? 0);

                var client = _httpClientFactory.CreateClient("Snappshop");

                var pages = new List<object>();
                var currentPage = startPage;
                var fetchedCount = 0;

                for (var i = 0; i < maxPages && !ct.IsCancellationRequested; i++)
                {
                    var (ok, statusCode, bodyText, nextPage, itemsCount, err) =
                        await FetchPageAsync(client, token!, ua, shop!, currentPage, ct);

                    if (!ok)
                    {
                        if (statusCode == 429)
                        {
                            var retry = GetRetryAfterMs(bodyText) ?? 3000;
                            _log.LogWarning("429 on page {Page}; backing off {Ms}ms", currentPage, retry);
                            await Task.Delay(retry, ct);

                            (ok, statusCode, bodyText, nextPage, itemsCount, err) =
                                await FetchPageAsync(client, token!, ua, shop!, currentPage, ct);

                            if (!ok)
                                return Ok(FailEnvelope(
                                    $"snappshop {statusCode}",
                                    $"page={currentPage}",
                                    bodyText));
                        }
                        else
                        {
                            return Ok(FailEnvelope(
                                $"snappshop {statusCode}",
                                $"page={currentPage}",
                                err ?? bodyText));
                        }
                    }

                    pages.Add(new { page = currentPage, payload = bodyText });
                    fetchedCount += itemsCount;

                    if (stopAt > 0 && fetchedCount >= stopAt)
                        break;

                    if (nextPage == null)
                        break;

                    currentPage = nextPage.Value;

                    if (delayMs > 0)
                        await Task.Delay(delayMs, ct);
                }

                return Ok(OkEnvelope(new
                {
                    pages,
                    fetched = fetchedCount,
                    startedAt = startPage
                }));
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Error in /api/snappshop/products/list-all");
                return StatusCode(500, FailEnvelope("internal error"));
            }
        }

        // ---------- Helpers ----------
        private string? ResolveUserAgent(ProductListRequest? body)
        {
            var headerUA = Request.Headers.UserAgent.ToString();
            if (!string.IsNullOrWhiteSpace(headerUA))
                return headerUA;

            if (!string.IsNullOrWhiteSpace(body?.userAgent))
                return body.userAgent;

            return _cfg["Snappshop:UserAgent"];
        }

        private async Task<(bool ok, int statusCode, string body, int? nextPage, int itemsCount, string? err)>
            FetchPageAsync(
                HttpClient client,
                string token,
                string? ua,
                string shop,
                int page,
                CancellationToken ct)
        {
            var url = $"vendors/{shop}/products?page={page}";
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            req.Headers.UserAgent.Clear();

            if (!string.IsNullOrWhiteSpace(ua))
                req.Headers.UserAgent.ParseAdd(ua);

            var resp = await client.SendAsync(req, ct);
            var bodyText = await resp.Content.ReadAsStringAsync(ct);
            var code = (int)resp.StatusCode;

            if (!resp.IsSuccessStatusCode)
                return (false, code, bodyText, null, 0, null);

            int? next = null;
            try
            {
                var idx = bodyText.IndexOf("\"next\":\"", StringComparison.Ordinal);
                if (idx >= 0)
                {
                    var end = bodyText.IndexOf('"', idx + 8);
                    if (end > idx)
                    {
                        var nextUrl = bodyText.Substring(idx + 8, end - (idx + 8));
                        var qpIdx = nextUrl.IndexOf("page=", StringComparison.OrdinalIgnoreCase);
                        if (qpIdx >= 0)
                        {
                            var pgStr = new string(nextUrl.Skip(qpIdx + 5).TakeWhile(char.IsDigit).ToArray());
                            if (int.TryParse(pgStr, out var np))
                                next = np;
                        }
                    }
                }
            }
            catch
            {
                // ignore parse errors, treat as last page
            }

            var itemsCount = 0;
            try
            {
                var cIdx = bodyText.IndexOf("\"count\":", StringComparison.Ordinal);
                if (cIdx >= 0)
                {
                    var num = new string(bodyText.Skip(cIdx + 8).TakeWhile(char.IsDigit).ToArray());
                    int.TryParse(num, out itemsCount);
                }
            }
            catch
            {
                // ignore
            }

            return (true, code, bodyText, next, itemsCount, null);
        }

        private static int? GetRetryAfterMs(string bodyText)
        {
            // اگر بعداً از Snappshop Retry-After خوندیم، اینجا پارسش می‌کنیم
            return 3000;
        }
    }
}
