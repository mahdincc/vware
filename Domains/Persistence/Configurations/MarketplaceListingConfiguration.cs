using Domains;
using Domains.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class MarketplaceListingConfiguration : IEntityTypeConfiguration<MarketplaceListing>
    {
        public void Configure(EntityTypeBuilder<MarketplaceListing> builder)
        {
            builder.ToTable("MarketplaceListings");

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).ValueGeneratedNever();

            builder.Property(e => e.VendorKey).HasMaxLength(64);
            builder.Property(e => e.Marketplace).IsRequired().HasConversion<int>();
            builder.Property(e => e.ExternalId).IsRequired().HasMaxLength(128);
            builder.Property(e => e.Sku).HasMaxLength(128);
            builder.Property(e => e.CurrentPrice).HasPrecision(18, 2);
            builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
            builder.Property(e => e.IsBuyBox).IsRequired().HasDefaultValue(false);
            builder.Property(e => e.Stock).IsRequired().HasDefaultValue(0);
            builder.Property(e => e.SyncStatus).HasMaxLength(32).IsUnicode(false);
            builder.Property(e => e.InsertDateTime)
                .HasDefaultValueSql("sysutcdatetime()")
                .ValueGeneratedOnAdd();

            builder.HasIndex(e => new { e.VendorKey, e.Marketplace, e.ExternalId })
                .IsUnique()
                .HasDatabaseName("UX_MarketplaceListings_VendorKey_Marketplace_ExternalId");

            builder.HasIndex(e => new { e.VendorKey, e.Marketplace, e.Sku })
                .HasDatabaseName("IX_MarketplaceListings_VendorKey_Marketplace_Sku");

            builder.HasOne(e => e.VariantMap)
                .WithOne(map => map.MarketplaceListing)
                .HasForeignKey<MarketplaceListingVariantMap>(map => map.MarketplaceListingId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
