using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Eintreffzeit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "Eingetroffen",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "SekundenVorOrt",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "float",
                nullable: false,
                defaultValue: 0.0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Eingetroffen",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "SekundenVorOrt",
                schema: "einsatz",
                table: "Teilnahmen");
        }
    }
}
