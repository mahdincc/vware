using Domains;
using Domains.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class CrawlerPageConfiguration : IEntityTypeConfiguration<CrawlerPage>
    {
        public void Configure(EntityTypeBuilder<CrawlerPage> builder)
        {
            builder.ToTable("CrawlerPages");

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).ValueGeneratedNever();

            builder.Property(e => e.CrawlerRunId).IsRequired();
            builder.Property(e => e.UrlKind).HasConversion<int>();
            builder.Property(e => e.SourceShop).HasConversion<int>();

            builder.Property(e => e.SourceUrl)
                .IsRequired()
                .HasMaxLength(1024);

            builder.Property(e => e.ContentType)
                .HasMaxLength(128);

            builder.Property(e => e.RawHtml)
                .HasColumnType("nvarchar(max)");

            builder.Property(e => e.RawHash)
                .HasMaxLength(64);

            builder.Property(e => e.ErrorType)
                .HasConversion<int>();

            builder.Property(e => e.ErrorMessage)
                .HasColumnType("nvarchar(max)");

            builder.Property(e => e.ParseWarningsJson)
                .HasColumnType("nvarchar(max)");

            builder.Property(e => e.FixturePath)
                .HasMaxLength(1024);

            builder.HasIndex(e => e.CrawlerRunId)
                .HasDatabaseName("IX_CrawlerPages_CrawlerRunId");

            builder.HasIndex(e => new { e.SourceShop, e.SourceUrl })
                .HasDatabaseName("IX_CrawlerPages_SourceShop_SourceUrl");

            builder.HasIndex(e => e.RawHash)
                .HasDatabaseName("IX_CrawlerPages_RawHash");

            // Composite index for fast deduplication during bulk crawls
            builder.HasIndex(e => new { e.CrawlerRunId, e.SourceUrl, e.RawHash })
                .HasDatabaseName("IX_CrawlerPages_RunId_SourceUrl_RawHash");

            // Index for date-based queries (e.g., "pages crawled today")
            builder.HasIndex(e => e.CapturedAtUtc)
                .HasDatabaseName("IX_CrawlerPages_CapturedAtUtc");
        }
    }
}
