using Domains;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Application.Persistence.Configurations
{
    public class SnappShopOfferSnapshotConfiguration : IEntityTypeConfiguration<SnappShopOfferSnapshot>
    {
        public void Configure(EntityTypeBuilder<SnappShopOfferSnapshot> builder)
        {
            builder.ToTable("SnappShopOfferSnapshots");

            builder.HasKey(e => e.Id);
            builder.Property(e => e.Id).ValueGeneratedNever();

            builder.Property(e => e.CrawlRunId).IsRequired();
            builder.Property(e => e.Shop).IsRequired().HasConversion<int>();
            builder.Property(e => e.VendorKey).HasMaxLength(64);
            builder.Property(e => e.CapturedAtUtc).HasDefaultValueSql("SYSUTCDATETIME()");

            builder.Property(e => e.ProductUrl).HasMaxLength(1024);
            builder.Property(e => e.SnappShopProductId).HasMaxLength(64);
            builder.Property(e => e.ParentProductId).HasMaxLength(64);
            builder.Property(e => e.Sku).HasMaxLength(128);
            builder.Property(e => e.CategoryId).HasMaxLength(64);
            builder.Property(e => e.CategoryTitle).HasMaxLength(512);
            builder.Property(e => e.BrandTitleFa).HasMaxLength(256);
            builder.Property(e => e.BrandTitleEn).HasMaxLength(256);
            builder.Property(e => e.TitleFa).HasMaxLength(1024);
            builder.Property(e => e.TitleEn).HasMaxLength(1024);

            builder.Property(e => e.VariationId).HasMaxLength(64);
            builder.Property(e => e.AttributeValueId).HasMaxLength(64);
            builder.Property(e => e.ColorRaw).HasMaxLength(128);
            builder.Property(e => e.ColorNormalized).HasMaxLength(128);
            builder.Property(e => e.NormalizedVariantKey).HasMaxLength(256);
            builder.Property(e => e.WarrantyId).HasMaxLength(64);
            builder.Property(e => e.WarrantyTitle).HasMaxLength(256);
            builder.Property(e => e.WarrantyDuration).HasMaxLength(64);

            builder.Property(e => e.VWareProductVariantId);

            builder.Property(e => e.VendorId).HasMaxLength(64);
            builder.Property(e => e.VendorTitle).HasMaxLength(256);
            builder.Property(e => e.VendorHref).HasMaxLength(1024);
            builder.Property(e => e.VendorProductInfoId).HasMaxLength(64);

            builder.Property(e => e.Price).HasPrecision(18, 2);
            builder.Property(e => e.SpecialPrice).HasPrecision(18, 2);
            builder.Property(e => e.SpecialPriceDiscountType).HasMaxLength(64);
            builder.Property(e => e.PriceUnit).HasMaxLength(32);

            builder.Property(e => e.VendorRate).HasMaxLength(32);
            builder.Property(e => e.ProductAvailabilityMeta).HasMaxLength(64);

            builder.Property(e => e.DeliveryTypeText).HasMaxLength(64);

            builder.Property(e => e.RawJson).HasColumnType("nvarchar(max)");
            builder.Property(e => e.RawDomText).HasColumnType("nvarchar(max)");

            // Product-level attributes
            builder.Property(e => e.ProductRating).HasPrecision(5, 2);
            builder.Property(e => e.FeaturePackJson).HasColumnType("nvarchar(max)");
            builder.Property(e => e.AttributesJson).HasColumnType("nvarchar(max)");

            // Competitor data
            builder.Property(e => e.CompetitorsJson).HasColumnType("nvarchar(max)");

            // Derived BuyBox
            builder.Property(e => e.BuyBoxPrice).HasPrecision(18, 2);
            builder.Property(e => e.BuyBoxSellerName).HasMaxLength(256);
            builder.Property(e => e.BuyBoxDerivationMode).HasConversion<int>();

            // Best supplier
            builder.Property(e => e.BestSupplierName).HasMaxLength(256);
            builder.Property(e => e.BestSupplierPrice).HasPrecision(18, 2);
            builder.Property(e => e.BestSupplierShop).HasConversion<int?>();

            // Calculator output
            builder.Property(e => e.CalculatedPrice).HasPrecision(18, 2);
            builder.Property(e => e.PricingMethodUsed).HasMaxLength(64);
            builder.Property(e => e.SkipReason).HasMaxLength(128);

            // Win calculation reasons
            builder.Property(e => e.WinBuyBoxReason).HasMaxLength(128);
            builder.Property(e => e.WinAdiReason).HasMaxLength(128);
            builder.Property(e => e.WinbSarfeReason).HasMaxLength(128);
            builder.Property(e => e.WinExpressReason).HasMaxLength(128);

            // Indexes
            builder.HasIndex(e => e.CrawlRunId).HasDatabaseName("IX_SnappShopOfferSnapshots_CrawlRunId");
            builder.HasIndex(e => e.SnappShopProductId).HasDatabaseName("IX_SnappShopOfferSnapshots_SnappShopProductId");
            builder.HasIndex(e => e.ProductUrl).HasDatabaseName("IX_SnappShopOfferSnapshots_ProductUrl");
            builder.HasIndex(e => e.VariationId).HasDatabaseName("IX_SnappShopOfferSnapshots_VariationId");
            builder.HasIndex(e => e.VendorId).HasDatabaseName("IX_SnappShopOfferSnapshots_VendorId");
            builder.HasIndex(e => e.NormalizedVariantKey).HasDatabaseName("IX_SnappShopOfferSnapshots_NormalizedVariantKey");

            builder.HasIndex(e => new { e.SnappShopProductId, e.VariationId, e.VendorId, e.CrawlRunId })
                .HasDatabaseName("IX_SnappShopOfferSnapshots_LatestPerVariant")
                ;

            builder.HasOne(e => e.CrawlerRun)
                .WithMany()
                .HasForeignKey(e => e.CrawlRunId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(e => e.CalculatorRun)
                .WithMany(e => e.SnappShopOfferSnapshots)
                .HasForeignKey(e => e.CalculatorRunId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.HasOne(e => e.VWareProductVariant)
                .WithMany()
                .HasForeignKey(e => e.VWareProductVariantId)
                .OnDelete(DeleteBehavior.NoAction);

            // Index for CalculatorRunId
            builder.HasIndex(e => e.CalculatorRunId)
                .HasDatabaseName("IX_SnappShopOfferSnapshots_CalculatorRunId");
        }
    }
}
