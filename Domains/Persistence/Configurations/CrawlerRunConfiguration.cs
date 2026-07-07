using Domains;
using Domains.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class CrawlerRunConfiguration : IEntityTypeConfiguration<CrawlerRun>
    {
        public void Configure(EntityTypeBuilder<CrawlerRun> builder)
        {
            builder.ToTable("CrawlerRuns");

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).ValueGeneratedNever();

            builder.Property(e => e.Source)
                .IsRequired()
                .HasMaxLength(32);

            builder.Property(e => e.Shop)
                .HasConversion<int>();

            builder.Property(e => e.Status)
                .HasConversion<int>();

            builder.Property(e => e.StartedAtUtc)
                .HasDefaultValueSql("sysutcdatetime()");

            builder.Property(e => e.RunKey)
                .HasMaxLength(128);

            builder.Property(e => e.OptionsJson)
                .HasColumnType("nvarchar(max)");

            builder.HasIndex(e => e.RunKey)
                .IsUnique()
                .HasFilter("[RunKey] IS NOT NULL")
                .HasDatabaseName("UX_CrawlerRuns_RunKey");

            builder.HasIndex(e => new { e.Shop, e.StartedAtUtc })
                .HasDatabaseName("IX_CrawlerRuns_Shop_StartedAtUtc");

            builder.HasMany(e => e.Pages)
                .WithOne(e => e.CrawlerRun)
                .HasForeignKey(e => e.CrawlerRunId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasMany(e => e.NormalizedItems)
                .WithOne(e => e.CrawlerRun)
                .HasForeignKey(e => e.CrawlerRunId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
