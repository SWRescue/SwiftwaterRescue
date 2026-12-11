using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Identitaet.Infrastructure.Persistenz.Katalog.Migrationen
{
    /// <inheritdoc />
    public partial class ProfilUndStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeaktiviertAm",
                schema: "identitaet",
                table: "Mitgliedschaften",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Geschwindigkeit",
                schema: "identitaet",
                table: "Konten",
                type: "varchar(5)",
                unicode: false,
                maxLength: 5,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Profilbild",
                schema: "identitaet",
                table: "Konten",
                type: "varchar(max)",
                unicode: false,
                maxLength: 100000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sprache",
                schema: "identitaet",
                table: "Konten",
                type: "varchar(2)",
                unicode: false,
                maxLength: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DeaktiviertAm",
                schema: "identitaet",
                table: "Mitgliedschaften");

            migrationBuilder.DropColumn(
                name: "Geschwindigkeit",
                schema: "identitaet",
                table: "Konten");

            migrationBuilder.DropColumn(
                name: "Profilbild",
                schema: "identitaet",
                table: "Konten");

            migrationBuilder.DropColumn(
                name: "Sprache",
                schema: "identitaet",
                table: "Konten");
        }
    }
}
