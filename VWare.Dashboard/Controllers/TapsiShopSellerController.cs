using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using VWare.Dashboard.Models;
using VWare.Dashboard.Services;

namespace VWare.Dashboard.Controllers
{
    /// <summary>
    /// API Controller for TapsiShop Seller Panel operations
    /// </summary>
    [ApiController]
    [Route("api/tapsishop")]
    public class TapsiShopSellerController : ControllerBase
    {
        private readonly ITapsiShopSellerService _sellerService;

        public TapsiShopSellerController(ITapsiShopSellerService sellerService)
        {
            _sellerService = sellerService;
        }

        /// <summary>
        /// Get comprehensive TapsiShop seller panel data
        /// </summary>
        [HttpGet("panel")]
        public async Task<ActionResult<TapsiShopSellerPanelDto>> GetPanelData(
            [FromQuery] string? vendorId = null,
            CancellationToken ct = default)
        {
            var data = await _sellerService.GetPanelDataAsync(vendorId, ct);
            return Ok(data);
        }

        /// <summary>
        /// Refresh TapsiShop seller panel data
        /// </summary>
        [HttpPost("refresh")]
        public async Task<ActionResult<TapsiShopRefreshResponse>> RefreshData(
            [FromBody] TapsiShopRefreshRequest? request = null,
            CancellationToken ct = default)
        {
            request ??= new TapsiShopRefreshRequest();
            var response = await _sellerService.RefreshDataAsync(request, ct);
            return Ok(response);
        }

        /// <summary>
        /// Check service health
        /// </summary>
        [HttpGet("health")]
        public async Task<ActionResult<object>> GetHealth(CancellationToken ct = default)
        {
            var isHealthy = await _sellerService.IsHealthyAsync(ct);
            return Ok(new
            {
                healthy = isHealthy,
                service = "TapsiShopSeller",
                timestamp = System.DateTimeOffset.UtcNow
            });
        }

        /// <summary>
        /// Quick summary for dashboard cards
        /// </summary>
        [HttpGet("summary")]
        public async Task<ActionResult<object>> GetQuickSummary(
            [FromQuery] string? vendorId = null,
            CancellationToken ct = default)
        {
            var data = await _sellerService.GetPanelDataAsync(vendorId, ct);

            return Ok(new
            {
                vendorName = data.VendorName,
                vendorStatus = data.VendorStatus,
                totalProducts = data.TotalProducts,
                activeProducts = data.ActiveProducts,
                inStock = data.InStockProducts,
                runningOut = data.RunningOutProducts,
                todaySales = data.TodaySales,
                todayOrders = data.TodayOrders,
                growthPercent = data.GrowthPercent,
                pendingOrders = data.PendingOrders,
                alertCount = data.Alerts?.Count ?? 0,
                lastSync = data.LastSyncUtc,
                isLive = data.IsLive
            });
        }

        #region Product Management

        /// <summary>
        /// Get available categories for product creation
        /// </summary>
        [HttpGet("categories")]
        public async Task<ActionResult<System.Collections.Generic.List<TapsiShopCategoryDto>>> GetCategories(CancellationToken ct = default)
        {
            var categories = await _sellerService.GetCategoriesAsync(ct);
            return Ok(categories);
        }

        /// <summary>
        /// Get available brands for product creation
        /// </summary>
        [HttpGet("brands")]
        public async Task<ActionResult<System.Collections.Generic.List<TapsiShopBrandDto>>> GetBrands(CancellationToken ct = default)
        {
            var brands = await _sellerService.GetBrandsAsync(ct);
            return Ok(brands);
        }

        /// <summary>
        /// Search catalog for products to add
        /// </summary>
        [HttpGet("catalog/search")]
        public async Task<ActionResult<System.Collections.Generic.List<TapsiShopCatalogProductDto>>> SearchCatalog(
            [FromQuery] string query,
            CancellationToken ct = default)
        {
            var results = await _sellerService.SearchCatalogAsync(query, ct);
            return Ok(results);
        }

        /// <summary>
        /// Get vendor's products list
        /// </summary>
        [HttpGet("products")]
        public async Task<ActionResult<System.Collections.Generic.List<TapsiShopProductSummaryDto>>> GetProducts(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? search = null,
            CancellationToken ct = default)
        {
            var products = await _sellerService.GetProductsAsync(page, pageSize, search, ct);
            return Ok(products);
        }

        /// <summary>
        /// Add a product from catalog to vendor's inventory
        /// </summary>
        [HttpPost("products/add")]
        public async Task<ActionResult<TapsiShopAddProductResponse>> AddProduct(
            [FromBody] TapsiShopAddProductRequest request,
            CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(request?.SourceProductId))
            {
                return BadRequest(new TapsiShopAddProductResponse
                {
                    Success = false,
                    Message = "Source product ID is required"
                });
            }

            var response = await _sellerService.AddProductAsync(request, ct);
            return Ok(response);
        }

        /// <summary>
        /// Update product price and inventory
        /// </summary>
        [HttpPut("products/update")]
        public async Task<ActionResult<TapsiShopUpdateProductResponse>> UpdateProduct(
            [FromBody] TapsiShopUpdateProductRequest request,
            CancellationToken ct = default)
        {
            if (string.IsNullOrEmpty(request?.ProductId))
            {
                return BadRequest(new TapsiShopUpdateProductResponse
                {
                    Success = false,
                    Message = "Product ID is required"
                });
            }

            var response = await _sellerService.UpdateProductAsync(request, ct);
            return Ok(response);
        }

        #endregion
    }
}
