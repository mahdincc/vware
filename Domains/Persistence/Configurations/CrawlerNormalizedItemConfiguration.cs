using Domains;
using Domains.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class CrawlerNormalizedItemConfiguration : IEntityTypeConfiguration<CrawlerNormalizedItem>
    {
        public void Configure(EntityTypeBuilder<CrawlerNormalizedItem> builder)
        {
            builder.ToTable("CrawlerNormalizedItems");

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).ValueGeneratedNever();

            builder.Property(e => e.CrawlerRunId).IsRequired();
            builder.Property(e => e.CrawlerPageId);
            builder.Property(e => e.SourceShop).HasConversion<int>();

            builder.Property(e => e.SourceUrl)
                .IsRequired()
                .HasMaxLength(1024);

            builder.Property(e => e.ExternalId)
                .HasMaxLength(128);

            builder.Property(e => e.Title)
                .HasMaxLength(512);

            builder.Property(e => e.Brand)
                .HasMaxLength(128);

            builder.Property(e => e.Seller)
                .HasMaxLength(256);

            builder.Property(e => e.VariantKey)
                .IsRequired()
                .HasMaxLength(256);

            builder.Property(e => e.VariantAttributesJson)
                .HasColumnType("nvarchar(max)");

            builder.Property(e => e.Price)
                .HasPrecision(18, 2);

            builder.Property(e => e.PriceWithDiscount)
                .HasPrecision(18, 2);

            builder.Property(e => e.StockStatus)
                .HasMaxLength(32);

            builder.Property(e => e.Currency)
                .HasMaxLength(16);

            builder.Property(e => e.RawHash)
                .HasMaxLength(64);

            builder.Property(e => e.NormalizedHash)
                .IsRequired()
                .HasMaxLength(64);

            builder.Property(e => e.ParseWarningsJson)
                .HasColumnType("nvarchar(max)");

            builder.HasIndex(e => new { e.SourceShop, e.SourceUrl, e.VariantKey })
                .IsUnique()
                .HasDatabaseName("UX_CrawlerNormalizedItems_SourceShop_Url_VariantKey");

            builder.HasIndex(e => e.CrawlerRunId)
                .HasDatabaseName("IX_CrawlerNormalizedItems_CrawlerRunId");

            builder.HasIndex(e => e.CrawlerPageId)
                .HasDatabaseName("IX_CrawlerNormalizedItems_CrawlerPageId");

            builder.HasIndex(e => new { e.SourceShop, e.ExternalId })
                .HasDatabaseName("IX_CrawlerNormalizedItems_SourceShop_ExternalId");

            builder.HasIndex(e => e.NormalizedHash)
                .HasDatabaseName("IX_CrawlerNormalizedItems_NormalizedHash");

            builder.HasOne(e => e.CrawlerPage)
                .WithMany()
                .HasForeignKey(e => e.CrawlerPageId)
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}
