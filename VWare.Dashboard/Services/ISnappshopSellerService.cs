using System.Threading;
using System.Threading.Tasks;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services
{
    /// <summary>
    /// Service interface for Snappshop Seller Panel operations
    /// </summary>
    public interface ISnappshopSellerService
    {
        /// <summary>
        /// Get comprehensive seller panel data
        /// </summary>
        Task<SnappshopSellerPanelDto> GetPanelDataAsync(string? vendorCode = null, CancellationToken ct = default);

        /// <summary>
        /// Get sales trend data for charts
        /// </summary>
        Task<SalesTrendData> GetSalesTrendAsync(string? vendorCode = null, int days = 30, CancellationToken ct = default);

        /// <summary>
        /// Get inventory distribution for pie charts
        /// </summary>
        Task<InventoryDistribution> GetInventoryDistributionAsync(string? vendorCode = null, CancellationToken ct = default);

        /// <summary>
        /// Refresh seller panel data from live API
        /// </summary>
        Task<SellerPanelRefreshResponse> RefreshDataAsync(SellerPanelRefreshRequest request, CancellationToken ct = default);

        /// <summary>
        /// Check if service is configured and healthy
        /// </summary>
        Task<bool> IsHealthyAsync(CancellationToken ct = default);
    }
}
