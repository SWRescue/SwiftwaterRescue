using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Umwelt.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Fliessgeschwindigkeit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AbflussProzent",
                schema: "umwelt",
                table: "Einstellungen",
                type: "int",
                nullable: false,
                defaultValue: 25);

            migrationBuilder.AddColumn<int>(
                name: "AbweichungProzent",
                schema: "umwelt",
                table: "Einstellungen",
                type: "int",
                nullable: false,
                defaultValue: 20);

            migrationBuilder.AddColumn<double>(
                name: "DriftHoch",
                schema: "umwelt",
                table: "Einstellungen",
                type: "float",
                nullable: false,
                defaultValue: 1.0);

            migrationBuilder.AddColumn<double>(
                name: "DriftTief",
                schema: "umwelt",
                table: "Einstellungen",
                type: "float",
                nullable: false,
                defaultValue: 0.8);

            migrationBuilder.AddColumn<bool>(
                name: "FliessAlle",
                schema: "umwelt",
                table: "Einstellungen",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "HorizontH",
                schema: "umwelt",
                table: "Einstellungen",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<int>(
                name: "MargeProzent",
                schema: "umwelt",
                table: "Einstellungen",
                type: "int",
                nullable: false,
                defaultValue: 20);

            migrationBuilder.AddColumn<double>(
                name: "MindestKmh",
                schema: "umwelt",
                table: "Einstellungen",
                type: "float",
                nullable: false,
                defaultValue: 1.0);

            migrationBuilder.AddColumn<bool>(
                name: "NeueVorhersage",
                schema: "umwelt",
                table: "Einstellungen",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "VorhersageGefahrenstufe",
                schema: "umwelt",
                table: "Einstellungen",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "Fliessueberwachungen",
                schema: "umwelt",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Geprueft = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Zustand = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fliessueberwachungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Kennlinien",
                schema: "umwelt",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StationId = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Gewaesser = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Daten = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Manuell = table.Column<bool>(type: "bit", nullable: false),
                    Aktualisiert = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kennlinien", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Fliessueberwachungen_EinsatzId",
                schema: "umwelt",
                table: "Fliessueberwachungen",
                column: "EinsatzId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Fliessueberwachungen_TenantId",
                schema: "umwelt",
                table: "Fliessueberwachungen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Kennlinien_TenantId",
                schema: "umwelt",
                table: "Kennlinien",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Kennlinien_TenantId_StationId",
                schema: "umwelt",
                table: "Kennlinien",
                columns: new[] { "TenantId", "StationId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Fliessueberwachungen",
                schema: "umwelt");

            migrationBuilder.DropTable(
                name: "Kennlinien",
                schema: "umwelt");

            migrationBuilder.DropColumn(
                name: "AbflussProzent",
                schema: "umwelt",
                table: "Einstellungen");

            migrationBuilder.DropColumn(
                name: "AbweichungProzent",
                schema: "umwelt",
                table: "Einstellungen");

            migrationBuilder.DropColumn(
                name: "DriftHoch",
                schema: "umwelt",
                table: "Einstellungen");

            migrationBuilder.DropColumn(
                name: "DriftTief",
                schema: "umwelt",
                table: "Einstellungen");

            migrationBuilder.DropColumn(
                name: "FliessAlle",
                schema: "umwelt",
                table: "Einstellungen");

            migrationBuilder.DropColumn(
                name: "HorizontH",
                schema: "umwelt",
                table: "Einstellungen");

            migrationBuilder.DropColumn(
                name: "MargeProzent",
                schema: "umwelt",
                table: "Einstellungen");

            migrationBuilder.DropColumn(
                name: "MindestKmh",
                schema: "umwelt",
                table: "Einstellungen");

            migrationBuilder.DropColumn(
                name: "NeueVorhersage",
                schema: "umwelt",
                table: "Einstellungen");

            migrationBuilder.DropColumn(
                name: "VorhersageGefahrenstufe",
                schema: "umwelt",
                table: "Einstellungen");
        }
    }
}
