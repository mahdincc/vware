using Domains;
using Domains.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class CalculatorRunConfiguration : IEntityTypeConfiguration<CalculatorRun>
    {
        public void Configure(EntityTypeBuilder<CalculatorRun> builder)
        {
            builder.ToTable("CalculatorRuns");

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).ValueGeneratedNever();

            builder.Property(e => e.Status)
                .IsRequired()
                .HasConversion<int>();

            builder.Property(e => e.StartedAtUtc)
                .HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(e => e.Source)
                .HasMaxLength(64);

            builder.Property(e => e.RunKey)
                .HasMaxLength(128);

            builder.Property(e => e.OptionsJson)
                .HasColumnType("nvarchar(max)");

            builder.Property(e => e.ErrorMessage)
                .HasMaxLength(2048);

            // Indexes
            builder.HasIndex(e => e.RunKey)
                .IsUnique()
                .HasFilter("[RunKey] IS NOT NULL")
                .HasDatabaseName("UX_CalculatorRuns_RunKey");

            builder.HasIndex(e => e.StartedAtUtc)
                .HasDatabaseName("IX_CalculatorRuns_StartedAtUtc");

            builder.HasIndex(e => e.Status)
                .HasDatabaseName("IX_CalculatorRuns_Status");

            builder.HasIndex(e => new { e.Status, e.StartedAtUtc })
                .HasDatabaseName("IX_CalculatorRuns_Status_StartedAtUtc");

            // Navigation to snapshots
            builder.HasMany(e => e.SnappShopOfferSnapshots)
                .WithOne(e => e.CalculatorRun)
                .HasForeignKey(e => e.CalculatorRunId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
