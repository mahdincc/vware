using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services
{
    public class PanelSummaryAggregator
    {
        private readonly IReadOnlyCollection<IPanelSummaryProvider> _providers;

        public PanelSummaryAggregator(IEnumerable<IPanelSummaryProvider> providers)
        {
            _providers = providers.ToArray();
        }

        public Task<List<MarketplacePanelSummaryDto>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            return Task.WhenAll(_providers.Select(p => p.GetSummaryAsync(cancellationToken)))
                       .ContinueWith(t => new List<MarketplacePanelSummaryDto>(t.Result), cancellationToken);
        }

        public IPanelSummaryProvider? FindProvider(string panelName)
        {
            return _providers.FirstOrDefault(p => p.PanelName.Equals(panelName, StringComparison.OrdinalIgnoreCase));
        }
    }
}
