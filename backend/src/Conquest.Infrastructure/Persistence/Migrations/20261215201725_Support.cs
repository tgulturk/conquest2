using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Conquest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Support : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Support",
                table: "GameEvents",
                type: "boolean",
                nullable: true,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "Stationed",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    HomeVillageId = table.Column<Guid>(type: "uuid", nullable: false),
                    HostVillageId = table.Column<Guid>(type: "uuid", nullable: false),
                    Units = table.Column<int[]>(type: "integer[]", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Stationed", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Stationed_Villages_HomeVillageId",
                        column: x => x.HomeVillageId,
                        principalTable: "Villages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Stationed_Villages_HostVillageId",
                        column: x => x.HostVillageId,
                        principalTable: "Villages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Stationed_HomeVillageId_HostVillageId",
                table: "Stationed",
                columns: new[] { "HomeVillageId", "HostVillageId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Stationed_HostVillageId",
                table: "Stationed",
                column: "HostVillageId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Stationed");

            migrationBuilder.DropColumn(
                name: "Support",
                table: "GameEvents");
        }
    }
}
