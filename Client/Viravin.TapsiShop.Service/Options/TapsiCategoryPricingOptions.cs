using System.Collections.Generic;

namespace Viravin.TapsiShop.Service.Options
{
    public class TapsiCategoryPricingOptions
    {
        public List<CategoryPricingProfile> CategoryProfiles { get; set; } = new();
        public CategoryPricingProfile DefaultProfile { get; set; } = new CategoryPricingProfile
        {
            CategoryKey = "default",
            CategoryName = "default",
            CommissionRate = 3m,
            InfrastructureFeeRate = 0.3m,
            TargetMarginPercent = 15m,
            MinMarginPercent = 10m,
            MaxMarginPercent = 20m,
            ExtraBufferPercent = 0m
        };
    }

    public class CategoryPricingProfile
    {
        public string CategoryKey { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public decimal CommissionRate { get; set; }
        public decimal InfrastructureFeeRate { get; set; }
        public decimal TargetMarginPercent { get; set; }
        public decimal MinMarginPercent { get; set; }
        public decimal MaxMarginPercent { get; set; }
        public decimal ExtraBufferPercent { get; set; }
    }
}
