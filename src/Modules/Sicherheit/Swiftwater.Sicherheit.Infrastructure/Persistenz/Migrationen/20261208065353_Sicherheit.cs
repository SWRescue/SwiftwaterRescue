using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Sicherheit.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Sicherheit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "sicherheit");

            migrationBuilder.CreateTable(
                name: "Einsaetze",
                schema: "sicherheit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GradManuell = table.Column<double>(type: "float", nullable: true),
                    GradManuellZeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    GradGemessen = table.Column<double>(type: "float", nullable: true),
                    Station = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Messzeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Abgerufen = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Versucht = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Geprueft = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Einsaetze", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Einstellungen",
                schema: "sicherheit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Notruf = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Wasserzeit = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Totmann = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Einstellungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Kaelteschutz",
                schema: "sicherheit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Vorgabe = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    Zuletzt = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kaelteschutz", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Notrufe",
                schema: "sicherheit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Ausgeloest = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Breite = table.Column<double>(type: "float", nullable: true),
                    Laenge = table.Column<double>(type: "float", nullable: true),
                    Automatisch = table.Column<bool>(type: "bit", nullable: false),
                    QuittiertVon = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Quittiert = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Beendet = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    BeendetVon = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notrufe", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Totmann",
                schema: "sicherheit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Art = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Beginn = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Breite = table.Column<double>(type: "float", nullable: true),
                    Laenge = table.Column<double>(type: "float", nullable: true),
                    StandortZeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Eskaliert = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    NotrufId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Ende = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    BeendetVon = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Grund = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Totmann", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Wasserzeiten",
                schema: "sicherheit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Start = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Ende = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Kaelteschutz = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Automatisch = table.Column<bool>(type: "bit", nullable: false),
                    GestartetVon = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BeendetVon = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Grad = table.Column<double>(type: "float", nullable: true),
                    RichtwertS = table.Column<int>(type: "int", nullable: false),
                    GemeldeteStufe = table.Column<int>(type: "int", nullable: false),
                    Gemeldet = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Wasserzeiten", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Zustaende",
                schema: "sicherheit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kaelteschutz = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    AnkerBreite = table.Column<double>(type: "float", nullable: true),
                    AnkerLaenge = table.Column<double>(type: "float", nullable: true),
                    AnkerZeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    UeberwachtSeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    NahSeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    WegSeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Zustaende", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Einsaetze_TenantId",
                schema: "sicherheit",
                table: "Einsaetze",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Einstellungen_TenantId",
                schema: "sicherheit",
                table: "Einstellungen",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Kaelteschutz_TenantId",
                schema: "sicherheit",
                table: "Kaelteschutz",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Kaelteschutz_TenantId_KontoId",
                schema: "sicherheit",
                table: "Kaelteschutz",
                columns: new[] { "TenantId", "KontoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notrufe_EinsatzId_Beendet",
                schema: "sicherheit",
                table: "Notrufe",
                columns: new[] { "EinsatzId", "Beendet" });

            migrationBuilder.CreateIndex(
                name: "IX_Notrufe_KontoId",
                schema: "sicherheit",
                table: "Notrufe",
                column: "KontoId");

            migrationBuilder.CreateIndex(
                name: "IX_Notrufe_TenantId",
                schema: "sicherheit",
                table: "Notrufe",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Totmann_EinsatzId_Ende",
                schema: "sicherheit",
                table: "Totmann",
                columns: new[] { "EinsatzId", "Ende" });

            migrationBuilder.CreateIndex(
                name: "IX_Totmann_KontoId",
                schema: "sicherheit",
                table: "Totmann",
                column: "KontoId");

            migrationBuilder.CreateIndex(
                name: "IX_Totmann_TenantId",
                schema: "sicherheit",
                table: "Totmann",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Wasserzeiten_EinsatzId_Ende",
                schema: "sicherheit",
                table: "Wasserzeiten",
                columns: new[] { "EinsatzId", "Ende" });

            migrationBuilder.CreateIndex(
                name: "IX_Wasserzeiten_KontoId",
                schema: "sicherheit",
                table: "Wasserzeiten",
                column: "KontoId");

            migrationBuilder.CreateIndex(
                name: "IX_Wasserzeiten_TenantId",
                schema: "sicherheit",
                table: "Wasserzeiten",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Zustaende_EinsatzId_KontoId",
                schema: "sicherheit",
                table: "Zustaende",
                columns: new[] { "EinsatzId", "KontoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Zustaende_KontoId",
                schema: "sicherheit",
                table: "Zustaende",
                column: "KontoId");

            migrationBuilder.CreateIndex(
                name: "IX_Zustaende_TenantId",
                schema: "sicherheit",
                table: "Zustaende",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Einsaetze",
                schema: "sicherheit");

            migrationBuilder.DropTable(
                name: "Einstellungen",
                schema: "sicherheit");

            migrationBuilder.DropTable(
                name: "Kaelteschutz",
                schema: "sicherheit");

            migrationBuilder.DropTable(
                name: "Notrufe",
                schema: "sicherheit");

            migrationBuilder.DropTable(
                name: "Totmann",
                schema: "sicherheit");

            migrationBuilder.DropTable(
                name: "Wasserzeiten",
                schema: "sicherheit");

            migrationBuilder.DropTable(
                name: "Zustaende",
                schema: "sicherheit");
        }
    }
}
