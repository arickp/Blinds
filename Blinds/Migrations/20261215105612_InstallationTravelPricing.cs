using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Blinds.Migrations
{
    /// <inheritdoc />
    public partial class InstallationTravelPricing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "FuelEfficiency",
                table: "InstallationSettings",
                type: "decimal(9,4)",
                precision: 9,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "FuelPerLiter",
                table: "InstallationSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "FuelPriceUsd",
                table: "InstallationSettings",
                type: "decimal(9,4)",
                precision: 9,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<bool>(
                name: "LitersPer100Km",
                table: "InstallationSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "TravelEnabled",
                table: "InstallationSettings",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "TravelFlatUsd",
                table: "InstallationSettings",
                type: "decimal(9,2)",
                precision: 9,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TravelMarkupPercent",
                table: "InstallationSettings",
                type: "decimal(9,4)",
                precision: 9,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.UpdateData(
                table: "InstallationSettings",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "FuelEfficiency", "FuelPerLiter", "FuelPriceUsd", "LitersPer100Km", "TravelEnabled", "TravelFlatUsd", "TravelMarkupPercent" },
                values: new object[] { 0m, false, 0m, false, false, 0m, 0m });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FuelEfficiency",
                table: "InstallationSettings");

            migrationBuilder.DropColumn(
                name: "FuelPerLiter",
                table: "InstallationSettings");

            migrationBuilder.DropColumn(
                name: "FuelPriceUsd",
                table: "InstallationSettings");

            migrationBuilder.DropColumn(
                name: "LitersPer100Km",
                table: "InstallationSettings");

            migrationBuilder.DropColumn(
                name: "TravelEnabled",
                table: "InstallationSettings");

            migrationBuilder.DropColumn(
                name: "TravelFlatUsd",
                table: "InstallationSettings");

            migrationBuilder.DropColumn(
                name: "TravelMarkupPercent",
                table: "InstallationSettings");
        }
    }
}
