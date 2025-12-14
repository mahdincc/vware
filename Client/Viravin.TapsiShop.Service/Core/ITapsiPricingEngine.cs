using Viravin.TapsiShop.Service.Core.Models;

namespace Viravin.TapsiShop.Service.Core
{
    public interface ITapsiPricingEngine
    {
        TapsiPricingResult? Calculate(TapsiPricingInput input);
    }
}
