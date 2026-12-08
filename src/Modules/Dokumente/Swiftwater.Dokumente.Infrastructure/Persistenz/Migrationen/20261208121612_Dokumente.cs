using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Dokumente.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Dokumente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "dokumente");

            migrationBuilder.CreateTable(
                name: "Ablageeinstellungen",
                schema: "dokumente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Werte = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ablageeinstellungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Dokumente",
                schema: "dokumente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrdnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Art = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Titel = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Beschreibung = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    UeberpruefenBis = table.Column<DateOnly>(type: "date", nullable: true),
                    Aktiv = table.Column<bool>(type: "bit", nullable: false),
                    Inhalt = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Url = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Offline = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Bestaetigung = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    BestaetigungsVersion = table.Column<int>(type: "int", nullable: false),
                    BestaetigungSeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Erstellt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Geaendert = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    GeaendertVon = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Einsatztypen = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Schlagwoerter = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Standorte = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Dokumente", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Fotodaten",
                schema: "dokumente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Bild = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    Vorschau = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fotodaten", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Fotoeinstellungen",
                schema: "dokumente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Werte = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fotoeinstellungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Fotos",
                schema: "dokumente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Aufnahme = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Empfangen = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Breite = table.Column<double>(type: "float", nullable: true),
                    Laenge = table.Column<double>(type: "float", nullable: true),
                    Genauigkeit = table.Column<double>(type: "float", nullable: true),
                    Richtung = table.Column<double>(type: "float", nullable: true),
                    Bemerkung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Groesse = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fotos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Freigaben",
                schema: "dokumente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DokumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Herunterladen = table.Column<bool>(type: "bit", nullable: false),
                    ProStunde = table.Column<int>(type: "int", nullable: false),
                    Abrufe = table.Column<int>(type: "int", nullable: false),
                    Fenster = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    FensterAbrufe = table.Column<int>(type: "int", nullable: false),
                    Erstellt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Von = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Zurueckgenommen = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Freigaben", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Inhalte",
                schema: "dokumente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Daten = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Inhalte", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Lesebestaetigungen",
                schema: "dokumente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DokumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Erinnert = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lesebestaetigungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Merkeintraege",
                schema: "dokumente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DokumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Art = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Merkeintraege", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Ordner",
                schema: "dokumente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ElternId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Reihenfolge = table.Column<int>(type: "int", nullable: false),
                    Lesen = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Redaktion = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Vorschlagen = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Teilbar = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ordner", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Texte",
                schema: "dokumente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DokumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Texte", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Versionen",
                schema: "dokumente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DokumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nummer = table.Column<int>(type: "int", nullable: false),
                    Dateiname = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Inhaltstyp = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Groesse = table.Column<long>(type: "bigint", nullable: false),
                    Wesentlich = table.Column<bool>(type: "bit", nullable: false),
                    Erstellt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Von = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Versionen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Vorschlaege",
                schema: "dokumente",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OrdnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DokumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Art = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Titel = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Text = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Dateiname = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Inhaltstyp = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Groesse = table.Column<long>(type: "bigint", nullable: true),
                    Stand = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Antwort = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    Erstellt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Bearbeitet = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    BearbeitetVon = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Vorschlaege", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Ablageeinstellungen_TenantId",
                schema: "dokumente",
                table: "Ablageeinstellungen",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Dokumente_TenantId",
                schema: "dokumente",
                table: "Dokumente",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Dokumente_TenantId_OrdnerId",
                schema: "dokumente",
                table: "Dokumente",
                columns: new[] { "TenantId", "OrdnerId" });

            migrationBuilder.CreateIndex(
                name: "IX_Fotodaten_TenantId",
                schema: "dokumente",
                table: "Fotodaten",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Fotoeinstellungen_TenantId",
                schema: "dokumente",
                table: "Fotoeinstellungen",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Fotos_TenantId",
                schema: "dokumente",
                table: "Fotos",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Fotos_TenantId_EinsatzId",
                schema: "dokumente",
                table: "Fotos",
                columns: new[] { "TenantId", "EinsatzId" });

            migrationBuilder.CreateIndex(
                name: "IX_Freigaben_TenantId",
                schema: "dokumente",
                table: "Freigaben",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Freigaben_TenantId_EinsatzId",
                schema: "dokumente",
                table: "Freigaben",
                columns: new[] { "TenantId", "EinsatzId" });

            migrationBuilder.CreateIndex(
                name: "IX_Freigaben_TokenHash",
                schema: "dokumente",
                table: "Freigaben",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Inhalte_TenantId",
                schema: "dokumente",
                table: "Inhalte",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Lesebestaetigungen_TenantId",
                schema: "dokumente",
                table: "Lesebestaetigungen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Lesebestaetigungen_TenantId_DokumentId_KontoId",
                schema: "dokumente",
                table: "Lesebestaetigungen",
                columns: new[] { "TenantId", "DokumentId", "KontoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Lesebestaetigungen_TenantId_KontoId",
                schema: "dokumente",
                table: "Lesebestaetigungen",
                columns: new[] { "TenantId", "KontoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Merkeintraege_TenantId",
                schema: "dokumente",
                table: "Merkeintraege",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Merkeintraege_TenantId_KontoId_Art_DokumentId",
                schema: "dokumente",
                table: "Merkeintraege",
                columns: new[] { "TenantId", "KontoId", "Art", "DokumentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Ordner_TenantId",
                schema: "dokumente",
                table: "Ordner",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Texte_TenantId",
                schema: "dokumente",
                table: "Texte",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Texte_TenantId_DokumentId",
                schema: "dokumente",
                table: "Texte",
                columns: new[] { "TenantId", "DokumentId" });

            migrationBuilder.CreateIndex(
                name: "IX_Versionen_TenantId",
                schema: "dokumente",
                table: "Versionen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Versionen_TenantId_DokumentId",
                schema: "dokumente",
                table: "Versionen",
                columns: new[] { "TenantId", "DokumentId" });

            migrationBuilder.CreateIndex(
                name: "IX_Vorschlaege_TenantId",
                schema: "dokumente",
                table: "Vorschlaege",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Vorschlaege_TenantId_KontoId",
                schema: "dokumente",
                table: "Vorschlaege",
                columns: new[] { "TenantId", "KontoId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Ablageeinstellungen",
                schema: "dokumente");

            migrationBuilder.DropTable(
                name: "Dokumente",
                schema: "dokumente");

            migrationBuilder.DropTable(
                name: "Fotodaten",
                schema: "dokumente");

            migrationBuilder.DropTable(
                name: "Fotoeinstellungen",
                schema: "dokumente");

            migrationBuilder.DropTable(
                name: "Fotos",
                schema: "dokumente");

            migrationBuilder.DropTable(
                name: "Freigaben",
                schema: "dokumente");

            migrationBuilder.DropTable(
                name: "Inhalte",
                schema: "dokumente");

            migrationBuilder.DropTable(
                name: "Lesebestaetigungen",
                schema: "dokumente");

            migrationBuilder.DropTable(
                name: "Merkeintraege",
                schema: "dokumente");

            migrationBuilder.DropTable(
                name: "Ordner",
                schema: "dokumente");

            migrationBuilder.DropTable(
                name: "Texte",
                schema: "dokumente");

            migrationBuilder.DropTable(
                name: "Versionen",
                schema: "dokumente");

            migrationBuilder.DropTable(
                name: "Vorschlaege",
                schema: "dokumente");
        }
    }
}
