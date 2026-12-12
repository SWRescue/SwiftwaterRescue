using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Mittel.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Fahrzeuge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Fahrzeugarten",
                schema: "mittel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Symbol = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    Reihenfolge = table.Column<int>(type: "int", nullable: false),
                    Aktiv = table.Column<bool>(type: "bit", nullable: false),
                    NimmtPersonen = table.Column<bool>(type: "bit", nullable: false),
                    Wasserfahrzeug = table.Column<bool>(type: "bit", nullable: false),
                    GesamtMax = table.Column<int>(type: "int", nullable: true),
                    Aufnahmen = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fahrzeugarten", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Fahrzeuge",
                schema: "mittel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Beschreibung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ArtId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kuerzel = table.Column<string>(type: "nvarchar(6)", maxLength: 6, nullable: true),
                    Farbe = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    Uuid = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: true),
                    Major = table.Column<int>(type: "int", nullable: true),
                    Minor = table.Column<int>(type: "int", nullable: true),
                    Mac = table.Column<string>(type: "nvarchar(17)", maxLength: 17, nullable: true),
                    Reihenfolge = table.Column<int>(type: "int", nullable: false),
                    GesamtMax = table.Column<int>(type: "int", nullable: true),
                    Geloescht = table.Column<bool>(type: "bit", nullable: false),
                    Breite = table.Column<double>(type: "float", nullable: true),
                    Laenge = table.Column<double>(type: "float", nullable: true),
                    GenauigkeitM = table.Column<double>(type: "float", nullable: true),
                    Gesehen = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Rssi = table.Column<int>(type: "int", nullable: true),
                    BatterieProzent = table.Column<int>(type: "int", nullable: true),
                    BatterieZeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    TraegerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VonHand = table.Column<bool>(type: "bit", nullable: false),
                    NichtEinsatzbereit = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fahrzeuge", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Fahrzeugeinstellungen",
                schema: "mittel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StandardUuid = table.Column<string>(type: "nvarchar(36)", maxLength: 36, nullable: false),
                    SichtEinsatz = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    SichtOhneEinsatz = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    Oeffentlich = table.Column<bool>(type: "bit", nullable: false),
                    BlassMin = table.Column<int>(type: "int", nullable: false),
                    AbstandEinsatzS = table.Column<int>(type: "int", nullable: false),
                    AusserhalbErlaubt = table.Column<bool>(type: "bit", nullable: false),
                    AbstandAusserhalbMin = table.Column<int>(type: "int", nullable: false),
                    Automatik = table.Column<bool>(type: "bit", nullable: false),
                    PersonenImFahrzeug = table.Column<bool>(type: "bit", nullable: false),
                    InsassenRssi = table.Column<int>(type: "int", nullable: false),
                    WeitereUuids = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fahrzeugeinstellungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Fahrzeugsichtungen",
                schema: "mittel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FahrzeugId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Breite = table.Column<double>(type: "float", nullable: false),
                    Laenge = table.Column<double>(type: "float", nullable: false),
                    Rssi = table.Column<int>(type: "int", nullable: true),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fahrzeugsichtungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Insassen",
                schema: "mittel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FahrzeugId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Seit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Insassen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Maengel",
                schema: "mittel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FahrzeugId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Einsatzrelevant = table.Column<bool>(type: "bit", nullable: false),
                    Erfasst = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ErfasstVon = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Behoben = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    BehobenVon = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Bemerkung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Maengel", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Fahrzeugarten_TenantId",
                schema: "mittel",
                table: "Fahrzeugarten",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Fahrzeuge_TenantId",
                schema: "mittel",
                table: "Fahrzeuge",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Fahrzeugeinstellungen_TenantId",
                schema: "mittel",
                table: "Fahrzeugeinstellungen",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Fahrzeugsichtungen_TenantId",
                schema: "mittel",
                table: "Fahrzeugsichtungen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Fahrzeugsichtungen_TenantId_EinsatzId_FahrzeugId_Zeit",
                schema: "mittel",
                table: "Fahrzeugsichtungen",
                columns: new[] { "TenantId", "EinsatzId", "FahrzeugId", "Zeit" });

            migrationBuilder.CreateIndex(
                name: "IX_Insassen_TenantId",
                schema: "mittel",
                table: "Insassen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Insassen_TenantId_EinsatzId_KontoId",
                schema: "mittel",
                table: "Insassen",
                columns: new[] { "TenantId", "EinsatzId", "KontoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Maengel_TenantId",
                schema: "mittel",
                table: "Maengel",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Maengel_TenantId_FahrzeugId",
                schema: "mittel",
                table: "Maengel",
                columns: new[] { "TenantId", "FahrzeugId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Fahrzeugarten",
                schema: "mittel");

            migrationBuilder.DropTable(
                name: "Fahrzeuge",
                schema: "mittel");

            migrationBuilder.DropTable(
                name: "Fahrzeugeinstellungen",
                schema: "mittel");

            migrationBuilder.DropTable(
                name: "Fahrzeugsichtungen",
                schema: "mittel");

            migrationBuilder.DropTable(
                name: "Insassen",
                schema: "mittel");

            migrationBuilder.DropTable(
                name: "Maengel",
                schema: "mittel");
        }
    }
}
