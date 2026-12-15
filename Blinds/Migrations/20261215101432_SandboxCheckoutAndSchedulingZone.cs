using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Blinds.Migrations
{
    /// <inheritdoc />
    public partial class SandboxCheckoutAndSchedulingZone : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CheckoutDeadline",
                table: "QuoteDocuments",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "QuoteDocuments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "Labor",
                table: "QuoteDocuments",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "PaymentIntent",
                table: "QuoteDocuments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PaymentState",
                table: "QuoteDocuments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "Refunded",
                table: "QuoteDocuments",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "SessionId",
                table: "QuoteDocuments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Style",
                table: "QuoteDocuments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "Subtotal",
                table: "QuoteDocuments",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "TotalPaid",
                table: "QuoteDocuments",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "TimeZoneId",
                table: "InstallationSettings",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: false,
                defaultValue: "America/Chicago");

            migrationBuilder.AddColumn<bool>(
                name: "AwaitingPayment",
                table: "InstallationAppointments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "CatalogItem",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    ProductId = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CatalogItem", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ProcessedPayment",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(450)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProcessedPayment", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "CatalogItem",
                columns: new[] { "Id", "ProductId" },
                values: new object[,]
                {
                    { "Blackout", "prod_VoVTAoeyz6zzC0" },
                    { "Delivery", "prod_VoVTRB3CyZ6sd5" },
                    { "Labor", "prod_VoVTOLxOcg5r9d" },
                    { "Measurement", "prod_VoVT4D0rvQLRn5" },
                    { "Motorization", "prod_VoVTSGbQ3LBnuk" },
                    { "Roller", "prod_VoVTTl5a34lxQC" },
                    { "Venetian", "prod_VoVT8aMPfjX7Q6" }
                });

            migrationBuilder.UpdateData(
                table: "InstallationSettings",
                keyColumn: "Id",
                keyValue: 1,
                column: "TimeZoneId",
                value: "America/Chicago");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CatalogItem");

            migrationBuilder.DropTable(
                name: "ProcessedPayment");

            migrationBuilder.DropColumn(
                name: "CheckoutDeadline",
                table: "QuoteDocuments");

            migrationBuilder.DropColumn(
                name: "Currency",
                table: "QuoteDocuments");

            migrationBuilder.DropColumn(
                name: "Labor",
                table: "QuoteDocuments");

            migrationBuilder.DropColumn(
                name: "PaymentIntent",
                table: "QuoteDocuments");

            migrationBuilder.DropColumn(
                name: "PaymentState",
                table: "QuoteDocuments");

            migrationBuilder.DropColumn(
                name: "Refunded",
                table: "QuoteDocuments");

            migrationBuilder.DropColumn(
                name: "SessionId",
                table: "QuoteDocuments");

            migrationBuilder.DropColumn(
                name: "Style",
                table: "QuoteDocuments");

            migrationBuilder.DropColumn(
                name: "Subtotal",
                table: "QuoteDocuments");

            migrationBuilder.DropColumn(
                name: "TotalPaid",
                table: "QuoteDocuments");

            migrationBuilder.DropColumn(
                name: "TimeZoneId",
                table: "InstallationSettings");

            migrationBuilder.DropColumn(
                name: "AwaitingPayment",
                table: "InstallationAppointments");
        }
    }
}
