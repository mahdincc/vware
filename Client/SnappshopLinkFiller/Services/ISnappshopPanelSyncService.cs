using SnappshopLinkFiller.Models;

namespace SnappshopLinkFiller.Services
{
    public interface ISnappshopPanelSyncService
    {
        Task<PanelSyncResult> SyncMissingProductsAsync(CancellationToken cancellationToken = default);
    }
}
