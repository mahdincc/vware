using Viravin.TapsiShop.Service.Options;

namespace Viravin.TapsiShop.Service.Core
{
    public interface ICategoryProfileResolver
    {
        CategoryPricingProfile Resolve(string? categoryKey);
    }
}
