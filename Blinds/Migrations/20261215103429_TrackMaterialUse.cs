using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Blinds.Migrations
{
    /// <inheritdoc />
    public partial class TrackMaterialUse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "EverUsed",
                table: "Materials",
                type: "bit",
                nullable: true);

            // Older quotes retained product groups, not material IDs. Never mark seed
            // rows unused just because they are no longer selected on a saved blind.
            migrationBuilder.Sql("EXEC(N'UPDATE m SET EverUsed = 1 FROM Materials m WHERE EXISTS (SELECT 1 FROM Blinds b WHERE b.MaterialId = m.Id)')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EverUsed",
                table: "Materials");
        }
    }
}
