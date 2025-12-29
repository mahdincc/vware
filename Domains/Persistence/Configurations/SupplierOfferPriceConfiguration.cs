using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public sealed class SupplierOfferPriceConfiguration : IEntityTypeConfiguration<SupplierOfferPrice>
    {
        public void Configure(EntityTypeBuilder<SupplierOfferPrice> builder)
        {
            builder.ToTable("SupplierOfferPrices");

            builder.HasKey(x => x.Id);
            builder.Property(x => x.Id).ValueGeneratedNever();

            builder.Property(x => x.SupplierName).IsRequired().HasMaxLength(256);
            builder.Property(x => x.SupplierUrl).IsRequired().HasMaxLength(2048);
            builder.Property(x => x.ColorKey).IsRequired().HasMaxLength(256);
            builder.Property(x => x.WarrantyMonths);
            builder.Property(x => x.Price).HasPrecision(18, 2);
            builder.Property(x => x.Currency).HasMaxLength(8);
            builder.Property(x => x.Status).IsRequired().HasMaxLength(64);
            builder.Property(x => x.StatusDetail).HasMaxLength(256);
            builder.Property(x => x.EvidenceHash).HasMaxLength(128);
            builder.Property(x => x.LastCrawledAtUtc)
                .HasColumnType("datetime2")
                .IsRequired();

            builder.HasIndex(x => new { x.SupplierName, x.SupplierUrl, x.ColorKey, x.WarrantyMonths })
                .IsUnique()
                .HasDatabaseName("UX_SupplierOfferPrices_CanonicalKey")
                .HasFilter(null);

            // Index for date-based queries (e.g., "prices updated today", stale price detection)
            builder.HasIndex(x => x.LastCrawledAtUtc)
                .HasDatabaseName("IX_SupplierOfferPrices_LastCrawledAtUtc");

            // Index for filtering by supplier
            builder.HasIndex(x => x.SupplierName)
                .HasDatabaseName("IX_SupplierOfferPrices_SupplierName");

            // Index for status-based queries (e.g., "all out of stock items")
            builder.HasIndex(x => x.Status)
                .HasDatabaseName("IX_SupplierOfferPrices_Status");
        }
    }
}
