using Domains;
using Domains.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class PurchasePriceSnapshotConfiguration : IEntityTypeConfiguration<PurchasePriceSnapshot>
    {
        public void Configure(EntityTypeBuilder<PurchasePriceSnapshot> builder)
        {
            builder.ToTable("PurchasePriceSnapshots");

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).ValueGeneratedNever();

            builder.Property(e => e.VendorKey).HasMaxLength(64);
            builder.Property(e => e.VWareProductVariantId).IsRequired();
            builder.Property(e => e.SelectedOfferId);
            builder.Property(e => e.PurchasePrice).HasPrecision(18, 2).IsRequired();
            builder.Property(e => e.Shop).IsRequired().HasConversion<int>();
            builder.Property(e => e.RunId).IsRequired();
            builder.Property(e => e.InsertDateTime)
                .HasDefaultValueSql("sysutcdatetime()")
                .ValueGeneratedOnAdd();

            builder.HasIndex(e => new { e.VWareProductVariantId, e.InsertDateTime })
                .HasDatabaseName("IX_PurchasePriceSnapshots_VariantId_InsertDateTime");

            builder.HasIndex(e => e.RunId)
                .HasDatabaseName("IX_PurchasePriceSnapshots_RunId");

            builder.HasOne(e => e.VWareProductVariant)
                .WithMany(v => v.PurchasePriceSnapshots)
                .HasForeignKey(e => e.VWareProductVariantId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(e => e.SelectedOffer)
                .WithMany(o => o.PurchasePriceSnapshots)
                .HasForeignKey(e => e.SelectedOfferId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
