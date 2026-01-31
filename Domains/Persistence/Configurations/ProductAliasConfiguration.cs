using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class ProductAliasConfiguration : IEntityTypeConfiguration<ProductAlias>
    {
        public void Configure(EntityTypeBuilder<ProductAlias> builder)
        {
            builder.ToTable("ProductAliases");

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).ValueGeneratedNever();

            builder.Property(e => e.VariantId).IsRequired();

            builder.Property(e => e.AliasType)
                .IsRequired()
                .HasMaxLength(32)
                .IsUnicode(false);

            builder.Property(e => e.ExternalId)
                .IsRequired()
                .HasMaxLength(256);

            builder.Property(e => e.InsertDateTime)
                .HasDefaultValueSql("sysutcdatetime()")
                .ValueGeneratedOnAdd();

            builder.HasIndex(e => new { e.AliasType, e.ExternalId })
                .IsUnique()
                .HasDatabaseName("UX_ProductAliases_AliasType_ExternalId");

            builder.HasIndex(e => e.VariantId)
                .HasDatabaseName("IX_ProductAliases_VariantId");

            builder.HasOne(e => e.Variant)
                .WithMany(v => v.Aliases)
                .HasForeignKey(e => e.VariantId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
