using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Blinds.Migrations
{
    /// <inheritdoc />
    public partial class SalesQuoteAnalysis : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Currency",
                table: "QuoteDocuments",
                type: "nvarchar(450)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CreatedAtUtc",
                table: "QuoteDocuments",
                type: "datetimeoffset",
                nullable: false,
                defaultValueSql: "TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')");

            migrationBuilder.AddColumn<bool>(
                name: "CreationDateEstimated",
                table: "QuoteDocuments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PaidAtUtc",
                table: "QuoteDocuments",
                type: "datetimeoffset",
                nullable: true);

            // Only rows present during the migration are historical estimates.
            migrationBuilder.Sql("EXEC(N'UPDATE dbo.QuoteDocuments SET CreatedAtUtc = ''2026-12-15T12:00:00+00:00'', CreationDateEstimated = 1');");
            using var reader = new StreamReader(typeof(SalesQuoteAnalysis).Assembly
                .GetManifestResourceStream("Blinds.Reports.SalesQuoteAnalysis.sql")!);
            migrationBuilder.Sql("EXEC(N'" + reader.ReadToEnd().Replace("'", "''") + "');");
            migrationBuilder.Sql("IF USER_ID(N'Blinds') IS NOT NULL EXEC(N'GRANT EXECUTE ON dbo.SalesQuoteAnalysis TO [Blinds]');");

            migrationBuilder.CreateIndex(
                name: "IX_QuoteDocuments_Currency_CreatedAtUtc",
                table: "QuoteDocuments",
                columns: new[] { "Currency", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.SalesQuoteAnalysis;");
            migrationBuilder.DropIndex(
                name: "IX_QuoteDocuments_Currency_CreatedAtUtc",
                table: "QuoteDocuments");

            migrationBuilder.DropColumn(
                name: "CreatedAtUtc",
                table: "QuoteDocuments");

            migrationBuilder.DropColumn(
                name: "CreationDateEstimated",
                table: "QuoteDocuments");

            migrationBuilder.DropColumn(
                name: "PaidAtUtc",
                table: "QuoteDocuments");

            migrationBuilder.AlterColumn<string>(
                name: "Currency",
                table: "QuoteDocuments",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldNullable: true);
        }
    }
}
