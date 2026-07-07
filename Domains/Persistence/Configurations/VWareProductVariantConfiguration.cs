using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class VWareProductVariantConfiguration : IEntityTypeConfiguration<VWareProductVariant>
    {
        public void Configure(EntityTypeBuilder<VWareProductVariant> builder)
        {
            builder.ToTable("VWareProductVariants");

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).ValueGeneratedNever();

            builder.Property(e => e.ProductId).IsRequired();
            builder.Property(e => e.ColorKey).HasMaxLength(64);
            builder.Property(e => e.ColorDisplay).HasMaxLength(128);
            builder.Property(e => e.VariantKey).IsRequired().HasMaxLength(128);

            builder.Property(e => e.CurrentBestPrice).HasPrecision(18, 2);
            builder.Property(e => e.CurrentBestSupplier).HasMaxLength(64).IsUnicode(false);
            builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
            builder.Property(e => e.InsertDateTime)
                .HasDefaultValueSql("sysutcdatetime()")
                .ValueGeneratedOnAdd();

            builder.HasIndex(e => e.ProductId).HasDatabaseName("IX_VWareProductVariants_ProductId");
            builder.HasIndex(e => new { e.ProductId, e.VariantKey }).IsUnique();

            builder.HasIndex(e => e.CurrentBestPrice)
                .HasFilter("[CurrentBestPrice] IS NOT NULL")
                .HasDatabaseName("IX_VWareProductVariants_CurrentBestPrice");
        }
    }
}
