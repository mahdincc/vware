using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services
{
    public class ServiceStatusAggregator
    {
        private readonly IReadOnlyCollection<IServiceStatusProvider> _providers;

        public ServiceStatusAggregator(IEnumerable<IServiceStatusProvider> providers)
        {
            _providers = providers.ToArray();
        }

        public Task<List<ServiceStatusDto>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            return Task.WhenAll(_providers.Select(p => p.GetStatusAsync(cancellationToken)))
                       .ContinueWith(t => new List<ServiceStatusDto>(t.Result), cancellationToken);
        }

        public IServiceStatusProvider? FindProvider(string serviceName)
        {
            return _providers.FirstOrDefault(p => p.Name.Equals(serviceName, StringComparison.OrdinalIgnoreCase));
        }
    }
}
