using Domains;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore;

namespace Persistence.Configurations
{
    internal sealed class SnappShopProductConfiguration : object,
        IEntityTypeConfiguration<SnappShopProduct>
    {
        public SnappShopProductConfiguration() : base()
        {
        }

        public void Configure(EntityTypeBuilder<SnappShopProduct> builder)
        {
            builder
                .Property(current => current.UniqId)
                .UseCollation("SQL_Latin1_General_CP1_CS_AS")
                ;

            builder
                .HasIndex(current => new { current.UniqId })
                .IsUnique(unique: true)
                ;

            // InsertDateTimeUtc: new column with DB default for UTC time
            builder.Property(e => e.InsertDateTimeUtc)
                .HasDefaultValueSql("SYSUTCDATETIME()")
                .IsRequired();

            // Decimal precision to match DB schema: decimal(18,2)
            builder.Property(e => e.Price)
                .HasPrecision(18, 2);

            builder.Property(e => e.BuyBox)
                .HasPrecision(18, 2);
        }
    }
}
