using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class ListingPriceDecisionConfiguration : IEntityTypeConfiguration<ListingPriceDecision>
    {
        public void Configure(EntityTypeBuilder<ListingPriceDecision> builder)
        {
            builder.ToTable("ListingPriceDecisions");

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id)
                .UseIdentityColumn();

            builder.Property(e => e.ListingId).IsRequired();

            builder.Property(e => e.PreviousPrice)
                .HasPrecision(18, 2);

            builder.Property(e => e.NewPrice)
                .IsRequired()
                .HasPrecision(18, 2);

            builder.Property(e => e.Reason)
                .HasMaxLength(256);

            builder.Property(e => e.DecisionAtUtc)
                .IsRequired()
                .HasDefaultValueSql("sysutcdatetime()");

            builder.HasIndex(e => e.ListingId)
                .HasDatabaseName("IX_ListingPriceDecisions_ListingId");

            builder.HasIndex(e => e.CalculatorRunId)
                .HasFilter("[CalculatorRunId] IS NOT NULL")
                .HasDatabaseName("IX_ListingPriceDecisions_CalculatorRunId");

            builder.HasOne(e => e.Listing)
                .WithMany(l => l.PriceDecisions)
                .HasForeignKey(e => e.ListingId)
                .OnDelete(DeleteBehavior.Cascade);
        }
    }
}
