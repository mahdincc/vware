using System;
using System.Collections.Generic;
using System.Text.Json;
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

            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(effectiveToken))
            {
                errors.Add("Missing Snappshop token. Provide body.token or configure Snappshop:Token.");
            }

            if (string.IsNullOrWhiteSpace(effectiveShopCode))
            {
                errors.Add("Missing Snappshop shopCode. Provide body.shopCode or configure Snappshop:ShopCode.");
            }

            if (string.IsNullOrWhiteSpace(effectiveUserAgent))
            {
                errors.Add("Missing User-Agent. Provide body.userAgent or configure Snappshop:UserAgent.");
            }

            if (errors.Count > 0)
            {
                return BadRequest(new
                {
                    isSuccess = false,
                    isFailed = true,
                    value = (object?)null,
                    errors = errors.ToArray()
                });
            }

            var page = ResolvePage(req);

            try
            {
                var responseBody = await _snappshopClient.GetProductsAsync(
                    effectiveShopCode!,
                    effectiveToken!,
                    effectiveUserAgent!,
                    page,
                    ct);

                var value = TryParseJson(responseBody, out var jsonElement)
                    ? (object)jsonElement
                    : responseBody;

                return Ok(new
                {
                    isSuccess = true,
                    isFailed = false,
                    value,
                    errors = Array.Empty<string>()
                });
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning("Product list request failed: {Message}", ex.Message);
                return BadRequest(new
                {
                    isSuccess = false,
                    isFailed = true,
                    value = (object?)null,
                    errors = new[] { ex.Message }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error when calling Snappshop vendors endpoint. (Authorization={Authorization})", RedactToken(effectiveToken));
                return StatusCode(500, new
                {
                    isSuccess = false,
                    isFailed = true,
                    value = (object?)null,
                    errors = new[] { "Internal server error calling Snappshop" }
                });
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

        private static bool TryParseJson(string responseBody, out System.Text.Json.JsonElement jsonElement)
        {
            try
            {
                using var document = JsonDocument.Parse(responseBody);
                jsonElement = document.RootElement.Clone();
                return true;
            }
            catch (JsonException)
            {
                jsonElement = default;
                return false;
            }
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
