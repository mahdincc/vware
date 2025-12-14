using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Viravin.TapsiShop.Service.Core.Models;

namespace Viravin.TapsiShop.Service.Core
{
    public interface ITapsiPricingInputMapper
    {
        Task<TapsiPricingInput?> MapAsync(IReadOnlyList<object> row, int rowIndex, CancellationToken cancellationToken = default);
    }
}
