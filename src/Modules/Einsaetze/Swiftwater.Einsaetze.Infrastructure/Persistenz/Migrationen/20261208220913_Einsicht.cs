using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Einsicht : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ErstAngenommen",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Sekunden",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.CreateTable(
                name: "Einsichtseinstellungen",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Art = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Knoepfe = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Einsichtseinstellungen", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Einsichtseinstellungen_TenantId",
                schema: "einsatz",
                table: "Einsichtseinstellungen",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Einsichtseinstellungen",
                schema: "einsatz");

            migrationBuilder.DropColumn(
                name: "ErstAngenommen",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "Sekunden",
                schema: "einsatz",
                table: "Teilnahmen");
        }
    }
}
