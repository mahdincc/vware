using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using VWare.SnappShop.Service.Clients;
using VWare.SnappShop.Service.Models;
using VWare.SnappShop.Service.Options;

namespace VWare.SnappShop.Service.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ProductController : ControllerBase
    {
        private readonly SnappshopClient _snappshopClient;
        private readonly IOptions<SnappshopOptions> _options;
        private readonly ILogger<ProductController> _logger;

        public ProductController(SnappshopClient snappshopClient, IOptions<SnappshopOptions> options, ILogger<ProductController> logger)
        {
            _snappshopClient = snappshopClient;
            _options = options;
            _logger = logger;
        }

        [HttpPost("list")]
        public async Task<IActionResult> List([FromBody] ProductListRequest req, CancellationToken ct)
        {
            var opt = _options.Value;

            // Read Authorization header (if caller provided it)
            string? headerAuth = null;
            if (Request.Headers.TryGetValue("Authorization", out var authValues))
            {
                headerAuth = authValues.FirstOrDefault();
            }

            string? headerUA = null;
            if (Request.Headers.TryGetValue("User-Agent", out var uaValues))
            {
                headerUA = uaValues.FirstOrDefault();
            }

            // Extract token from Authorization header if it's in "Bearer <token>" format
            string? tokenFromHeader = null;
            if (!string.IsNullOrWhiteSpace(headerAuth))
            {
                var parts = headerAuth.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2 && parts[0].Equals("Bearer", StringComparison.OrdinalIgnoreCase))
                {
                    tokenFromHeader = parts[1];
                }
            }

            // Prepare overrides for the downstream client
            var tokenOverride = !string.IsNullOrWhiteSpace(tokenFromHeader) ? tokenFromHeader : req?.token;
            var userAgentOverride = !string.IsNullOrWhiteSpace(headerUA) ? headerUA : req?.userAgent;

            // shopCode: body.shopCode -> options.ShopCode
            var shopCodeToUse = !string.IsNullOrWhiteSpace(req?.shopCode) ? req!.shopCode : opt.ShopCode;

            // Resolve effective values after considering overrides and options
            var effectiveToken = !string.IsNullOrWhiteSpace(tokenOverride) ? tokenOverride : opt.Token;
            var effectiveUserAgent = !string.IsNullOrWhiteSpace(userAgentOverride) ? userAgentOverride : opt.UserAgent;
            var effectiveShopCode = shopCodeToUse;

            if (string.IsNullOrWhiteSpace(effectiveToken))
            {
                return BadRequest(new { error = "Missing Snappshop token. Provide Authorization header, body.token, or configure Snappshop:Token." });
            }

            if (string.IsNullOrWhiteSpace(effectiveUserAgent))
            {
                return BadRequest(new { error = "Missing User-Agent. Provide User-Agent header, body.userAgent, or configure Snappshop:UserAgent." });
            }

            if (string.IsNullOrWhiteSpace(effectiveShopCode))
            {
                return BadRequest(new { error = "Missing Snappshop shopCode. Provide body.shopCode or configure Snappshop:ShopCode." });
            }

            var page = ResolvePage(req);

            try
            {
                var response = await _snappshopClient.ListProductsAsync(effectiveShopCode!, tokenOverride, userAgentOverride, page, ct);

                var responseBody = await response.Content.ReadAsStringAsync(ct);

                var parsed = TryParseSnappshopEnvelope(responseBody, out var envelope);

                if (!parsed)
                {
                    _logger.LogWarning("Snappshop payload parse failed for shop {ShopCode}; returning fallback payload. (Authorization=REDACTED)", effectiveShopCode);
                }

                var success = response.IsSuccessStatusCode && (envelope.Status ?? false);

                var proxyResponse = new SnappshopProxyResponse(
                    success,
                    !success,
                    envelope.Status,
                    envelope.Data,
                    envelope.Meta,
                    parsed ? null : responseBody);

                return StatusCode((int)response.StatusCode, proxyResponse);
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning("Product list request failed: {Message}", ex.Message);
                return BadRequest(new { error = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error when calling Snappshop vendors endpoint. (Authorization=REDACTED)");
                return StatusCode(500, new { error = "Internal server error calling Snappshop" });
            }
        }

        private static int ResolvePage(ProductListRequest? req)
        {
            if (req?.page.HasValue == true && req.page.Value > 0)
            {
                return req.page.Value;
            }

            if (req?.model.HasValue == true)
            {
                var model = req.model.Value;
                if (model.ValueKind == JsonValueKind.Object && model.TryGetProperty("page", out var pageElement) && pageElement.TryGetInt32(out var pageFromModel) && pageFromModel > 0)
                {
                    return pageFromModel;
                }
            }

            return 1;
        }

        private static bool TryParseSnappshopEnvelope(string responseBody, out SnappshopListEnvelope envelope)
        {
            try
            {
                using var document = JsonDocument.Parse(responseBody);
                var root = document.RootElement;

                bool? status = null;
                if (root.TryGetProperty("status", out var statusElement))
                {
                    status = statusElement.ValueKind switch
                    {
                        JsonValueKind.True => true,
                        JsonValueKind.False => false,
                        JsonValueKind.Number when statusElement.TryGetInt32(out var numericStatus) => numericStatus != 0,
                        JsonValueKind.String when bool.TryParse(statusElement.GetString(), out var boolStatus) => boolStatus,
                        _ => status
                    };
                }

                JsonElement? data = root.TryGetProperty("data", out var dataElement) ? dataElement.Clone() : null;
                JsonElement? meta = root.TryGetProperty("meta", out var metaElement) ? metaElement.Clone() : null;

                envelope = new SnappshopListEnvelope(status, data, meta);
                return true;
            }
            catch (JsonException)
            {
                envelope = new SnappshopListEnvelope(null, null, null);
                return false;
            }
        }

        private sealed record SnappshopListEnvelope(bool? Status, JsonElement? Data, JsonElement? Meta);

        private sealed record SnappshopProxyResponse(
            [property: JsonPropertyName("isSuccess")] bool IsSuccess,
            [property: JsonPropertyName("isFailed")] bool IsFailed,
            [property: JsonPropertyName("status")] bool? Status,
            [property: JsonPropertyName("data")] JsonElement? Data,
            [property: JsonPropertyName("meta")] JsonElement? Meta,
            [property: JsonPropertyName("raw")] object? Raw);
    }
}
