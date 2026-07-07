using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class CalculatorSuccessTrackingConfiguration : IEntityTypeConfiguration<CalculatorSuccessTracking>
    {
        public void Configure(EntityTypeBuilder<CalculatorSuccessTracking> builder)
        {
            builder.ToTable("CalculatorSuccessTracking");

            builder.HasKey(e => e.Id);

            builder.Property(e => e.Id)
                .UseIdentityColumn();

            builder.Property(e => e.SnappShopProductId)
                .IsRequired()
                .HasMaxLength(50);

            builder.Property(e => e.LastPrice)
                .HasPrecision(18, 2);

            builder.Property(e => e.LastSupplierKey)
                .HasMaxLength(50);

            // Unique index on SnappShopProductId - only one tracking record per product
            builder.HasIndex(e => e.SnappShopProductId)
                .IsUnique()
                .HasDatabaseName("UX_CalculatorSuccessTracking_SnappShopProductId");

            // Index for cleanup queries
            builder.HasIndex(e => e.LastSuccessAtUtc)
                .HasDatabaseName("IX_CalculatorSuccessTracking_LastSuccessAtUtc");
        }
    }
}
