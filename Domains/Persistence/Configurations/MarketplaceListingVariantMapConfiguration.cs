using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class MarketplaceListingVariantMapConfiguration : IEntityTypeConfiguration<MarketplaceListingVariantMap>
    {
        public void Configure(EntityTypeBuilder<MarketplaceListingVariantMap> builder)
        {
            builder.ToTable("MarketplaceListingVariantMap");

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).ValueGeneratedNever();

            builder.Property(e => e.MarketplaceListingId).IsRequired();
            builder.Property(e => e.VWareProductVariantId).IsRequired();
            builder.Property(e => e.InsertDateTime)
                .HasDefaultValueSql("sysutcdatetime()")
                .ValueGeneratedOnAdd();

            builder.HasIndex(e => e.MarketplaceListingId)
                .IsUnique()
                .HasDatabaseName("UX_MarketplaceListingVariantMap_MarketplaceListingId");

            builder.HasIndex(e => e.VWareProductVariantId)
                .HasDatabaseName("IX_MarketplaceListingVariantMap_VWareProductVariantId");

            builder.HasOne(e => e.MarketplaceListing)
                .WithOne(p => p.VariantMap)
                .HasForeignKey<MarketplaceListingVariantMap>(e => e.MarketplaceListingId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(e => e.VWareProductVariant)
                .WithMany(v => v.MarketplaceListingVariantMaps)
                .HasForeignKey(e => e.VWareProductVariantId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
