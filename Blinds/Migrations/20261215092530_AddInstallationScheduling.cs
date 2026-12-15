using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Blinds.Migrations
{
    /// <inheritdoc />
    public partial class AddInstallationScheduling : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ProposedInstallationJson",
                table: "QuoteDocuments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "InstallationAppointments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InstallationSpecialistId = table.Column<int>(type: "int", nullable: false),
                    BusyFrom = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Start = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    End = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Address = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstallationAppointments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "InstallationSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    HeadquartersAddress = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    BreakMinutesBetweenCustomers = table.Column<int>(type: "int", nullable: false),
                    LaborMarkupFlatUsd = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false),
                    LaborMarkupPercent = table.Column<decimal>(type: "decimal(7,4)", precision: 7, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstallationSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "InstallationSpecialists",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    HourlyRateUsd = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstallationSpecialists", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "InstallationBreaks",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstallationSpecialistId = table.Column<int>(type: "int", nullable: false),
                    Day = table.Column<int>(type: "int", nullable: true),
                    Start = table.Column<TimeOnly>(type: "time", nullable: false),
                    End = table.Column<TimeOnly>(type: "time", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstallationBreaks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InstallationBreaks_InstallationSpecialists_InstallationSpecialistId",
                        column: x => x.InstallationSpecialistId,
                        principalTable: "InstallationSpecialists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InstallationShifts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstallationSpecialistId = table.Column<int>(type: "int", nullable: false),
                    Day = table.Column<int>(type: "int", nullable: false),
                    Start = table.Column<TimeOnly>(type: "time", nullable: false),
                    End = table.Column<TimeOnly>(type: "time", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstallationShifts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InstallationShifts_InstallationSpecialists_InstallationSpecialistId",
                        column: x => x.InstallationSpecialistId,
                        principalTable: "InstallationSpecialists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "InstallationVacations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InstallationSpecialistId = table.Column<int>(type: "int", nullable: false),
                    FirstDay = table.Column<DateOnly>(type: "date", nullable: false),
                    LastDay = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstallationVacations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InstallationVacations_InstallationSpecialists_InstallationSpecialistId",
                        column: x => x.InstallationSpecialistId,
                        principalTable: "InstallationSpecialists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "InstallationSettings",
                columns: new[] { "Id", "BreakMinutesBetweenCustomers", "HeadquartersAddress", "LaborMarkupFlatUsd", "LaborMarkupPercent" },
                values: new object[] { 1, 0, null, 0m, 0m });

            migrationBuilder.CreateIndex(
                name: "IX_InstallationAppointments_InstallationSpecialistId_Start",
                table: "InstallationAppointments",
                columns: new[] { "InstallationSpecialistId", "Start" });

            migrationBuilder.CreateIndex(
                name: "IX_InstallationBreaks_InstallationSpecialistId",
                table: "InstallationBreaks",
                column: "InstallationSpecialistId");

            migrationBuilder.CreateIndex(
                name: "IX_InstallationShifts_InstallationSpecialistId",
                table: "InstallationShifts",
                column: "InstallationSpecialistId");

            migrationBuilder.CreateIndex(
                name: "IX_InstallationVacations_InstallationSpecialistId",
                table: "InstallationVacations",
                column: "InstallationSpecialistId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InstallationAppointments");

            migrationBuilder.DropTable(
                name: "InstallationBreaks");

            migrationBuilder.DropTable(
                name: "InstallationSettings");

            migrationBuilder.DropTable(
                name: "InstallationShifts");

            migrationBuilder.DropTable(
                name: "InstallationVacations");

            migrationBuilder.DropTable(
                name: "InstallationSpecialists");

            migrationBuilder.DropColumn(
                name: "ProposedInstallationJson",
                table: "QuoteDocuments");
        }
    }
}
