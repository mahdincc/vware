using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SchemaRedesignPhase1_NewTablesAndColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ColorDisplay",
                table: "VWareProductVariants",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CurrentBestPrice",
                table: "VWareProductVariants",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrentBestSupplier",
                table: "VWareProductVariants",
                type: "varchar(64)",
                unicode: false,
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PriceUpdatedAtUtc",
                table: "VWareProductVariants",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TitleEn",
                table: "VWareProducts",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAtUtc",
                table: "VWareProducts",
                type: "datetime2",
                nullable: false,
                defaultValueSql: "sysutcdatetime()");

            migrationBuilder.AddColumn<int>(
                name: "ConsecutiveFailures",
                table: "SupplierOffers",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "SupplierOffers",
                type: "varchar(8)",
                unicode: false,
                maxLength: 8,
                nullable: true,
                defaultValue: "IRR");

            migrationBuilder.AddColumn<DateTime>(
                name: "LastCrawledAtUtc",
                table: "SupplierOffers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastSuccessAtUtc",
                table: "SupplierOffers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "SupplierOffers",
                type: "varchar(32)",
                unicode: false,
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StatusDetail",
                table: "SupplierOffers",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StockStatus",
                table: "SupplierOffers",
                type: "varchar(32)",
                unicode: false,
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CurrentPrice",
                table: "MarketplaceListings",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsBuyBox",
                table: "MarketplaceListings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastSyncedAtUtc",
                table: "MarketplaceListings",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Stock",
                table: "MarketplaceListings",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "SyncStatus",
                table: "MarketplaceListings",
                type: "varchar(32)",
                unicode: false,
                maxLength: 32,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CrawlAttempts",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SupplierKey = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    TargetUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    VariantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    HttpStatus = table.Column<int>(type: "int", nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    ExtractedDataJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AttemptedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DurationMs = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CrawlAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CrawlAttempts_CrawlerRuns_RunId",
                        column: x => x.RunId,
                        principalTable: "CrawlerRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ListingPriceDecisions",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ListingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    NewPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    BestSupplierOfferId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CalculatorRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DecisionAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "sysutcdatetime()"),
                    AppliedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ListingPriceDecisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ListingPriceDecisions_MarketplaceListings_ListingId",
                        column: x => x.ListingId,
                        principalTable: "MarketplaceListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProductAliases",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VariantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AliasType = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    ExternalId = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    InsertDateTime = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "sysutcdatetime()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductAliases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProductAliases_VWareProductVariants_VariantId",
                        column: x => x.VariantId,
                        principalTable: "VWareProductVariants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SupplierPriceEvents",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OfferId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    StockStatus = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    Status = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    EventAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "sysutcdatetime()"),
                    CrawlerRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierPriceEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupplierPriceEvents_SupplierOffers_OfferId",
                        column: x => x.OfferId,
                        principalTable: "SupplierOffers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VWareProductVariants_CurrentBestPrice",
                table: "VWareProductVariants",
                column: "CurrentBestPrice",
                filter: "[CurrentBestPrice] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierOffers_VariantId_Status",
                table: "SupplierOffers",
                columns: new[] { "VWareProductVariantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CrawlAttempts_AttemptedAtUtc",
                table: "CrawlAttempts",
                column: "AttemptedAtUtc",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_CrawlAttempts_RunId",
                table: "CrawlAttempts",
                column: "RunId");

            migrationBuilder.CreateIndex(
                name: "IX_CrawlAttempts_VariantId",
                table: "CrawlAttempts",
                column: "VariantId",
                filter: "[VariantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ListingPriceDecisions_CalculatorRunId",
                table: "ListingPriceDecisions",
                column: "CalculatorRunId",
                filter: "[CalculatorRunId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ListingPriceDecisions_ListingId",
                table: "ListingPriceDecisions",
                column: "ListingId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductAliases_VariantId",
                table: "ProductAliases",
                column: "VariantId");

            migrationBuilder.CreateIndex(
                name: "UX_ProductAliases_AliasType_ExternalId",
                table: "ProductAliases",
                columns: new[] { "AliasType", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPriceEvents_EventAtUtc",
                table: "SupplierPriceEvents",
                column: "EventAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_SupplierPriceEvents_OfferId_EventAtUtc",
                table: "SupplierPriceEvents",
                columns: new[] { "OfferId", "EventAtUtc" },
                descending: new[] { false, true });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CrawlAttempts");

            migrationBuilder.DropTable(
                name: "ListingPriceDecisions");

            migrationBuilder.DropTable(
                name: "ProductAliases");

            migrationBuilder.DropTable(
                name: "SupplierPriceEvents");

            migrationBuilder.DropIndex(
                name: "IX_VWareProductVariants_CurrentBestPrice",
                table: "VWareProductVariants");

            migrationBuilder.DropIndex(
                name: "IX_SupplierOffers_VariantId_Status",
                table: "SupplierOffers");

            migrationBuilder.DropColumn(
                name: "ColorDisplay",
                table: "VWareProductVariants");

            migrationBuilder.DropColumn(
                name: "CurrentBestPrice",
                table: "VWareProductVariants");

            migrationBuilder.DropColumn(
                name: "CurrentBestSupplier",
                table: "VWareProductVariants");

            migrationBuilder.DropColumn(
                name: "PriceUpdatedAtUtc",
                table: "VWareProductVariants");

            migrationBuilder.DropColumn(
                name: "TitleEn",
                table: "VWareProducts");

            migrationBuilder.DropColumn(
                name: "UpdatedAtUtc",
                table: "VWareProducts");

            migrationBuilder.DropColumn(
                name: "ConsecutiveFailures",
                table: "SupplierOffers");

            migrationBuilder.DropColumn(
                name: "Currency",
                table: "SupplierOffers");

            migrationBuilder.DropColumn(
                name: "LastCrawledAtUtc",
                table: "SupplierOffers");

            migrationBuilder.DropColumn(
                name: "LastSuccessAtUtc",
                table: "SupplierOffers");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "SupplierOffers");

            migrationBuilder.DropColumn(
                name: "StatusDetail",
                table: "SupplierOffers");

            migrationBuilder.DropColumn(
                name: "StockStatus",
                table: "SupplierOffers");

            migrationBuilder.DropColumn(
                name: "CurrentPrice",
                table: "MarketplaceListings");

            migrationBuilder.DropColumn(
                name: "IsBuyBox",
                table: "MarketplaceListings");

            migrationBuilder.DropColumn(
                name: "LastSyncedAtUtc",
                table: "MarketplaceListings");

            migrationBuilder.DropColumn(
                name: "Stock",
                table: "MarketplaceListings");

            migrationBuilder.DropColumn(
                name: "SyncStatus",
                table: "MarketplaceListings");
        }
    }
}
