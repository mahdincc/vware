using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCalculatorSuccessTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CalculatorSuccessTracking",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SnappShopProductId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    LastSuccessAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastPrice = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    LastSupplierKey = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CalculatorRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CalculatorSuccessTracking", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CalculatorSuccessTracking_LastSuccessAtUtc",
                table: "CalculatorSuccessTracking",
                column: "LastSuccessAtUtc");

            migrationBuilder.CreateIndex(
                name: "UX_CalculatorSuccessTracking_SnappShopProductId",
                table: "CalculatorSuccessTracking",
                column: "SnappShopProductId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CalculatorSuccessTracking");
        }
    }
}
