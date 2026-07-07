using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using VWare.Dashboard.Models;
using VWare.Dashboard.Services;

namespace VWare.Dashboard.Hubs
{
    /// <summary>
    /// SignalR Hub for real-time dashboard updates
    /// </summary>
    public class DashboardHub : Hub
    {
        private readonly ISnappshopSellerService _sellerService;
        private readonly ILogger<DashboardHub> _logger;

        public DashboardHub(
            ISnappshopSellerService sellerService,
            ILogger<DashboardHub> logger)
        {
            _sellerService = sellerService;
            _logger = logger;
        }

        /// <summary>
        /// Subscribe to seller panel updates
        /// </summary>
        public async Task SubscribeToSellerPanel(string? vendorCode = null)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"seller-{vendorCode ?? "default"}");
            _logger.LogInformation("Client {ConnectionId} subscribed to seller panel {VendorCode}",
                Context.ConnectionId, vendorCode ?? "default");

            // Send initial data
            var data = await _sellerService.GetPanelDataAsync(vendorCode);
            await Clients.Caller.SendAsync("SellerPanelUpdated", data);
        }

        /// <summary>
        /// Unsubscribe from seller panel updates
        /// </summary>
        public async Task UnsubscribeFromSellerPanel(string? vendorCode = null)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"seller-{vendorCode ?? "default"}");
            _logger.LogInformation("Client {ConnectionId} unsubscribed from seller panel {VendorCode}",
                Context.ConnectionId, vendorCode ?? "default");
        }

        /// <summary>
        /// Request immediate data refresh
        /// </summary>
        public async Task RequestRefresh(string? vendorCode = null)
        {
            _logger.LogInformation("Client {ConnectionId} requested refresh for {VendorCode}",
                Context.ConnectionId, vendorCode ?? "default");

            var request = new SellerPanelRefreshRequest { VendorCode = vendorCode };
            var response = await _sellerService.RefreshDataAsync(request);

            await Clients.Caller.SendAsync("RefreshCompleted", response);

            if (response.Success)
            {
                var data = await _sellerService.GetPanelDataAsync(vendorCode);
                await Clients.Group($"seller-{vendorCode ?? "default"}").SendAsync("SellerPanelUpdated", data);
            }
        }

        /// <summary>
        /// Get sales trend data
        /// </summary>
        public async Task GetSalesTrend(string? vendorCode = null, int days = 30)
        {
            var trendData = await _sellerService.GetSalesTrendAsync(vendorCode, days);
            await Clients.Caller.SendAsync("SalesTrendUpdated", trendData);
        }

        public override async Task OnConnectedAsync()
        {
            _logger.LogInformation("Client connected: {ConnectionId}", Context.ConnectionId);
            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            _logger.LogInformation("Client disconnected: {ConnectionId}", Context.ConnectionId);
            await base.OnDisconnectedAsync(exception);
        }
    }

    /// <summary>
    /// Service for broadcasting updates to connected clients
    /// </summary>
    public interface IDashboardBroadcaster
    {
        Task BroadcastSellerPanelUpdateAsync(string? vendorCode, SnappshopSellerPanelDto data);
        Task BroadcastAlertAsync(string? vendorCode, SellerPanelAlert alert);
    }

    public class DashboardBroadcaster : IDashboardBroadcaster
    {
        private readonly IHubContext<DashboardHub> _hubContext;

        public DashboardBroadcaster(IHubContext<DashboardHub> hubContext)
        {
            _hubContext = hubContext;
        }

        public async Task BroadcastSellerPanelUpdateAsync(string? vendorCode, SnappshopSellerPanelDto data)
        {
            await _hubContext.Clients.Group($"seller-{vendorCode ?? "default"}")
                .SendAsync("SellerPanelUpdated", data);
        }

        public async Task BroadcastAlertAsync(string? vendorCode, SellerPanelAlert alert)
        {
            await _hubContext.Clients.Group($"seller-{vendorCode ?? "default"}")
                .SendAsync("NewAlert", alert);
        }
    }
}
