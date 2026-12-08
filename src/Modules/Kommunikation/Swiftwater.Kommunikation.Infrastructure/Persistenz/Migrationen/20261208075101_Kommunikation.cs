using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Kommunikation.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Kommunikation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "kommunikation");

            migrationBuilder.CreateTable(
                name: "Aufnahmen",
                schema: "kommunikation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Daten = table.Column<byte[]>(type: "varbinary(max)", maxLength: 4194304, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Aufnahmen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Durchsagen",
                schema: "kommunikation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KanalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GastlinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Aufgenommen = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Gesendet = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    DauerMs = table.Column<int>(type: "int", nullable: false),
                    Aufnahme = table.Column<bool>(type: "bit", nullable: false),
                    Format = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Transkript = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    TranskriptStand = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Durchsagen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EinsatzFunk",
                schema: "kommunikation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kanaele = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EinsatzFunk", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Erreichbarkeit",
                schema: "kommunikation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StillerTest = table.Column<bool>(type: "bit", nullable: false),
                    TestTage = table.Column<int>(type: "int", nullable: false),
                    Mindestversion = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    LetzterTest = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Probealarm = table.Column<bool>(type: "bit", nullable: false),
                    Wochentag = table.Column<int>(type: "int", nullable: false),
                    Uhrzeit = table.Column<int>(type: "int", nullable: false),
                    Rhythmus = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    MonatsWoche = table.Column<int>(type: "int", nullable: false),
                    Bezug = table.Column<DateOnly>(type: "date", nullable: false),
                    Stufe = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    LetzterProbealarm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Gruppen = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Erreichbarkeit", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Funkeinstellungen",
                schema: "kommunikation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DurchsagenAn = table.Column<bool>(type: "bit", nullable: false),
                    MaxSekunden = table.Column<int>(type: "int", nullable: false),
                    Mithoeren = table.Column<bool>(type: "bit", nullable: false),
                    SprechenOhneRolle = table.Column<bool>(type: "bit", nullable: false),
                    MedienUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    MedienSchluessel = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    MedienGeheimnis = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    TranskriptionUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    TranskriptionModell = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    TranskriptionSchluessel = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Funkeinstellungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FunkTypen",
                schema: "kommunikation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatztypId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Konferenz = table.Column<bool>(type: "bit", nullable: false),
                    Durchsagen = table.Column<bool>(type: "bit", nullable: false),
                    Transkription = table.Column<bool>(type: "bit", nullable: false),
                    Externe = table.Column<bool>(type: "bit", nullable: false),
                    Aufbewahrung = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    Stufe = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: true),
                    Kanaele = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FunkTypen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Gastlinks",
                schema: "kommunikation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KanalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Sprechen = table.Column<bool>(type: "bit", nullable: false),
                    TokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ErstelltVon = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Erstellt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Entfernt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Gastlinks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Geraete",
                schema: "kommunikation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Geraet = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Plattform = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Modell = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    Version = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Benachrichtigungen = table.Column<bool>(type: "bit", nullable: false),
                    Push = table.Column<bool>(type: "bit", nullable: false),
                    Standort = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Kritisch = table.Column<bool>(type: "bit", nullable: false),
                    AkkuOptimiert = table.Column<bool>(type: "bit", nullable: true),
                    Hintergrund = table.Column<bool>(type: "bit", nullable: true),
                    LetzterPush = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Gemeldet = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    TestGesendet = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    TestQuittiert = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Geraete", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Kanaele",
                schema: "kommunikation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Reihenfolge = table.Column<int>(type: "int", nullable: false),
                    Aktiv = table.Column<bool>(type: "bit", nullable: false),
                    Hoeren = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Sprechen = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Kanaele", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Maileingaenge",
                schema: "kommunikation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kennung = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Datum = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Absender = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Betreff = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Ergebnis = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Weg = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    EinsatztypId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Maileingaenge", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Mailregeln",
                schema: "kommunikation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatztypId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    An = table.Column<bool>(type: "bit", nullable: false),
                    AuchImText = table.Column<bool>(type: "bit", nullable: false),
                    NurBestaetigt = table.Column<bool>(type: "bit", nullable: false),
                    MitText = table.Column<bool>(type: "bit", nullable: false),
                    Pls = table.Column<bool>(type: "bit", nullable: false),
                    Absender = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Gruppen = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Schluesselwoerter = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Mailregeln", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Postfaecher",
                schema: "kommunikation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ImapAn = table.Column<bool>(type: "bit", nullable: false),
                    Host = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Port = table.Column<int>(type: "int", nullable: false),
                    Sicherheit = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Benutzer = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Passwort = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Ordner = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IntervallS = table.Column<int>(type: "int", nullable: false),
                    MaxAlterMin = table.Column<int>(type: "int", nullable: false),
                    SchluesselHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    Eingerichtet = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LetzterAbruf = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LetzterFehler = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    LetzteUid = table.Column<long>(type: "bigint", nullable: false),
                    UidValidity = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Postfaecher", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Stummschaltungen",
                schema: "kommunikation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KanalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Identitaet = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Stummschaltungen", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Aufnahmen_TenantId",
                schema: "kommunikation",
                table: "Aufnahmen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Durchsagen_TenantId",
                schema: "kommunikation",
                table: "Durchsagen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Durchsagen_TenantId_EinsatzId",
                schema: "kommunikation",
                table: "Durchsagen",
                columns: new[] { "TenantId", "EinsatzId" });

            migrationBuilder.CreateIndex(
                name: "IX_EinsatzFunk_TenantId",
                schema: "kommunikation",
                table: "EinsatzFunk",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_EinsatzFunk_TenantId_EinsatzId",
                schema: "kommunikation",
                table: "EinsatzFunk",
                columns: new[] { "TenantId", "EinsatzId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Erreichbarkeit_TenantId",
                schema: "kommunikation",
                table: "Erreichbarkeit",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Funkeinstellungen_TenantId",
                schema: "kommunikation",
                table: "Funkeinstellungen",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FunkTypen_TenantId",
                schema: "kommunikation",
                table: "FunkTypen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_FunkTypen_TenantId_EinsatztypId",
                schema: "kommunikation",
                table: "FunkTypen",
                columns: new[] { "TenantId", "EinsatztypId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Gastlinks_TenantId",
                schema: "kommunikation",
                table: "Gastlinks",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Gastlinks_TenantId_EinsatzId",
                schema: "kommunikation",
                table: "Gastlinks",
                columns: new[] { "TenantId", "EinsatzId" });

            migrationBuilder.CreateIndex(
                name: "IX_Gastlinks_TokenHash",
                schema: "kommunikation",
                table: "Gastlinks",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Geraete_TenantId",
                schema: "kommunikation",
                table: "Geraete",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Geraete_TenantId_KontoId_Geraet",
                schema: "kommunikation",
                table: "Geraete",
                columns: new[] { "TenantId", "KontoId", "Geraet" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Kanaele_TenantId",
                schema: "kommunikation",
                table: "Kanaele",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Maileingaenge_TenantId",
                schema: "kommunikation",
                table: "Maileingaenge",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Maileingaenge_TenantId_Kennung",
                schema: "kommunikation",
                table: "Maileingaenge",
                columns: new[] { "TenantId", "Kennung" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Maileingaenge_TenantId_Zeit",
                schema: "kommunikation",
                table: "Maileingaenge",
                columns: new[] { "TenantId", "Zeit" });

            migrationBuilder.CreateIndex(
                name: "IX_Mailregeln_TenantId",
                schema: "kommunikation",
                table: "Mailregeln",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Mailregeln_TenantId_EinsatztypId",
                schema: "kommunikation",
                table: "Mailregeln",
                columns: new[] { "TenantId", "EinsatztypId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Postfaecher_TenantId",
                schema: "kommunikation",
                table: "Postfaecher",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Stummschaltungen_TenantId",
                schema: "kommunikation",
                table: "Stummschaltungen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Stummschaltungen_TenantId_EinsatzId_KanalId_Identitaet",
                schema: "kommunikation",
                table: "Stummschaltungen",
                columns: new[] { "TenantId", "EinsatzId", "KanalId", "Identitaet" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Aufnahmen",
                schema: "kommunikation");

            migrationBuilder.DropTable(
                name: "Durchsagen",
                schema: "kommunikation");

            migrationBuilder.DropTable(
                name: "EinsatzFunk",
                schema: "kommunikation");

            migrationBuilder.DropTable(
                name: "Erreichbarkeit",
                schema: "kommunikation");

            migrationBuilder.DropTable(
                name: "Funkeinstellungen",
                schema: "kommunikation");

            migrationBuilder.DropTable(
                name: "FunkTypen",
                schema: "kommunikation");

            migrationBuilder.DropTable(
                name: "Gastlinks",
                schema: "kommunikation");

            migrationBuilder.DropTable(
                name: "Geraete",
                schema: "kommunikation");

            migrationBuilder.DropTable(
                name: "Kanaele",
                schema: "kommunikation");

            migrationBuilder.DropTable(
                name: "Maileingaenge",
                schema: "kommunikation");

            migrationBuilder.DropTable(
                name: "Mailregeln",
                schema: "kommunikation");

            migrationBuilder.DropTable(
                name: "Postfaecher",
                schema: "kommunikation");

            migrationBuilder.DropTable(
                name: "Stummschaltungen",
                schema: "kommunikation");
        }
    }
}
