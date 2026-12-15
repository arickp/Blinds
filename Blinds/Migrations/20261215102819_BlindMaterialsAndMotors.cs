using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Blinds.Migrations
{
    /// <inheritdoc />
    public partial class BlindMaterialsAndMotors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "MotorUsd",
                table: "QuotePricing",
                type: "decimal(11,2)",
                precision: 11,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "ProductTotalsJson",
                table: "QuoteDocuments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MaterialId",
                table: "Blinds",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Motorized",
                table: "Blinds",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "Materials",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Style = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Rate = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    Active = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Materials", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "Materials",
                columns: new[] { "Id", "Active", "Name", "Rate", "Style" },
                values: new object[,]
                {
                    { 1, true, "Polyester", 0.08m, "Roller" },
                    { 2, true, "Linen", 0.12m, "Roller" },
                    { 3, true, "Aluminum", 0.10m, "Venetian" },
                    { 4, true, "Faux Wood", 0.15m, "Venetian" },
                    { 5, true, "Real Wood", 0.22m, "Venetian" },
                    { 6, true, "Fabric", 0.14m, "Blackout" },
                    { 7, true, "Thermal", 0.18m, "Blackout" }
                });

            migrationBuilder.UpdateData(
                table: "QuotePricing",
                keyColumn: "Id",
                keyValue: 1,
                column: "MotorUsd",
                value: 150m);

            migrationBuilder.CreateIndex(
                name: "IX_Blinds_MaterialId",
                table: "Blinds",
                column: "MaterialId");

            migrationBuilder.CreateIndex(
                name: "IX_Materials_Style_Name",
                table: "Materials",
                columns: new[] { "Style", "Name" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Blinds_Materials_MaterialId",
                table: "Blinds",
                column: "MaterialId",
                principalTable: "Materials",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Blinds_Materials_MaterialId",
                table: "Blinds");

            migrationBuilder.DropTable(
                name: "Materials");

            migrationBuilder.DropIndex(
                name: "IX_Blinds_MaterialId",
                table: "Blinds");

            migrationBuilder.DropColumn(
                name: "MotorUsd",
                table: "QuotePricing");

            migrationBuilder.DropColumn(
                name: "ProductTotalsJson",
                table: "QuoteDocuments");

            migrationBuilder.DropColumn(
                name: "MaterialId",
                table: "Blinds");

            migrationBuilder.DropColumn(
                name: "Motorized",
                table: "Blinds");
        }
    }
}
