using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Conquest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TradeOffers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Bound",
                table: "GameEvents",
                type: "boolean",
                nullable: true,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "TradeOffers",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    VillageId = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Give = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    GiveAmount = table.Column<int>(type: "integer", nullable: false),
                    Want = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    WantAmount = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TradeOffers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TradeOffers_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TradeOffers_Villages_VillageId",
                        column: x => x.VillageId,
                        principalTable: "Villages",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // New tables come with row level security off; on Supabase every public table has it on.
            migrationBuilder.Sql("""ALTER TABLE "TradeOffers" ENABLE ROW LEVEL SECURITY;""");

            migrationBuilder.CreateIndex(
                name: "IX_TradeOffers_OwnerId",
                table: "TradeOffers",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_TradeOffers_VillageId",
                table: "TradeOffers",
                column: "VillageId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TradeOffers");

            migrationBuilder.DropColumn(
                name: "Bound",
                table: "GameEvents");
        }
    }
}
