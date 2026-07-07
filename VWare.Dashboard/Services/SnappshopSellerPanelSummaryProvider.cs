using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services
{
    /// <summary>
    /// Panel summary provider for Snappshop Seller Panel integration
    /// </summary>
    public class SnappshopSellerPanelSummaryProvider : IPanelSummaryProvider
    {
        private readonly ISnappshopSellerService _sellerService;
        private readonly ILogger<SnappshopSellerPanelSummaryProvider> _logger;

        public string PanelName => "SnappshopSeller";

        public SnappshopSellerPanelSummaryProvider(
            ISnappshopSellerService sellerService,
            ILogger<SnappshopSellerPanelSummaryProvider> logger)
        {
            _sellerService = sellerService;
            _logger = logger;
        }

        public async Task<MarketplacePanelSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                var data = await _sellerService.GetPanelDataAsync(ct: cancellationToken);

                return new MarketplacePanelSummaryDto
                {
                    PanelName = PanelName,
                    TotalProducts = data.TotalProducts,
                    ActiveProducts = data.ActiveProducts,
                    InStockProducts = data.InStockProducts,
                    OutOfStockProducts = data.OutOfStockProducts,
                    DisabledProducts = data.DisabledProducts,
                    LastSyncUtc = data.LastSyncUtc.UtcDateTime,
                    Notes = data.IsLive
                        ? $"Live | BuyBox: {data.BuyBoxWinRate:F1}% | Orders: {data.TodayOrderCount} today"
                        : $"Demo | BuyBox: {data.BuyBoxWinRate:F1}%"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get Snappshop Seller panel summary");
                return new MarketplacePanelSummaryDto
                {
                    PanelName = PanelName,
                    Notes = $"Error: {ex.Message}"
                };
            }
        }
    }
}
