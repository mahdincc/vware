using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    internal sealed class ShopConfiguration
        : object,
        IEntityTypeConfiguration<Shop>
    {
        public ShopConfiguration() : base()
        {
        }

        public void Configure(EntityTypeBuilder<Shop> builder)
        {
            builder
                .HasIndex(current => new { current.Name })
                .IsUnique(unique: true)
                ;

            builder.Property(c => c.TaskDelay)
            .HasPrecision(18, 4)
            .HasColumnType("decimal(18,4)");
        }
    }
}
