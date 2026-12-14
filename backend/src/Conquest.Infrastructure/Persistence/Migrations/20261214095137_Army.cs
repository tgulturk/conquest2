using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Conquest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Army : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int[]>(
                name: "Units",
                table: "Villages",
                type: "integer[]",
                nullable: false,
                defaultValueSql: "'{0,0,0,0,0,0,0}'");

            migrationBuilder.AddColumn<double>(
                name: "ArmyMovement_Clay",
                table: "GameEvents",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ArmyMovement_Iron",
                table: "GameEvents",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ArmyMovement_Wood",
                table: "GameEvents",
                type: "double precision",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Remaining",
                table: "GameEvents",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Returning",
                table: "GameEvents",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SentAt",
                table: "GameEvents",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TargetVillageId",
                table: "GameEvents",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TrainingOrder_BuildingId",
                table: "GameEvents",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TravelSeconds",
                table: "GameEvents",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UnitId",
                table: "GameEvents",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UnitSeconds",
                table: "GameEvents",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int[]>(
                name: "Units",
                table: "GameEvents",
                type: "integer[]",
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "GameEvents",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateTable(
                name: "BattleReports",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AttackerId = table.Column<Guid>(type: "uuid", nullable: true),
                    DefenderId = table.Column<Guid>(type: "uuid", nullable: true),
                    AttackerVillage = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    AttackerX = table.Column<int>(type: "integer", nullable: false),
                    AttackerY = table.Column<int>(type: "integer", nullable: false),
                    DefenderVillage = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    DefenderX = table.Column<int>(type: "integer", nullable: false),
                    DefenderY = table.Column<int>(type: "integer", nullable: false),
                    Luck = table.Column<int>(type: "integer", nullable: false),
                    AttackerWon = table.Column<bool>(type: "boolean", nullable: false),
                    DefenderInformed = table.Column<bool>(type: "boolean", nullable: false),
                    AttackerUnits = table.Column<int[]>(type: "integer[]", nullable: false),
                    AttackerLosses = table.Column<int[]>(type: "integer[]", nullable: false),
                    DefenderUnits = table.Column<int[]>(type: "integer[]", nullable: false),
                    DefenderLosses = table.Column<int[]>(type: "integer[]", nullable: false),
                    Wood = table.Column<double>(type: "double precision", nullable: false),
                    Clay = table.Column<double>(type: "double precision", nullable: false),
                    Iron = table.Column<double>(type: "double precision", nullable: false),
                    SeenWood = table.Column<double>(type: "double precision", nullable: true),
                    SeenClay = table.Column<double>(type: "double precision", nullable: true),
                    SeenIron = table.Column<double>(type: "double precision", nullable: true),
                    SeenBuildings = table.Column<int[]>(type: "integer[]", nullable: true),
                    SeenOutsideUnits = table.Column<int[]>(type: "integer[]", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BattleReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BattleReports_AspNetUsers_AttackerId",
                        column: x => x.AttackerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_BattleReports_AspNetUsers_DefenderId",
                        column: x => x.DefenderId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GameEvents_TargetVillageId",
                table: "GameEvents",
                column: "TargetVillageId");

            migrationBuilder.CreateIndex(
                name: "IX_BattleReports_AttackerId_At",
                table: "BattleReports",
                columns: new[] { "AttackerId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_BattleReports_DefenderId_At",
                table: "BattleReports",
                columns: new[] { "DefenderId", "At" });

            migrationBuilder.AddForeignKey(
                name: "FK_GameEvents_Villages_TargetVillageId",
                table: "GameEvents",
                column: "TargetVillageId",
                principalTable: "Villages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GameEvents_Villages_TargetVillageId",
                table: "GameEvents");

            migrationBuilder.DropTable(
                name: "BattleReports");

            migrationBuilder.DropIndex(
                name: "IX_GameEvents_TargetVillageId",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "Units",
                table: "Villages");

            migrationBuilder.DropColumn(
                name: "ArmyMovement_Clay",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "ArmyMovement_Iron",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "ArmyMovement_Wood",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "Remaining",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "Returning",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "SentAt",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "TargetVillageId",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "TrainingOrder_BuildingId",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "TravelSeconds",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "UnitId",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "UnitSeconds",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "Units",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "GameEvents");
        }
    }
}
