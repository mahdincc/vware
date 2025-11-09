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
                    tokenFromHeader = parts[1];
            }

            // Fallback order:
            // token: Authorization header -> body.token -> options.Token
            var tokenToUse = !string.IsNullOrWhiteSpace(tokenFromHeader) ? tokenFromHeader :
                             !string.IsNullOrWhiteSpace(req?.token) ? req!.token : opt.Token;

            // user-agent: header -> body.userAgent -> options.UserAgent
            var uaToUse = !string.IsNullOrWhiteSpace(headerUA) ? headerUA :
                          !string.IsNullOrWhiteSpace(req?.userAgent) ? req!.userAgent : opt.UserAgent;

            // shopCode: body.shopCode -> options.ShopCode
            var shopCodeToUse = !string.IsNullOrWhiteSpace(req?.shopCode) ? req!.shopCode : opt.ShopCode;

            // Validate required headers after fallback
            if (string.IsNullOrWhiteSpace(tokenToUse))
                return BadRequest(new { error = "Missing Snappshop token. Provide Authorization header, body.token, or configure Snappshop:Token." });

            if (string.IsNullOrWhiteSpace(uaToUse))
                return BadRequest(new { error = "Missing User-Agent. Provide User-Agent header, body.userAgent, or configure Snappshop:UserAgent." });

            // Build the payload model for Snappshop. If req.model is null, send a minimal payload containing shopCode
            object payloadModel = req?.model.HasValue == true ? req!.model.Value : new { shopCode = shopCodeToUse };

            try
            {
                var response = await _snappshopClient.ListProductsAsync(tokenToUse, uaToUse, payloadModel, ct);

                var responseBody = await response.Content.ReadAsStringAsync(ct);

                // Pass through status code and body; ensure no tokens are leaked.
                return new ContentResult
                {
                    Content = responseBody,
                    ContentType = "application/json",
                    StatusCode = (int)response.StatusCode
                };
            }
            catch (InvalidOperationException ex)
            {
                _logger.LogWarning("Product list request failed: {Message}", ex.Message);
                return BadRequest(new { error = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error when calling Snappshop products/list. (Authorization=REDACTED)");
                return StatusCode(500, new { error = "Internal server error calling Snappshop" });
            }
        }
    }
}