using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class VWareProductConfiguration : IEntityTypeConfiguration<VWareProduct>
    {
        public void Configure(EntityTypeBuilder<VWareProduct> builder)
        {
            builder.ToTable("VWareProducts");

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).ValueGeneratedNever();

            builder.Property(e => e.VendorKey).HasMaxLength(64).IsUnicode(false);
            builder.Property(e => e.Title).HasMaxLength(512);
            builder.Property(e => e.TitleEn).HasMaxLength(512);
            builder.Property(e => e.Brand).HasMaxLength(128);
            builder.Property(e => e.CategoryKey).HasMaxLength(128);
            builder.Property(e => e.IsActive).IsRequired().HasDefaultValue(true);
            builder.Property(e => e.InsertDateTime)
                .HasDefaultValueSql("sysutcdatetime()")
                .ValueGeneratedOnAdd();

            builder.Property(e => e.UpdatedAtUtc)
                .HasDefaultValueSql("sysutcdatetime()");

            builder.HasIndex(e => new { e.VendorKey, e.CategoryKey })
                .HasDatabaseName("IX_VWareProducts_VendorKey_CategoryKey");

            builder.HasIndex(e => new { e.VendorKey, e.Title })
                .HasDatabaseName("IX_VWareProducts_VendorKey_Title");
        }
    }
}
