using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Conquest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SettlerUnit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int[]>(
                name: "Units",
                table: "Villages",
                type: "integer[]",
                nullable: false,
                defaultValueSql: "'{0,0,0,0,0,0,0,0,0,0}'",
                oldClrType: typeof(int[]),
                oldType: "integer[]",
                oldDefaultValueSql: "'{0,0,0,0,0,0,0,0,0}'");

            migrationBuilder.AddColumn<bool>(
                name: "HasFounded",
                table: "Villages",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsCapital",
                table: "Villages",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Founding",
                table: "GameEvents",
                type: "boolean",
                nullable: true,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "TargetX",
                table: "GameEvents",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TargetY",
                table: "GameEvents",
                type: "integer",
                nullable: true);

            // Armies were counted for nine units; the settler makes ten. What exists keeps its counts and
            // has none of the new one.
            foreach (var (table, column) in ArmyColumns)
            {
                migrationBuilder.Sql($"""UPDATE "{table}" SET "{column}" = "{column}" || ARRAY[0] WHERE cardinality("{column}") = 9;""");
            }

            // The capital is the first village each player has: nobody could tell it apart before, so the
            // oldest one of each stands for it.
            migrationBuilder.Sql("""
                UPDATE "Villages" SET "IsCapital" = TRUE
                WHERE "Id" IN (
                    SELECT DISTINCT ON ("OwnerId") "Id" FROM "Villages"
                    WHERE "OwnerId" IS NOT NULL
                    ORDER BY "OwnerId", "CreatedAt", "Id");
                """);
        }

        private static readonly (string Table, string Column)[] ArmyColumns =
        [
            ("Villages", "Units"),
            ("GameEvents", "Units"),
            ("Stationed", "Units"),
            ("BattleReports", "AttackerUnits"),
            ("BattleReports", "AttackerLosses"),
            ("BattleReports", "DefenderUnits"),
            ("BattleReports", "DefenderLosses"),
            ("BattleReports", "SeenOutsideUnits"),
        ];

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Settlers, and any founding march, are lost on the way back.
            migrationBuilder.Sql("""
                DELETE FROM "GameEvents"
                WHERE "Founding" = TRUE OR ("Type" IN ('Training', 'Research') AND "UnitId" = 10);
                """);
            foreach (var (table, column) in ArmyColumns)
            {
                migrationBuilder.Sql($"""UPDATE "{table}" SET "{column}" = "{column}"[1:9] WHERE cardinality("{column}") = 10;""");
            }

            migrationBuilder.DropColumn(
                name: "HasFounded",
                table: "Villages");

            migrationBuilder.DropColumn(
                name: "IsCapital",
                table: "Villages");

            migrationBuilder.DropColumn(
                name: "Founding",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "TargetX",
                table: "GameEvents");

            migrationBuilder.DropColumn(
                name: "TargetY",
                table: "GameEvents");

            migrationBuilder.AlterColumn<int[]>(
                name: "Units",
                table: "Villages",
                type: "integer[]",
                nullable: false,
                defaultValueSql: "'{0,0,0,0,0,0,0,0,0}'",
                oldClrType: typeof(int[]),
                oldType: "integer[]",
                oldDefaultValueSql: "'{0,0,0,0,0,0,0,0,0,0}'");
        }
    }
}
