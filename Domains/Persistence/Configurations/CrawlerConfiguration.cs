using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    internal sealed class CrawlerConfiguration : object,
        IEntityTypeConfiguration<Crawler>
    {
        public CrawlerConfiguration() : base()
        {
        }

        public void Configure(EntityTypeBuilder<Crawler> builder)
        {
            builder
                .HasMany(current => current.Products)
                .WithOne(other => other.Crawler)
                .IsRequired(required: false)
                .HasForeignKey(other => other.CrawlerId)
                .OnDelete(deleteBehavior: DeleteBehavior.NoAction)
                ;

            builder
               .HasMany(current => current.PriceUpdate)
               .WithOne(other => other.Crawler)
               .IsRequired(required: false)
               .HasForeignKey(other => other.CrawlerId)
               .OnDelete(deleteBehavior: DeleteBehavior.NoAction)
               ;
        }
    }
}
