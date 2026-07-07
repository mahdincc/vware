using Domains.Models.Calculator;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Persistence.Configurations
{
    /// <summary>
    /// EF Core configuration for calc.vw_SnappShopPricingInput
    /// This view is used as input for SnappShop pricing engine.
    /// </summary>
    public class SnappShopPricingInputConfiguration :
        IEntityTypeConfiguration<SnappShopPricingInput>
    {
        public void Configure(EntityTypeBuilder<SnappShopPricingInput> builder)
        {
            // It's a view, not a table
            builder.HasNoKey();

            // Schema + View name in SQL Server
            builder.ToView("vw_SnappShopPricingInput", "calc");

            // Optional: explicitly map property names if needed
            // (assuming column names match property names, no need for more config)
            // مثال:
            // builder.Property(p => p.ProductNumber).HasColumnName("ProductNumber");
        }
    }
}
