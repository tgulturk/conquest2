using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Conquest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TradeMinistry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Exchange",
                table: "GameEvents",
                type: "boolean",
                nullable: true,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ExchangeAmount",
                table: "GameEvents",
                type: "integer",
                nullable: true,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ExchangeKind",
                table: "GameEvents",
                type: "integer",
                nullable: true,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Exchange",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "ExchangeAmount",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "ExchangeKind",
                table: "GameEvents");
        }
    }
}
