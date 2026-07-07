using Domains;
using Domains.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class SupplierOfferConfiguration : IEntityTypeConfiguration<SupplierOffer>
    {
        public void Configure(EntityTypeBuilder<SupplierOffer> builder)
        {
            builder.ToTable("SupplierOffers");

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).ValueGeneratedNever();

            builder.Property(e => e.VendorKey).HasMaxLength(64);
            builder.Property(e => e.VWareProductVariantId).IsRequired();
            builder.Property(e => e.Shop).IsRequired().HasConversion<int>();
            builder.Property(e => e.Seller).HasMaxLength(256);
            builder.Property(e => e.Link).IsRequired().HasMaxLength(1024);
            builder.Property(e => e.ColorRaw).HasMaxLength(128);
            builder.Property(e => e.WarrantyRaw).HasMaxLength(128);
            builder.Property(e => e.Price).HasPrecision(18, 2).IsRequired();
            builder.Property(e => e.PriceWithDiscount).HasPrecision(18, 2);
            builder.Property(e => e.CanGetBox).IsRequired().HasDefaultValue(false);
            builder.Property(e => e.IsInBox).IsRequired().HasDefaultValue(false);
            builder.Property(e => e.StockStatus).HasMaxLength(32).IsUnicode(false);
            builder.Property(e => e.Currency).HasMaxLength(8).IsUnicode(false).HasDefaultValue("IRR");
            builder.Property(e => e.ConsecutiveFailures).IsRequired().HasDefaultValue(0);
            builder.Property(e => e.Status).HasMaxLength(32).IsUnicode(false);
            builder.Property(e => e.StatusDetail).HasMaxLength(256);
            builder.Property(e => e.InsertDateTime)
                .HasDefaultValueSql("sysutcdatetime()")
                .ValueGeneratedOnAdd();

            builder.HasIndex(e => new { e.VWareProductVariantId, e.InsertDateTime })
                .HasDatabaseName("IX_SupplierOffers_VariantId_InsertDateTime");

            builder.HasIndex(e => new { e.VendorKey, e.Shop })
                .HasDatabaseName("IX_SupplierOffers_VendorKey_Shop");

            builder.HasIndex(e => e.Link)
                .HasDatabaseName("IX_SupplierOffers_Link");

            builder.HasIndex(e => new { e.VWareProductVariantId, e.Status })
                .HasDatabaseName("IX_SupplierOffers_VariantId_Status");

            builder.HasOne(e => e.VWareProductVariant)
                .WithMany(v => v.SupplierOffers)
                .HasForeignKey(e => e.VWareProductVariantId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
