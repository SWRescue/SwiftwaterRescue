using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Aufzeichnung : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Aufgezeichnet",
                schema: "einsatz",
                table: "Einsaetze",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Aufzeichnung",
                schema: "einsatz",
                table: "Einsaetze",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Aus");

            migrationBuilder.CreateTable(
                name: "Aufzeichnungsabschnitte",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Von = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Bis = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Aufzeichnungsabschnitte", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Aufzeichnungsabschnitte_Einsaetze_EinsatzId",
                        column: x => x.EinsatzId,
                        principalSchema: "einsatz",
                        principalTable: "Einsaetze",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Spurpunkte",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Art = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Bezug = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Breite = table.Column<double>(type: "float", nullable: false),
                    Laenge = table.Column<double>(type: "float", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Spurpunkte", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Spurpunkte_Einsaetze_EinsatzId",
                        column: x => x.EinsatzId,
                        principalSchema: "einsatz",
                        principalTable: "Einsaetze",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Aufzeichnungsabschnitte_EinsatzId_Von",
                schema: "einsatz",
                table: "Aufzeichnungsabschnitte",
                columns: new[] { "EinsatzId", "Von" });

            migrationBuilder.CreateIndex(
                name: "IX_Aufzeichnungsabschnitte_TenantId",
                schema: "einsatz",
                table: "Aufzeichnungsabschnitte",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Spurpunkte_EinsatzId_Bezug_Zeit",
                schema: "einsatz",
                table: "Spurpunkte",
                columns: new[] { "EinsatzId", "Bezug", "Zeit" });

            migrationBuilder.CreateIndex(
                name: "IX_Spurpunkte_TenantId",
                schema: "einsatz",
                table: "Spurpunkte",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Aufzeichnungsabschnitte",
                schema: "einsatz");

            migrationBuilder.DropTable(
                name: "Spurpunkte",
                schema: "einsatz");

            migrationBuilder.DropColumn(
                name: "Aufgezeichnet",
                schema: "einsatz",
                table: "Einsaetze");

            migrationBuilder.DropColumn(
                name: "Aufzeichnung",
                schema: "einsatz",
                table: "Einsaetze");
        }
    }
}
