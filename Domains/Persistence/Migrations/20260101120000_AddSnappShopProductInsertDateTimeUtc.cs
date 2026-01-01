using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSnappShopProductInsertDateTimeUtc : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Step 1: Add new InsertDateTimeUtc column as nullable first
            // (to allow backfill without failing for existing rows)
            migrationBuilder.AddColumn<DateTime>(
                name: "InsertDateTimeUtc",
                table: "SnappShopProducts",
                type: "datetime2",
                nullable: true);

            // Step 2: Backfill existing rows
            // NOTE: Legacy InsertDateTime may have been local time historically.
            // We copy the value as-is; it was documented as UTC in comments but
            // there's no guarantee for very old rows. This is a conservative backfill.
            migrationBuilder.Sql(@"
                UPDATE [SnappShopProducts]
                SET [InsertDateTimeUtc] = [InsertDateTime]
                WHERE [InsertDateTimeUtc] IS NULL
            ");

            // Step 3: Alter column to NOT NULL with default SYSUTCDATETIME()
            migrationBuilder.AlterColumn<DateTime>(
                name: "InsertDateTimeUtc",
                table: "SnappShopProducts",
                type: "datetime2",
                nullable: false,
                defaultValueSql: "SYSUTCDATETIME()",
                oldClrType: typeof(DateTime),
                oldType: "datetime2",
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "InsertDateTimeUtc",
                table: "SnappShopProducts");
        }
    }
}
