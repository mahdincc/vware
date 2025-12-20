using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CanonicalProductSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.SnappShopProducts', 'BuyBox') IS NULL
BEGIN
    ALTER TABLE [dbo].[SnappShopProducts]
    ADD [BuyBox] decimal(18,2) NULL;
END");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.SnappShopProducts', 'Price') IS NULL
BEGIN
    ALTER TABLE [dbo].[SnappShopProducts]
    ADD [Price] decimal(18,2) NULL;
END");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.SnappShopProducts', 'Price') IS NOT NULL
BEGIN
    EXEC('UPDATE [dbo].[SnappShopProducts] SET [Price] = 0 WHERE [Price] IS NULL;');
    EXEC('ALTER TABLE [dbo].[SnappShopProducts] ALTER COLUMN [Price] decimal(18,2) NOT NULL;');
END");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.SnappShopProducts', 'ShopCode') IS NULL
BEGIN
    ALTER TABLE [dbo].[SnappShopProducts]
    ADD [ShopCode] nvarchar(max) NULL;
END");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.SnappShopProducts', 'ShopCode') IS NOT NULL
BEGIN
    EXEC('UPDATE [dbo].[SnappShopProducts] SET [ShopCode] = '''' WHERE [ShopCode] IS NULL;');
    EXEC('ALTER TABLE [dbo].[SnappShopProducts] ALTER COLUMN [ShopCode] nvarchar(max) NOT NULL;');
END");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.SnappShopProducts', 'Stock') IS NULL
BEGIN
    ALTER TABLE [dbo].[SnappShopProducts]
    ADD [Stock] int NULL;
END");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.SnappShopProducts', 'Stock') IS NOT NULL
BEGIN
    EXEC('UPDATE [dbo].[SnappShopProducts] SET [Stock] = 0 WHERE [Stock] IS NULL;');
    EXEC('ALTER TABLE [dbo].[SnappShopProducts] ALTER COLUMN [Stock] int NOT NULL;');
END");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.SnappShopProducts', 'WarehouseStock') IS NULL
BEGIN
    ALTER TABLE [dbo].[SnappShopProducts]
    ADD [WarehouseStock] int NULL;
END");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.SnappShopProducts', 'WarehouseStock') IS NOT NULL
BEGIN
    EXEC('UPDATE [dbo].[SnappShopProducts] SET [WarehouseStock] = 0 WHERE [WarehouseStock] IS NULL;');
    EXEC('ALTER TABLE [dbo].[SnappShopProducts] ALTER COLUMN [WarehouseStock] int NOT NULL;');
END");

            migrationBuilder.CreateTable(
                name: "MarketplaceListings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Marketplace = table.Column<int>(type: "int", nullable: false),
                    ExternalId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Sku = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    InsertDateTime = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "sysutcdatetime()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarketplaceListings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VWareProducts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorKey = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    Title = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    Brand = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    CategoryKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    InsertDateTime = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "sysutcdatetime()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VWareProducts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VWareProductVariants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ColorKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    WarrantyMonths = table.Column<int>(type: "int", nullable: true),
                    VariantKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    InsertDateTime = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "sysutcdatetime()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VWareProductVariants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VWareProductVariants_VWareProducts_ProductId",
                        column: x => x.ProductId,
                        principalTable: "VWareProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MarketplaceListingVariantMap",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MarketplaceListingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VWareProductVariantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InsertDateTime = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "sysutcdatetime()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarketplaceListingVariantMap", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MarketplaceListingVariantMap_MarketplaceListings_MarketplaceListingId",
                        column: x => x.MarketplaceListingId,
                        principalTable: "MarketplaceListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MarketplaceListingVariantMap_VWareProductVariants_VWareProductVariantId",
                        column: x => x.VWareProductVariantId,
                        principalTable: "VWareProductVariants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SupplierOffers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    VWareProductVariantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Shop = table.Column<int>(type: "int", nullable: false),
                    Seller = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Link = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: false),
                    ColorRaw = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    WarrantyRaw = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PriceWithDiscount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CanGetBox = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsInBox = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CrawlerRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    InsertDateTime = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "sysutcdatetime()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierOffers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierOffers_VWareProductVariants_VWareProductVariantId",
                        column: x => x.VWareProductVariantId,
                        principalTable: "VWareProductVariants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PurchasePriceSnapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VendorKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    VWareProductVariantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SelectedOfferId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PurchasePrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Shop = table.Column<int>(type: "int", nullable: false),
                    RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InsertDateTime = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "sysutcdatetime()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PurchasePriceSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PurchasePriceSnapshots_SupplierOffers_SelectedOfferId",
                        column: x => x.SelectedOfferId,
                        principalTable: "SupplierOffers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PurchasePriceSnapshots_VWareProductVariants_VWareProductVariantId",
                        column: x => x.VWareProductVariantId,
                        principalTable: "VWareProductVariants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MarketplaceListings_VendorKey_Marketplace_Sku",
                table: "MarketplaceListings",
                columns: new[] { "VendorKey", "Marketplace", "Sku" });

            migrationBuilder.CreateIndex(
                name: "UX_MarketplaceListings_VendorKey_Marketplace_ExternalId",
                table: "MarketplaceListings",
                columns: new[] { "VendorKey", "Marketplace", "ExternalId" },
                unique: true,
                filter: "[VendorKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MarketplaceListingVariantMap_VWareProductVariantId",
                table: "MarketplaceListingVariantMap",
                column: "VWareProductVariantId");

            migrationBuilder.CreateIndex(
                name: "UX_MarketplaceListingVariantMap_MarketplaceListingId",
                table: "MarketplaceListingVariantMap",
                column: "MarketplaceListingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceSnapshots_RunId",
                table: "PurchasePriceSnapshots",
                column: "RunId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceSnapshots_SelectedOfferId",
                table: "PurchasePriceSnapshots",
                column: "SelectedOfferId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchasePriceSnapshots_VariantId_InsertDateTime",
                table: "PurchasePriceSnapshots",
                columns: new[] { "VWareProductVariantId", "InsertDateTime" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierOffers_Link",
                table: "SupplierOffers",
                column: "Link");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierOffers_VariantId_InsertDateTime",
                table: "SupplierOffers",
                columns: new[] { "VWareProductVariantId", "InsertDateTime" });

            migrationBuilder.CreateIndex(
                name: "IX_SupplierOffers_VendorKey_Shop",
                table: "SupplierOffers",
                columns: new[] { "VendorKey", "Shop" });

            migrationBuilder.CreateIndex(
                name: "IX_VWareProducts_VendorKey_CategoryKey",
                table: "VWareProducts",
                columns: new[] { "VendorKey", "CategoryKey" });

            migrationBuilder.CreateIndex(
                name: "IX_VWareProducts_VendorKey_Title",
                table: "VWareProducts",
                columns: new[] { "VendorKey", "Title" });

            migrationBuilder.CreateIndex(
                name: "IX_VWareProductVariants_ProductId",
                table: "VWareProductVariants",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_VWareProductVariants_ProductId_VariantKey",
                table: "VWareProductVariants",
                columns: new[] { "ProductId", "VariantKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MarketplaceListingVariantMap");

            migrationBuilder.DropTable(
                name: "PurchasePriceSnapshots");

            migrationBuilder.DropTable(
                name: "MarketplaceListings");

            migrationBuilder.DropTable(
                name: "SupplierOffers");

            migrationBuilder.DropTable(
                name: "VWareProductVariants");

            migrationBuilder.DropTable(
                name: "VWareProducts");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.SnappShopProducts', 'BuyBox') IS NOT NULL
BEGIN
    ALTER TABLE [dbo].[SnappShopProducts]
    DROP COLUMN [BuyBox];
END");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.SnappShopProducts', 'Price') IS NOT NULL
BEGIN
    ALTER TABLE [dbo].[SnappShopProducts]
    DROP COLUMN [Price];
END");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.SnappShopProducts', 'ShopCode') IS NOT NULL
BEGIN
    ALTER TABLE [dbo].[SnappShopProducts]
    DROP COLUMN [ShopCode];
END");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.SnappShopProducts', 'Stock') IS NOT NULL
BEGIN
    ALTER TABLE [dbo].[SnappShopProducts]
    DROP COLUMN [Stock];
END");

            migrationBuilder.Sql(@"
IF COL_LENGTH('dbo.SnappShopProducts', 'WarehouseStock') IS NOT NULL
BEGIN
    ALTER TABLE [dbo].[SnappShopProducts]
    DROP COLUMN [WarehouseStock];
END");
        }
    }
}
