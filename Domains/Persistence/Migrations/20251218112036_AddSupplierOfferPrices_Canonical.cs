using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSupplierOfferPrices_Canonical : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SupplierOfferPrices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SupplierName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    SupplierUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    ColorKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    WarrantyMonths = table.Column<int>(type: "int", nullable: true),
                    Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    Currency = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                    LastCrawledAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    StatusDetail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    EvidenceHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupplierOfferPrices", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "UX_SupplierOfferPrices_CanonicalKey",
                table: "SupplierOfferPrices",
                columns: new[] { "SupplierName", "SupplierUrl", "ColorKey", "WarrantyMonths" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SupplierOfferPrices");
        }
    }
}
