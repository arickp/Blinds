using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Blinds.Migrations
{
    /// <inheritdoc />
    public partial class ApiUsageDashboard : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ApiBudgets",
                columns: table => new
                {
                    Service = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    MonthlyAllowance = table.Column<int>(type: "int", nullable: false),
                    WarnPercent = table.Column<int>(type: "int", nullable: false),
                    PricePerThousand = table.Column<decimal>(type: "decimal(12,4)", precision: 12, scale: 4, nullable: true),
                    Paused = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiBudgets", x => x.Service);
                });

            migrationBuilder.CreateTable(
                name: "ApiDays",
                columns: table => new
                {
                    Service = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    Requests = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiDays", x => new { x.Service, x.Day });
                });

            migrationBuilder.InsertData(
                table: "ApiBudgets",
                columns: new[] { "Service", "MonthlyAllowance", "Paused", "PricePerThousand", "WarnPercent" },
                values: new object[,]
                {
                    { "Places", 0, false, null, 80 },
                    { "Routes", 0, false, null, 80 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApiBudgets");

            migrationBuilder.DropTable(
                name: "ApiDays");
        }
    }
}
