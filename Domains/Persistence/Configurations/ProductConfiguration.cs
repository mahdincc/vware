using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    internal sealed class ProductConfiguration : object,
        IEntityTypeConfiguration<Product>
    {
        public ProductConfiguration() : base()
        {
        }

        public void Configure(EntityTypeBuilder<Product> builder)
        {
            builder
                .HasIndex(current => new { current.CrawlerId })
                .IsUnique(unique: false)
                ;

            builder
               .HasMany(current => current.ProductPriceUpdate)
               .WithOne(other => other.Product)
               .IsRequired(required: false)
               .HasForeignKey(other => other.ProductId)
               .OnDelete(deleteBehavior: DeleteBehavior.NoAction)
               ;
        }
    }
}
