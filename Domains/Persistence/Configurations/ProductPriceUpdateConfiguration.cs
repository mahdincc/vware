using Domains;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace Application.Persistence.Configurations
{
    internal sealed class ProductPriceUpdateConfiguration : object,
        IEntityTypeConfiguration<ProductPriceUpdate>
    {
        public ProductPriceUpdateConfiguration() : base()
        {
        }

        public void Configure(EntityTypeBuilder<ProductPriceUpdate> builder)
        {
            builder
                .HasIndex(current => new { current.ProductId })
                .IsUnique(unique: false)
                ;

            builder
                .HasIndex(current => new { current.PriceUpdateId })
                .IsUnique(unique: false)
                ;

        }
    }
}
