using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Conquest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorldMapSize100 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Worlds",
                keyColumn: "Id",
                keyValue: 1,
                column: "MapSize",
                value: 100);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Worlds",
                keyColumn: "Id",
                keyValue: 1,
                column: "MapSize",
                value: 50);
        }
    }
}
