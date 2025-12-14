using System;
using System.Linq;
using Microsoft.Extensions.Options;
using Viravin.TapsiShop.Service.Options;

namespace Viravin.TapsiShop.Service.Core
{
    public class CategoryProfileResolver : ICategoryProfileResolver
    {
        private readonly TapsiCategoryPricingOptions _options;

        public CategoryProfileResolver(IOptions<TapsiCategoryPricingOptions> options)
        {
            _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        }

        public CategoryPricingProfile Resolve(string? categoryKey)
        {
            if (!string.IsNullOrWhiteSpace(categoryKey))
            {
                var normalized = categoryKey.Trim();
                var match = _options.CategoryProfiles.FirstOrDefault(p =>
                    string.Equals(p.CategoryKey?.Trim(), normalized, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    return match;
                }
            }

            return _options.DefaultProfile;
        }
    }
}
