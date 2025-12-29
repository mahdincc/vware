using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBulkPerformanceIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SnappShopOfferSnapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CrawlRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Shop = table.Column<int>(type: "int", nullable: false),
                    VendorKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    CapturedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    ProductUrl = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    SnappShopProductId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ParentProductId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ProductNumber = table.Column<long>(type: "bigint", nullable: true),
                    Sku = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    CategoryId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    CategoryTitle = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    BrandTitleFa = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    BrandTitleEn = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    TitleFa = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    TitleEn = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    VariationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    AttributeValueId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ColorRaw = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    WarrantyId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    WarrantyTitle = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    WarrantyDuration = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    VWareProductVariantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VendorId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    VendorTitle = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    VendorHref = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    VendorProductInfoId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    SpecialPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    SpecialPricePercentDiscount = table.Column<int>(type: "int", nullable: true),
                    SpecialPriceDiscountType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    PriceUnit = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Stock = table.Column<int>(type: "int", nullable: true),
                    IsAvailableInShop = table.Column<bool>(type: "bit", nullable: true),
                    IsAvailableInVendorInventory = table.Column<bool>(type: "bit", nullable: true),
                    ShowRemainingStock = table.Column<bool>(type: "bit", nullable: true),
                    VendorRate = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    ProductAvailabilityMeta = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ShipNormalEnabled = table.Column<bool>(type: "bit", nullable: true),
                    ShipAsapEnabled = table.Column<bool>(type: "bit", nullable: true),
                    ShipBySellerEnabled = table.Column<bool>(type: "bit", nullable: true),
                    HeavyEnabled = table.Column<bool>(type: "bit", nullable: true),
                    HeavyShipBySellerEnabled = table.Column<bool>(type: "bit", nullable: true),
                    DeliveryTypeText = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    IsInBox = table.Column<bool>(type: "bit", nullable: false),
                    SellerRank = table.Column<int>(type: "int", nullable: true),
                    RawJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RawDomText = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    InsertDateTime = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SnappShopOfferSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SnappShopOfferSnapshots_CrawlerRuns_CrawlRunId",
                        column: x => x.CrawlRunId,
                        principalTable: "CrawlerRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SnappShopOfferSnapshots_VWareProductVariants_VWareProductVariantId",
                        column: x => x.VWareProductVariantId,
                        principalTable: "VWareProductVariants",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierOfferPrices_LastCrawledAtUtc",
                table: "SupplierOfferPrices",
                column: "LastCrawledAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierOfferPrices_Status",
                table: "SupplierOfferPrices",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierOfferPrices_SupplierName",
                table: "SupplierOfferPrices",
                column: "SupplierName");

            migrationBuilder.CreateIndex(
                name: "IX_CrawlerPages_CapturedAtUtc",
                table: "CrawlerPages",
                column: "CapturedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_CrawlerPages_RunId_SourceUrl_RawHash",
                table: "CrawlerPages",
                columns: new[] { "CrawlerRunId", "SourceUrl", "RawHash" });

            migrationBuilder.CreateIndex(
                name: "IX_SnappShopOfferSnapshots_CrawlRunId",
                table: "SnappShopOfferSnapshots",
                column: "CrawlRunId");

            migrationBuilder.CreateIndex(
                name: "IX_SnappShopOfferSnapshots_LatestPerVariant",
                table: "SnappShopOfferSnapshots",
                columns: new[] { "SnappShopProductId", "VariationId", "VendorId", "CrawlRunId" });

            migrationBuilder.CreateIndex(
                name: "IX_SnappShopOfferSnapshots_ProductUrl",
                table: "SnappShopOfferSnapshots",
                column: "ProductUrl");

            migrationBuilder.CreateIndex(
                name: "IX_SnappShopOfferSnapshots_SnappShopProductId",
                table: "SnappShopOfferSnapshots",
                column: "SnappShopProductId");

            migrationBuilder.CreateIndex(
                name: "IX_SnappShopOfferSnapshots_VariationId",
                table: "SnappShopOfferSnapshots",
                column: "VariationId");

            migrationBuilder.CreateIndex(
                name: "IX_SnappShopOfferSnapshots_VendorId",
                table: "SnappShopOfferSnapshots",
                column: "VendorId");

            migrationBuilder.CreateIndex(
                name: "IX_SnappShopOfferSnapshots_VWareProductVariantId",
                table: "SnappShopOfferSnapshots",
                column: "VWareProductVariantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SnappShopOfferSnapshots");

            migrationBuilder.DropIndex(
                name: "IX_SupplierOfferPrices_LastCrawledAtUtc",
                table: "SupplierOfferPrices");

            migrationBuilder.DropIndex(
                name: "IX_SupplierOfferPrices_Status",
                table: "SupplierOfferPrices");

            migrationBuilder.DropIndex(
                name: "IX_SupplierOfferPrices_SupplierName",
                table: "SupplierOfferPrices");

            migrationBuilder.DropIndex(
                name: "IX_CrawlerPages_CapturedAtUtc",
                table: "CrawlerPages");

            migrationBuilder.DropIndex(
                name: "IX_CrawlerPages_RunId_SourceUrl_RawHash",
                table: "CrawlerPages");
        }
    }
}
