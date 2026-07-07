using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;
using Domains;
using System.Runtime.Intrinsics.X86;

namespace Application.Persistence.Configurations
{
    internal sealed class PriceUpdateConfiguration : object,
        IEntityTypeConfiguration<PriceUpdate>
    {
        public PriceUpdateConfiguration() : base()
        {
        }

        public void Configure(EntityTypeBuilder<PriceUpdate> builder)
        {
            builder
                .HasIndex(current => new { current.CrawlerId })
                .IsUnique(unique: false)
                ;

            builder.Property(c => c.Commission)
            .HasPrecision(18, 4)
            .HasColumnType("decimal(18,4)");

            builder.Property(c => c.DiscountPercentage)
            .HasPrecision(18, 4)
            .HasColumnType("decimal(18,4)");

            builder.Property(c => c.MinimumProfitPercentage)
            .HasPrecision(18, 4)
            .HasColumnType("decimal(18,4)");

            builder.Property(c => c.MaximumProfitPercentage)
            .HasPrecision(18, 4)
            .HasColumnType("decimal(18,4)");

            builder
               .HasMany(current => current.ProductPriceUpdate)
               .WithOne(other => other.PriceUpdate)
               .IsRequired(required: false)
               .HasForeignKey(other => other.PriceUpdateId)
               .OnDelete(deleteBehavior: DeleteBehavior.NoAction)
               ;
        }
    }
}
