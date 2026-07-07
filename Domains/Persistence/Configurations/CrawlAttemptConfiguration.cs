using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class CrawlAttemptConfiguration : IEntityTypeConfiguration<CrawlAttempt>
    {
        public void Configure(EntityTypeBuilder<CrawlAttempt> builder)
        {
            builder.ToTable("CrawlAttempts");

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id)
                .UseIdentityColumn();

            builder.Property(e => e.RunId).IsRequired();

            builder.Property(e => e.SupplierKey)
                .IsRequired()
                .HasMaxLength(32)
                .IsUnicode(false);

            builder.Property(e => e.TargetUrl)
                .IsRequired()
                .HasMaxLength(2048);

            builder.Property(e => e.Status)
                .IsRequired()
                .HasMaxLength(32)
                .IsUnicode(false);

            builder.Property(e => e.ErrorMessage)
                .HasMaxLength(512);

            builder.Property(e => e.AttemptedAtUtc).IsRequired();

            builder.HasIndex(e => e.RunId)
                .HasDatabaseName("IX_CrawlAttempts_RunId");

            builder.HasIndex(e => e.VariantId)
                .HasFilter("[VariantId] IS NOT NULL")
                .HasDatabaseName("IX_CrawlAttempts_VariantId");

            builder.HasIndex(e => e.AttemptedAtUtc)
                .IsDescending()
                .HasDatabaseName("IX_CrawlAttempts_AttemptedAtUtc");

            builder.HasOne(e => e.Run)
                .WithMany()
                .HasForeignKey(e => e.RunId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
