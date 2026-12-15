using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Blinds.Migrations
{
    /// <inheritdoc />
    public partial class AdminBookingDeletion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "BookingDeletedAt",
                table: "QuoteDocuments",
                type: "datetimeoffset",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BookingDeletedAt",
                table: "QuoteDocuments");
        }
    }
}
