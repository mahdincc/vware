using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class CrawlRunKpiSnapshotConfiguration : IEntityTypeConfiguration<CrawlRunKpiSnapshot>
    {
        public void Configure(EntityTypeBuilder<CrawlRunKpiSnapshot> builder)
        {
            builder.ToTable("CrawlRunKpiSnapshots");

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).ValueGeneratedNever();

            builder.Property(e => e.CrawlRunId);

            builder.Property(e => e.Timestamp)
                .HasDefaultValueSql("sysutcdatetime()");

            // KPI C1
            builder.Property(e => e.MatchRate)
                .HasPrecision(5, 4);

            // KPI C2
            builder.Property(e => e.ErrorRate)
                .HasPrecision(5, 4);

            builder.Property(e => e.ErrorBreakdownJson)
                .HasColumnType("nvarchar(max)");

            // KPI C3
            builder.Property(e => e.PersistenceRate)
                .HasPrecision(5, 4);

            // KPI C4
            builder.Property(e => e.QaAccuracy)
                .HasPrecision(5, 4);

            // Indexes
            builder.HasIndex(e => e.CrawlRunId)
                .HasDatabaseName("IX_CrawlRunKpiSnapshots_CrawlRunId");

            builder.HasIndex(e => e.Timestamp)
                .HasDatabaseName("IX_CrawlRunKpiSnapshots_Timestamp");
        }
    }
}
