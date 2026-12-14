using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Conquest.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Market : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Merchants",
                table: "GameEvents",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TradeReports",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    SenderId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReceiverId = table.Column<Guid>(type: "uuid", nullable: true),
                    SenderVillage = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    SenderX = table.Column<int>(type: "integer", nullable: false),
                    SenderY = table.Column<int>(type: "integer", nullable: false),
                    ReceiverVillage = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ReceiverX = table.Column<int>(type: "integer", nullable: false),
                    ReceiverY = table.Column<int>(type: "integer", nullable: false),
                    Wood = table.Column<double>(type: "double precision", nullable: false),
                    Clay = table.Column<double>(type: "double precision", nullable: false),
                    Iron = table.Column<double>(type: "double precision", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TradeReports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TradeReports_AspNetUsers_ReceiverId",
                        column: x => x.ReceiverId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TradeReports_AspNetUsers_SenderId",
                        column: x => x.SenderId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TradeReports_ReceiverId_At",
                table: "TradeReports",
                columns: new[] { "ReceiverId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_TradeReports_SenderId_At",
                table: "TradeReports",
                columns: new[] { "SenderId", "At" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TradeReports");

            migrationBuilder.DropColumn(
                name: "Merchants",
                table: "GameEvents");
        }
    }
}
