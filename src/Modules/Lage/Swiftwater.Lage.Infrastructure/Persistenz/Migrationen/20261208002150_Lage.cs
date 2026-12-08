using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Lage.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Lage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "lage");

            migrationBuilder.CreateTable(
                name: "Absuche",
                schema: "lage",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Art = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Schluessel = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Breite = table.Column<double>(type: "float", nullable: true),
                    Laenge = table.Column<double>(type: "float", nullable: true),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Abgesucht = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Absuche", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Eigenschaften",
                schema: "lage",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Symbol = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                    Farbe = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: true),
                    Wirkung = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Aktiv = table.Column<bool>(type: "bit", nullable: false),
                    Sortierung = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Eigenschaften", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Einstellungen",
                schema: "lage",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StandardKarte = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Koordinatensystem = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    StandortNaeheKm = table.Column<double>(type: "float", nullable: false),
                    OhneSymbol = table.Column<bool>(type: "bit", nullable: false),
                    NavigationStandard = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    AbsucheSichtweite = table.Column<int>(type: "int", nullable: false),
                    AbsucheVerblassen = table.Column<int>(type: "int", nullable: false),
                    Karten = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    KartenJeTyp = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    KartenReihenfolge = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NavigationAus = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Objektarten = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SymboleAus = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Symbolsaetze = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Vergleichsgeschwindigkeiten = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Einstellungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Kategorien",
                schema: "lage",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Eingeblendet = table.Column<bool>(type: "bit", nullable: false),
                    Sortierung = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kategorien", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Lagen",
                schema: "lage",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlsBreite = table.Column<double>(type: "float", nullable: true),
                    PlsLaenge = table.Column<double>(type: "float", nullable: true),
                    PlsZeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Fliessgeschwindigkeit = table.Column<double>(type: "float", nullable: true),
                    FliessQuelle = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    SperrenAn = table.Column<bool>(type: "bit", nullable: false),
                    Rettlinge = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SperrenAus = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lagen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Markierungen",
                schema: "lage",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Form = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Farbe = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    Symbol = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    ErstelltVon = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Erstellt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Entfernt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Punkte = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Markierungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Standorte",
                schema: "lage",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Beschreibung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Kuerzel = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: true),
                    Farbe = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: true),
                    Form = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Breite = table.Column<double>(type: "float", nullable: false),
                    Laenge = table.Column<double>(type: "float", nullable: false),
                    Aktiv = table.Column<bool>(type: "bit", nullable: false),
                    KategorieId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Sortierung = table.Column<int>(type: "int", nullable: true),
                    QuelleUebernommen = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    QuelleGeprueft = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    QuelleStatus = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Abweichungen = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Eigenschaften = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Navigation = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Punkte = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Quelle = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    QuelleNeu = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Standorte", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Absuche_EinsatzId_Art_Schluessel",
                schema: "lage",
                table: "Absuche",
                columns: new[] { "EinsatzId", "Art", "Schluessel" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Absuche_EinsatzId_Zeit",
                schema: "lage",
                table: "Absuche",
                columns: new[] { "EinsatzId", "Zeit" });

            migrationBuilder.CreateIndex(
                name: "IX_Absuche_KontoId",
                schema: "lage",
                table: "Absuche",
                column: "KontoId");

            migrationBuilder.CreateIndex(
                name: "IX_Absuche_TenantId",
                schema: "lage",
                table: "Absuche",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Eigenschaften_TenantId",
                schema: "lage",
                table: "Eigenschaften",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Einstellungen_TenantId",
                schema: "lage",
                table: "Einstellungen",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Kategorien_TenantId",
                schema: "lage",
                table: "Kategorien",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Lagen_TenantId",
                schema: "lage",
                table: "Lagen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Markierungen_EinsatzId",
                schema: "lage",
                table: "Markierungen",
                column: "EinsatzId");

            migrationBuilder.CreateIndex(
                name: "IX_Markierungen_ErstelltVon",
                schema: "lage",
                table: "Markierungen",
                column: "ErstelltVon");

            migrationBuilder.CreateIndex(
                name: "IX_Markierungen_TenantId",
                schema: "lage",
                table: "Markierungen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Standorte_QuelleStatus_QuelleGeprueft",
                schema: "lage",
                table: "Standorte",
                columns: new[] { "QuelleStatus", "QuelleGeprueft" });

            migrationBuilder.CreateIndex(
                name: "IX_Standorte_TenantId",
                schema: "lage",
                table: "Standorte",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Absuche",
                schema: "lage");

            migrationBuilder.DropTable(
                name: "Eigenschaften",
                schema: "lage");

            migrationBuilder.DropTable(
                name: "Einstellungen",
                schema: "lage");

            migrationBuilder.DropTable(
                name: "Kategorien",
                schema: "lage");

            migrationBuilder.DropTable(
                name: "Lagen",
                schema: "lage");

            migrationBuilder.DropTable(
                name: "Markierungen",
                schema: "lage");

            migrationBuilder.DropTable(
                name: "Standorte",
                schema: "lage");
        }
    }
}
