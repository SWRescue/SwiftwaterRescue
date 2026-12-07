using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Einsaetze : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "einsatz");

            migrationBuilder.CreateTable(
                name: "Einsaetze",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatztypId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Typname = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Typfarbe = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    Kategorie = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Meldung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Alarmzeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Gestartet = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    GestartetVon = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Beendet = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    BeendetVon = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BezugId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AlleAufgeboten = table.Column<bool>(type: "bit", nullable: false),
                    BeitrittFuerAlle = table.Column<bool>(type: "bit", nullable: false),
                    Gruppen = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Personen = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Einsaetze", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Externe",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Beschreibung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SpezialrolleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Kuerzel = table.Column<string>(type: "nvarchar(6)", maxLength: 6, nullable: true),
                    Farbe = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    Breite = table.Column<double>(type: "float", nullable: true),
                    Laenge = table.Column<double>(type: "float", nullable: true),
                    Entfernt = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Externe", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Externe_Einsaetze_EinsatzId",
                        column: x => x.EinsatzId,
                        principalSchema: "einsatz",
                        principalTable: "Einsaetze",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Lesestaende",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    GelesenBis = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lesestaende", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Lesestaende_Einsaetze_EinsatzId",
                        column: x => x.EinsatzId,
                        principalSchema: "einsatz",
                        principalTable: "Einsaetze",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Log",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Art = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Daten = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Log", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Log_Einsaetze_EinsatzId",
                        column: x => x.EinsatzId,
                        principalSchema: "einsatz",
                        principalTable: "Einsaetze",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Nachrichten",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Empfaenger = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Breite = table.Column<double>(type: "float", nullable: true),
                    Laenge = table.Column<double>(type: "float", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Nachrichten", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Nachrichten_Einsaetze_EinsatzId",
                        column: x => x.EinsatzId,
                        principalSchema: "einsatz",
                        principalTable: "Einsaetze",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Rettlinge",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nummer = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Beschreibung = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Breite = table.Column<double>(type: "float", nullable: true),
                    Laenge = table.Column<double>(type: "float", nullable: true),
                    Gerettet = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Entfernt = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Rettlinge", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Rettlinge_Einsaetze_EinsatzId",
                        column: x => x.EinsatzId,
                        principalSchema: "einsatz",
                        principalTable: "Einsaetze",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Teilnahmen",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinrueckoptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SpezialrolleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Angenommen = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Ausgetreten = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Entfernt = table.Column<bool>(type: "bit", nullable: false),
                    Breite = table.Column<double>(type: "float", nullable: true),
                    Laenge = table.Column<double>(type: "float", nullable: true),
                    Genauigkeit = table.Column<double>(type: "float", nullable: true),
                    StandortZeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    StandortManuell = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Teilnahmen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Teilnahmen_Einsaetze_EinsatzId",
                        column: x => x.EinsatzId,
                        principalSchema: "einsatz",
                        principalTable: "Einsaetze",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Einsaetze_Beendet",
                schema: "einsatz",
                table: "Einsaetze",
                column: "Beendet");

            migrationBuilder.CreateIndex(
                name: "IX_Einsaetze_TenantId",
                schema: "einsatz",
                table: "Einsaetze",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Externe_EinsatzId",
                schema: "einsatz",
                table: "Externe",
                column: "EinsatzId");

            migrationBuilder.CreateIndex(
                name: "IX_Externe_TenantId",
                schema: "einsatz",
                table: "Externe",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Lesestaende_EinsatzId_KontoId",
                schema: "einsatz",
                table: "Lesestaende",
                columns: new[] { "EinsatzId", "KontoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Lesestaende_TenantId",
                schema: "einsatz",
                table: "Lesestaende",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Log_EinsatzId",
                schema: "einsatz",
                table: "Log",
                column: "EinsatzId");

            migrationBuilder.CreateIndex(
                name: "IX_Log_KontoId",
                schema: "einsatz",
                table: "Log",
                column: "KontoId");

            migrationBuilder.CreateIndex(
                name: "IX_Log_TenantId",
                schema: "einsatz",
                table: "Log",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Nachrichten_EinsatzId",
                schema: "einsatz",
                table: "Nachrichten",
                column: "EinsatzId");

            migrationBuilder.CreateIndex(
                name: "IX_Nachrichten_KontoId",
                schema: "einsatz",
                table: "Nachrichten",
                column: "KontoId");

            migrationBuilder.CreateIndex(
                name: "IX_Nachrichten_TenantId",
                schema: "einsatz",
                table: "Nachrichten",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Rettlinge_EinsatzId",
                schema: "einsatz",
                table: "Rettlinge",
                column: "EinsatzId");

            migrationBuilder.CreateIndex(
                name: "IX_Rettlinge_TenantId",
                schema: "einsatz",
                table: "Rettlinge",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Teilnahmen_EinsatzId_KontoId",
                schema: "einsatz",
                table: "Teilnahmen",
                columns: new[] { "EinsatzId", "KontoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Teilnahmen_KontoId_Ausgetreten",
                schema: "einsatz",
                table: "Teilnahmen",
                columns: new[] { "KontoId", "Ausgetreten" });

            migrationBuilder.CreateIndex(
                name: "IX_Teilnahmen_TenantId",
                schema: "einsatz",
                table: "Teilnahmen",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Externe",
                schema: "einsatz");

            migrationBuilder.DropTable(
                name: "Lesestaende",
                schema: "einsatz");

            migrationBuilder.DropTable(
                name: "Log",
                schema: "einsatz");

            migrationBuilder.DropTable(
                name: "Nachrichten",
                schema: "einsatz");

            migrationBuilder.DropTable(
                name: "Rettlinge",
                schema: "einsatz");

            migrationBuilder.DropTable(
                name: "Teilnahmen",
                schema: "einsatz");

            migrationBuilder.DropTable(
                name: "Einsaetze",
                schema: "einsatz");
        }
    }
}
