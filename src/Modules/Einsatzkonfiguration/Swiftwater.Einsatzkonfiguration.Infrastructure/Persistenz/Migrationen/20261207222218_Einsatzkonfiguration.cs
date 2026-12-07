using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Einsatzkonfiguration.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Einsatzkonfiguration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "einsatzkonfiguration");

            migrationBuilder.CreateTable(
                name: "Einrueckoptionen",
                schema: "einsatzkonfiguration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Kategorie = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    StandortTeilen = table.Column<bool>(type: "bit", nullable: false),
                    Leitungsrechte = table.Column<bool>(type: "bit", nullable: false),
                    Zaehlt = table.Column<bool>(type: "bit", nullable: false),
                    Aktiv = table.Column<bool>(type: "bit", nullable: false),
                    Reihenfolge = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Einrueckoptionen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Einsatztypen",
                schema: "einsatzkonfiguration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Farbe = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    Kategorie = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Alarmstufe = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    StufeNachrichten = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    StufeEnde = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    UebungsmodusKritisch = table.Column<bool>(type: "bit", nullable: false),
                    Aufzeichnung = table.Column<bool>(type: "bit", nullable: false),
                    Helikopter = table.Column<bool>(type: "bit", nullable: false),
                    Einzelpersonen = table.Column<bool>(type: "bit", nullable: false),
                    FuerAlleSichtbar = table.Column<bool>(type: "bit", nullable: false),
                    Planungen = table.Column<bool>(type: "bit", nullable: false),
                    Bezug = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Ton = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    FunktionenAus = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    GruppenAus = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    GruppenVorauswahl = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Startrollen = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Reihenfolge = table.Column<int>(type: "int", nullable: false),
                    Aktiv = table.Column<bool>(type: "bit", nullable: false),
                    Geloescht = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Einsatztypen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Einstellungen",
                schema: "einsatzkonfiguration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StandardTon = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    NachrichtenOhneRolle = table.Column<bool>(type: "bit", nullable: false),
                    AlleNachrichtenLesen = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Einstellungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Spezialrollen",
                schema: "einsatzkonfiguration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Farbe = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    Kategorie = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Leitung = table.Column<bool>(type: "bit", nullable: false),
                    Posten = table.Column<bool>(type: "bit", nullable: false),
                    NachrichtenSenden = table.Column<bool>(type: "bit", nullable: false),
                    FunkSenden = table.Column<bool>(type: "bit", nullable: false),
                    Aktiv = table.Column<bool>(type: "bit", nullable: false),
                    Reihenfolge = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Spezialrollen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VorlagenExterne",
                schema: "einsatzkonfiguration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Beschreibung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SpezialrolleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Kuerzel = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true),
                    Farbe = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: true),
                    Breite = table.Column<double>(type: "float", nullable: true),
                    Laenge = table.Column<double>(type: "float", nullable: true),
                    Aktiv = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VorlagenExterne", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VorlagenExterne_Spezialrollen_SpezialrolleId",
                        column: x => x.SpezialrolleId,
                        principalSchema: "einsatzkonfiguration",
                        principalTable: "Spezialrollen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Einrueckoptionen_TenantId",
                schema: "einsatzkonfiguration",
                table: "Einrueckoptionen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Einrueckoptionen_TenantId_Code",
                schema: "einsatzkonfiguration",
                table: "Einrueckoptionen",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Einsatztypen_TenantId",
                schema: "einsatzkonfiguration",
                table: "Einsatztypen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Einstellungen_TenantId",
                schema: "einsatzkonfiguration",
                table: "Einstellungen",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Spezialrollen_TenantId",
                schema: "einsatzkonfiguration",
                table: "Spezialrollen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_VorlagenExterne_SpezialrolleId",
                schema: "einsatzkonfiguration",
                table: "VorlagenExterne",
                column: "SpezialrolleId");

            migrationBuilder.CreateIndex(
                name: "IX_VorlagenExterne_TenantId",
                schema: "einsatzkonfiguration",
                table: "VorlagenExterne",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Einrueckoptionen",
                schema: "einsatzkonfiguration");

            migrationBuilder.DropTable(
                name: "Einsatztypen",
                schema: "einsatzkonfiguration");

            migrationBuilder.DropTable(
                name: "Einstellungen",
                schema: "einsatzkonfiguration");

            migrationBuilder.DropTable(
                name: "VorlagenExterne",
                schema: "einsatzkonfiguration");

            migrationBuilder.DropTable(
                name: "Spezialrollen",
                schema: "einsatzkonfiguration");
        }
    }
}
