using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Fahrten : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "FahrtBreite",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "FahrtLaenge",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FahrtSeit",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "FahrtZuletzt",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SuchgebietErreicht",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "datetimeoffset",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FahrtBreite",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "FahrtLaenge",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "FahrtSeit",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "FahrtZuletzt",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "SuchgebietErreicht",
                schema: "einsatz",
                table: "Teilnahmen");
        }
    }
}
