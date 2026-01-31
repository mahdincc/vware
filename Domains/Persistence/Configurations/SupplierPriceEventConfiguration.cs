using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class SupplierPriceEventConfiguration : IEntityTypeConfiguration<SupplierPriceEvent>
    {
        public void Configure(EntityTypeBuilder<SupplierPriceEvent> builder)
        {
            builder.ToTable("SupplierPriceEvents");

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id)
                .UseIdentityColumn();

            builder.Property(e => e.OfferId).IsRequired();

            builder.Property(e => e.Price)
                .HasPrecision(18, 2);

            builder.Property(e => e.StockStatus)
                .IsRequired()
                .HasMaxLength(32)
                .IsUnicode(false);

            builder.Property(e => e.Status)
                .IsRequired()
                .HasMaxLength(32)
                .IsUnicode(false);

            builder.Property(e => e.EventAtUtc)
                .IsRequired()
                .HasDefaultValueSql("sysutcdatetime()");

            builder.HasIndex(e => new { e.OfferId, e.EventAtUtc })
                .IsDescending(false, true)
                .HasDatabaseName("IX_SupplierPriceEvents_OfferId_EventAtUtc");

            builder.HasIndex(e => e.EventAtUtc)
                .HasDatabaseName("IX_SupplierPriceEvents_EventAtUtc");

            builder.HasOne(e => e.Offer)
                .WithMany(o => o.PriceEvents)
                .HasForeignKey(e => e.OfferId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
