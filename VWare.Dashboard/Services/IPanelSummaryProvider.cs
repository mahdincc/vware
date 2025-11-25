using System.Threading;
using System.Threading.Tasks;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services
{
    public interface IPanelSummaryProvider
    {
        string PanelName { get; }

        Task<MarketplacePanelSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default);
    }
}
