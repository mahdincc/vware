using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCalculatorQaFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AttributesJson",
                table: "SnappShopOfferSnapshots",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BestSupplierName",
                table: "SnappShopOfferSnapshots",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BestSupplierPrice",
                table: "SnappShopOfferSnapshots",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BestSupplierShop",
                table: "SnappShopOfferSnapshots",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BuyBoxDerivationMode",
                table: "SnappShopOfferSnapshots",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "BuyBoxPrice",
                table: "SnappShopOfferSnapshots",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BuyBoxSellerName",
                table: "SnappShopOfferSnapshots",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CalculatedPrice",
                table: "SnappShopOfferSnapshots",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CalculatorRunId",
                table: "SnappShopOfferSnapshots",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ColorNormalized",
                table: "SnappShopOfferSnapshots",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CompetitorCount",
                table: "SnappShopOfferSnapshots",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompetitorsJson",
                table: "SnappShopOfferSnapshots",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FeaturePackJson",
                table: "SnappShopOfferSnapshots",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NormalizedVariantKey",
                table: "SnappShopOfferSnapshots",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PricingMethodUsed",
                table: "SnappShopOfferSnapshots",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ProductRating",
                table: "SnappShopOfferSnapshots",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProductReviewCount",
                table: "SnappShopOfferSnapshots",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SkipReason",
                table: "SnappShopOfferSnapshots",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "UpdateApplied",
                table: "SnappShopOfferSnapshots",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "WinAdi",
                table: "SnappShopOfferSnapshots",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WinAdiReason",
                table: "SnappShopOfferSnapshots",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "WinBuyBox",
                table: "SnappShopOfferSnapshots",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WinBuyBoxReason",
                table: "SnappShopOfferSnapshots",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "WinExpress",
                table: "SnappShopOfferSnapshots",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WinExpressReason",
                table: "SnappShopOfferSnapshots",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "WinbSarfe",
                table: "SnappShopOfferSnapshots",
                type: "bit",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "WinbSarfeReason",
                table: "SnappShopOfferSnapshots",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CalculatorRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TotalVariants = table.Column<int>(type: "int", nullable: false),
                    SuccessCount = table.Column<int>(type: "int", nullable: false),
                    SkippedCount = table.Column<int>(type: "int", nullable: false),
                    FailedCount = table.Column<int>(type: "int", nullable: false),
                    UpdatesAppliedCount = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RunKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    OptionsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    DurationMs = table.Column<long>(type: "bigint", nullable: true),
                    QaExported = table.Column<bool>(type: "bit", nullable: false),
                    QaExportedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    InsertDateTime = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CalculatorRuns", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SnappShopOfferSnapshots_CalculatorRunId",
                table: "SnappShopOfferSnapshots",
                column: "CalculatorRunId");

            migrationBuilder.CreateIndex(
                name: "IX_SnappShopOfferSnapshots_NormalizedVariantKey",
                table: "SnappShopOfferSnapshots",
                column: "NormalizedVariantKey");

            migrationBuilder.CreateIndex(
                name: "IX_CalculatorRuns_StartedAtUtc",
                table: "CalculatorRuns",
                column: "StartedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_CalculatorRuns_Status",
                table: "CalculatorRuns",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_CalculatorRuns_Status_StartedAtUtc",
                table: "CalculatorRuns",
                columns: new[] { "Status", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_CalculatorRuns_RunKey",
                table: "CalculatorRuns",
                column: "RunKey",
                unique: true,
                filter: "[RunKey] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_SnappShopOfferSnapshots_CalculatorRuns_CalculatorRunId",
                table: "SnappShopOfferSnapshots",
                column: "CalculatorRunId",
                principalTable: "CalculatorRuns",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SnappShopOfferSnapshots_CalculatorRuns_CalculatorRunId",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropTable(
                name: "CalculatorRuns");

            migrationBuilder.DropIndex(
                name: "IX_SnappShopOfferSnapshots_CalculatorRunId",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropIndex(
                name: "IX_SnappShopOfferSnapshots_NormalizedVariantKey",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "AttributesJson",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "BestSupplierName",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "BestSupplierPrice",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "BestSupplierShop",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "BuyBoxDerivationMode",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "BuyBoxPrice",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "BuyBoxSellerName",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "CalculatedPrice",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "CalculatorRunId",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "ColorNormalized",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "CompetitorCount",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "CompetitorsJson",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "FeaturePackJson",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "NormalizedVariantKey",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "PricingMethodUsed",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "ProductRating",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "ProductReviewCount",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "SkipReason",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "UpdateApplied",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "WinAdi",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "WinAdiReason",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "WinBuyBox",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "WinBuyBoxReason",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "WinExpress",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "WinExpressReason",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "WinbSarfe",
                table: "SnappShopOfferSnapshots");

            migrationBuilder.DropColumn(
                name: "WinbSarfeReason",
                table: "SnappShopOfferSnapshots");
        }
    }
}
