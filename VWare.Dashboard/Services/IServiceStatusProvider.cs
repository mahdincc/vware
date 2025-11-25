using System.Threading;
using System.Threading.Tasks;
using VWare.Dashboard.Models;

namespace VWare.Dashboard.Services
{
    public interface IServiceStatusProvider
    {
        string Name { get; }

        Task<ServiceStatusDto> GetStatusAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Attempts to trigger a manual run/enqueue operation if supported.
        /// Returns true when the call was sent; false when the operation is not available.
        /// </summary>
        Task<bool> TryRunAsync(CancellationToken cancellationToken = default);
    }
}
