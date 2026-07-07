using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using VWare.Dashboard.Models;
using VWare.Dashboard.Services;

namespace VWare.Dashboard.Controllers
{
    /// <summary>
    /// API Controller for Snappshop Seller Panel operations
    /// </summary>
    [ApiController]
    [Route("api/seller")]
    public class SellerPanelController : ControllerBase
    {
        private readonly ISnappshopSellerService _sellerService;

        public SellerPanelController(ISnappshopSellerService sellerService)
        {
            _sellerService = sellerService;
        }

        /// <summary>
        /// Get comprehensive seller panel data
        /// </summary>
        [HttpGet("panel")]
        public async Task<ActionResult<SnappshopSellerPanelDto>> GetPanelData(
            [FromQuery] string? vendorCode = null,
            CancellationToken ct = default)
        {
            var data = await _sellerService.GetPanelDataAsync(vendorCode, ct);
            return Ok(data);
        }

        /// <summary>
        /// Get sales trend data for charts
        /// </summary>
        [HttpGet("trends")]
        public async Task<ActionResult<SalesTrendData>> GetSalesTrend(
            [FromQuery] string? vendorCode = null,
            [FromQuery] int days = 30,
            CancellationToken ct = default)
        {
            var data = await _sellerService.GetSalesTrendAsync(vendorCode, days, ct);
            return Ok(data);
        }

        /// <summary>
        /// Get inventory distribution data
        /// </summary>
        [HttpGet("inventory-distribution")]
        public async Task<ActionResult<InventoryDistribution>> GetInventoryDistribution(
            [FromQuery] string? vendorCode = null,
            CancellationToken ct = default)
        {
            var data = await _sellerService.GetInventoryDistributionAsync(vendorCode, ct);
            return Ok(data);
        }

        /// <summary>
        /// Refresh seller panel data from live API
        /// </summary>
        [HttpPost("refresh")]
        public async Task<ActionResult<SellerPanelRefreshResponse>> RefreshData(
            [FromBody] SellerPanelRefreshRequest? request = null,
            CancellationToken ct = default)
        {
            request ??= new SellerPanelRefreshRequest();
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
                service = "SnappshopSeller",
                timestamp = System.DateTimeOffset.UtcNow
            });
        }

        /// <summary>
        /// Quick summary for dashboard cards
        /// </summary>
        [HttpGet("summary")]
        public async Task<ActionResult<object>> GetQuickSummary(
            [FromQuery] string? vendorCode = null,
            CancellationToken ct = default)
        {
            var data = await _sellerService.GetPanelDataAsync(vendorCode, ct);

            return Ok(new
            {
                vendorName = data.VendorName,
                vendorStatus = data.VendorStatus,
                totalProducts = data.TotalProducts,
                activeProducts = data.ActiveProducts,
                inBuyBox = data.InBuyBoxProducts,
                buyBoxRate = data.BuyBoxWinRate,
                todaySales = data.TodaySales,
                todayOrders = data.TodayOrderCount,
                pendingOrders = data.PendingOrders,
                pendingShipments = data.PendingShipments,
                alertCount = data.Alerts?.Count ?? 0,
                lastSync = data.LastSyncUtc,
                isLive = data.IsLive
            });
        }
    }
}
