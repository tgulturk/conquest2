using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Conquest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Siege : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int[]>(
                name: "Units",
                table: "Villages",
                type: "integer[]",
                nullable: false,
                defaultValueSql: "'{0,0,0,0,0,0,0,0,0}'",
                oldClrType: typeof(int[]),
                oldType: "integer[]",
                oldDefaultValueSql: "'{0,0,0,0,0,0,0}'");

            migrationBuilder.AddColumn<int>(
                name: "TargetBuildingId",
                table: "GameEvents",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TargetAfter",
                table: "BattleReports",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TargetBefore",
                table: "BattleReports",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TargetBuildingId",
                table: "BattleReports",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WallAfter",
                table: "BattleReports",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WallBefore",
                table: "BattleReports",
                type: "integer",
                nullable: true);

            // Armies were counted for seven units; the ram and the catapult make nine. What exists
            // keeps its counts and has none of the new two, and every village gets its workshop row.
            foreach (var (table, column) in ArmyColumns)
            {
                migrationBuilder.Sql($"""UPDATE "{table}" SET "{column}" = "{column}" || ARRAY[0,0] WHERE cardinality("{column}") = 7;""");
            }

            migrationBuilder.Sql("""
                INSERT INTO "VillageBuilding" ("VillageId", "BuildingId", "Level")
                SELECT "Id", 14, 0 FROM "Villages"
                ON CONFLICT DO NOTHING;
                """);
        }

        private static readonly (string Table, string Column)[] ArmyColumns =
        [
            ("Villages", "Units"),
            ("GameEvents", "Units"),
            ("BattleReports", "AttackerUnits"),
            ("BattleReports", "AttackerLosses"),
            ("BattleReports", "DefenderUnits"),
            ("BattleReports", "DefenderLosses"),
            ("BattleReports", "SeenOutsideUnits"),
        ];

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Rams and catapults, and any workshop, are lost on the way back.
            migrationBuilder.Sql("""DELETE FROM "VillageBuilding" WHERE "BuildingId" = 14;""");
            foreach (var (table, column) in ArmyColumns)
            {
                migrationBuilder.Sql($"""UPDATE "{table}" SET "{column}" = "{column}"[1:7] WHERE cardinality("{column}") = 9;""");
            }

            migrationBuilder.DropColumn(
                name: "TargetBuildingId",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "TargetAfter",
                table: "BattleReports");

            migrationBuilder.DropColumn(
                name: "TargetBefore",
                table: "BattleReports");

            migrationBuilder.DropColumn(
                name: "TargetBuildingId",
                table: "BattleReports");

            migrationBuilder.DropColumn(
                name: "WallAfter",
                table: "BattleReports");

            migrationBuilder.DropColumn(
                name: "WallBefore",
                table: "BattleReports");

            migrationBuilder.AlterColumn<int[]>(
                name: "Units",
                table: "Villages",
                type: "integer[]",
                nullable: false,
                defaultValueSql: "'{0,0,0,0,0,0,0}'",
                oldClrType: typeof(int[]),
                oldType: "integer[]",
                oldDefaultValueSql: "'{0,0,0,0,0,0,0,0,0}'");
        }
    }
}
