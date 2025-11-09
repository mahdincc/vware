using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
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

            var tokenOverride = req?.token;
            var userAgentOverride = req?.userAgent;
            var shopCodeOverride = req?.shopCode;

            // shopCode: body.shopCode -> options.ShopCode
            var effectiveShopCode = !string.IsNullOrWhiteSpace(shopCodeOverride) ? shopCodeOverride : opt.ShopCode;

            // Resolve effective values after considering overrides and options
            var effectiveToken = !string.IsNullOrWhiteSpace(tokenOverride) ? tokenOverride : opt.Token;
            var effectiveUserAgent = !string.IsNullOrWhiteSpace(userAgentOverride) ? userAgentOverride : opt.UserAgent;

            if (string.IsNullOrWhiteSpace(effectiveToken))
            {
                return BadRequest(new { error = "Missing Snappshop token. Provide body.token or configure Snappshop:Token." });
            }

            if (string.IsNullOrWhiteSpace(effectiveUserAgent))
            {
                return BadRequest(new { error = "Missing User-Agent. Provide body.userAgent or configure Snappshop:UserAgent." });
            }

            if (string.IsNullOrWhiteSpace(effectiveShopCode))
            {
                return BadRequest(new { error = "Missing Snappshop shopCode. Provide body.shopCode or configure Snappshop:ShopCode." });
            }

            var page = ResolvePage(req);

            try
            {
                var response = await _snappshopClient.ListProductsAsync(effectiveShopCode, tokenOverride, userAgentOverride, page, ct);

                var responseBody = await response.Content.ReadAsStringAsync(ct);

                var parsed = TryParseSnappshopEnvelope(responseBody, out var envelope);

                if (!parsed)
                {
                    _logger.LogWarning("Snappshop payload parse failed for shop {ShopCode}; returning fallback payload. (Authorization={Authorization})", effectiveShopCode, RedactToken(effectiveToken));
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
                _logger.LogError(ex, "Unexpected error when calling Snappshop vendors endpoint. (Authorization={Authorization})", RedactToken(effectiveToken));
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
