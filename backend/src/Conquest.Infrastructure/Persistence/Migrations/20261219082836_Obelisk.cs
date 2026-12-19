using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Conquest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Obelisk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ObeliskBonusPercent",
                table: "Worlds",
                type: "integer",
                nullable: false,
                defaultValue: 25);

            migrationBuilder.AddColumn<int>(
                name: "ObeliskProtectionMinutes",
                table: "Worlds",
                type: "integer",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<int>(
                name: "ObeliskSpearmen",
                table: "Worlds",
                type: "integer",
                nullable: false,
                defaultValue: 200);

            migrationBuilder.AddColumn<int>(
                name: "ObeliskSwordsmen",
                table: "Worlds",
                type: "integer",
                nullable: false,
                defaultValue: 200);

            migrationBuilder.AddColumn<bool>(
                name: "IsObelisk",
                table: "Villages",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "ObeliskHolderId",
                table: "Villages",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ObeliskProtectedUntil",
                table: "Villages",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProductionBonusPercent",
                table: "Villages",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "Obelisk",
                table: "BattleReports",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.UpdateData(
                table: "Worlds",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "ObeliskBonusPercent", "ObeliskProtectionMinutes", "ObeliskSpearmen", "ObeliskSwordsmen" },
                values: new object[] { 25, 30, 200, 200 });

            migrationBuilder.CreateIndex(
                name: "IX_Villages_ObeliskHolderId",
                table: "Villages",
                column: "ObeliskHolderId");

            migrationBuilder.CreateIndex(
                name: "IX_Villages_WorldId",
                table: "Villages",
                column: "WorldId",
                unique: true,
                filter: "\"IsObelisk\"");

            migrationBuilder.AddForeignKey(
                name: "FK_Villages_AspNetUsers_ObeliskHolderId",
                table: "Villages",
                column: "ObeliskHolderId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Villages_AspNetUsers_ObeliskHolderId",
                table: "Villages");

            migrationBuilder.DropIndex(
                name: "IX_Villages_ObeliskHolderId",
                table: "Villages");

            migrationBuilder.DropIndex(
                name: "IX_Villages_WorldId",
                table: "Villages");

            migrationBuilder.DropColumn(
                name: "ObeliskBonusPercent",
                table: "Worlds");

            migrationBuilder.DropColumn(
                name: "ObeliskProtectionMinutes",
                table: "Worlds");

            migrationBuilder.DropColumn(
                name: "ObeliskSpearmen",
                table: "Worlds");

            migrationBuilder.DropColumn(
                name: "ObeliskSwordsmen",
                table: "Worlds");

            migrationBuilder.DropColumn(
                name: "IsObelisk",
                table: "Villages");

            migrationBuilder.DropColumn(
                name: "ObeliskHolderId",
                table: "Villages");

            migrationBuilder.DropColumn(
                name: "ObeliskProtectedUntil",
                table: "Villages");

            migrationBuilder.DropColumn(
                name: "ProductionBonusPercent",
                table: "Villages");

            migrationBuilder.DropColumn(
                name: "Obelisk",
                table: "BattleReports");
        }
    }
}
