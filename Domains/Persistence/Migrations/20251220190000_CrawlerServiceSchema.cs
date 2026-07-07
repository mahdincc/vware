using System;
using Application.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations
{
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20251220190000_CrawlerServiceSchema")]
    public partial class CrawlerServiceSchema : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CrawlerRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InsertDateTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Shop = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    StartedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "sysutcdatetime()"),
                    CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TotalPages = table.Column<int>(type: "int", nullable: false),
                    SuccessCount = table.Column<int>(type: "int", nullable: false),
                    FailureCount = table.Column<int>(type: "int", nullable: false),
                    OptionsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RunKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CrawlerRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CrawlerPages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InsertDateTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CrawlerRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UrlKind = table.Column<int>(type: "int", nullable: false),
                    SourceShop = table.Column<int>(type: "int", nullable: false),
                    SourceUrl = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: false),
                    CapturedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    HttpStatusCode = table.Column<int>(type: "int", nullable: true),
                    ContentType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    RawHtml = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    RawHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ErrorType = table.Column<int>(type: "int", nullable: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ParseWarningsJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FixturePath = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CrawlerPages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CrawlerPages_CrawlerRuns_CrawlerRunId",
                        column: x => x.CrawlerRunId,
                        principalTable: "CrawlerRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CrawlerNormalizedItems",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InsertDateTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CrawlerRunId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CrawlerPageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceShop = table.Column<int>(type: "int", nullable: false),
                    SourceUrl = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: false),
                    ExternalId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    Title = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    Brand = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    Seller = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    VariantKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    VariantAttributesJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    PriceWithDiscount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    StockStatus = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Quantity = table.Column<int>(type: "int", nullable: true),
                    Currency = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    CapturedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RawHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    NormalizedHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ParseWarningsJson = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CrawlerNormalizedItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CrawlerNormalizedItems_CrawlerPages_CrawlerPageId",
                        column: x => x.CrawlerPageId,
                        principalTable: "CrawlerPages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CrawlerNormalizedItems_CrawlerRuns_CrawlerRunId",
                        column: x => x.CrawlerRunId,
                        principalTable: "CrawlerRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "UX_CrawlerRuns_RunKey",
                table: "CrawlerRuns",
                column: "RunKey",
                unique: true,
                filter: "[RunKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CrawlerRuns_Shop_StartedAtUtc",
                table: "CrawlerRuns",
                columns: new[] { "Shop", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CrawlerPages_CrawlerRunId",
                table: "CrawlerPages",
                column: "CrawlerRunId");

            migrationBuilder.CreateIndex(
                name: "IX_CrawlerPages_SourceShop_SourceUrl",
                table: "CrawlerPages",
                columns: new[] { "SourceShop", "SourceUrl" });

            migrationBuilder.CreateIndex(
                name: "IX_CrawlerPages_RawHash",
                table: "CrawlerPages",
                column: "RawHash");

            migrationBuilder.CreateIndex(
                name: "UX_CrawlerNormalizedItems_SourceShop_Url_VariantKey",
                table: "CrawlerNormalizedItems",
                columns: new[] { "SourceShop", "SourceUrl", "VariantKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CrawlerNormalizedItems_CrawlerRunId",
                table: "CrawlerNormalizedItems",
                column: "CrawlerRunId");

            migrationBuilder.CreateIndex(
                name: "IX_CrawlerNormalizedItems_CrawlerPageId",
                table: "CrawlerNormalizedItems",
                column: "CrawlerPageId");

            migrationBuilder.CreateIndex(
                name: "IX_CrawlerNormalizedItems_SourceShop_ExternalId",
                table: "CrawlerNormalizedItems",
                columns: new[] { "SourceShop", "ExternalId" });

            migrationBuilder.CreateIndex(
                name: "IX_CrawlerNormalizedItems_NormalizedHash",
                table: "CrawlerNormalizedItems",
                column: "NormalizedHash");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CrawlerNormalizedItems");

            migrationBuilder.DropTable(
                name: "CrawlerPages");

            migrationBuilder.DropTable(
                name: "CrawlerRuns");
        }
    }
}
