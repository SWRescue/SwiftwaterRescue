using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Identitaet.Infrastructure.Persistenz.Katalog.Migrationen
{
    /// <inheritdoc />
    public partial class Konten : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "identitaet");

            migrationBuilder.CreateTable(
                name: "Konten",
                schema: "identitaet",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Anmeldename = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NormalisierterAnmeldename = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: true),
                    NormalisierteEmail = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: true),
                    PasswortHash = table.Column<string>(type: "varchar(500)", unicode: false, maxLength: 500, nullable: true),
                    PasswortWechselNoetig = table.Column<bool>(type: "bit", nullable: false),
                    PasswortGeaendertAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Fehlversuche = table.Column<int>(type: "int", nullable: false),
                    FehlversucheSeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    IstPlattformAdministrator = table.Column<bool>(type: "bit", nullable: false),
                    Aktiv = table.Column<bool>(type: "bit", nullable: false),
                    ErstelltAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LetzteAnmeldungAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    TotpSchluessel = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    TotpSchluesselNeu = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true),
                    LetzterTotpSchritt = table.Column<long>(type: "bigint", nullable: false),
                    Wiederherstellungscodes = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Konten", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Richtlinien",
                schema: "identitaet",
                columns: table => new
                {
                    MandantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MinLaenge = table.Column<int>(type: "int", nullable: false),
                    Zeichenarten = table.Column<int>(type: "int", nullable: false),
                    NichtBenutzername = table.Column<bool>(type: "bit", nullable: false),
                    KeinHaeufiges = table.Column<bool>(type: "bit", nullable: false),
                    BeiAnmeldungPruefen = table.Column<bool>(type: "bit", nullable: false),
                    VerboteneBegriffe = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ZweiFaktorVerlangt = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Richtlinien", x => x.MandantId);
                });

            migrationBuilder.CreateTable(
                name: "Einmaltokens",
                schema: "identitaet",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Zweck = table.Column<byte>(type: "tinyint", nullable: false),
                    Hash = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: false),
                    ErstelltAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    GueltigBis = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    VerwendetAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Einmaltokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Einmaltokens_Konten_KontoId",
                        column: x => x.KontoId,
                        principalSchema: "identitaet",
                        principalTable: "Konten",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Mitgliedschaften",
                schema: "identitaet",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MandantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    ErstelltAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Mitgliedschaften", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Mitgliedschaften_Konten_KontoId",
                        column: x => x.KontoId,
                        principalSchema: "identitaet",
                        principalTable: "Konten",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Sitzungen",
                schema: "identitaet",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Art = table.Column<byte>(type: "tinyint", nullable: false),
                    Geraet = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    AppVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    PushKennung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    TokenHash = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: false),
                    VorherigerTokenHash = table.Column<byte[]>(type: "binary(32)", fixedLength: true, maxLength: 32, nullable: true),
                    ErstelltAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ZuletztVerwendetAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ErneuertAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    BeendetAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Sitzungen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Sitzungen_Konten_KontoId",
                        column: x => x.KontoId,
                        principalSchema: "identitaet",
                        principalTable: "Konten",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Einmaltokens_Hash",
                schema: "identitaet",
                table: "Einmaltokens",
                column: "Hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Einmaltokens_KontoId_Zweck",
                schema: "identitaet",
                table: "Einmaltokens",
                columns: new[] { "KontoId", "Zweck" });

            migrationBuilder.CreateIndex(
                name: "IX_Konten_NormalisierteEmail",
                schema: "identitaet",
                table: "Konten",
                column: "NormalisierteEmail",
                unique: true,
                filter: "[NormalisierteEmail] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Konten_NormalisierterAnmeldename",
                schema: "identitaet",
                table: "Konten",
                column: "NormalisierterAnmeldename",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Mitgliedschaften_KontoId_MandantId",
                schema: "identitaet",
                table: "Mitgliedschaften",
                columns: new[] { "KontoId", "MandantId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Mitgliedschaften_MandantId",
                schema: "identitaet",
                table: "Mitgliedschaften",
                column: "MandantId");

            migrationBuilder.CreateIndex(
                name: "IX_Sitzungen_KontoId",
                schema: "identitaet",
                table: "Sitzungen",
                column: "KontoId");

            migrationBuilder.CreateIndex(
                name: "IX_Sitzungen_TokenHash",
                schema: "identitaet",
                table: "Sitzungen",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Sitzungen_VorherigerTokenHash",
                schema: "identitaet",
                table: "Sitzungen",
                column: "VorherigerTokenHash");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Einmaltokens",
                schema: "identitaet");

            migrationBuilder.DropTable(
                name: "Mitgliedschaften",
                schema: "identitaet");

            migrationBuilder.DropTable(
                name: "Richtlinien",
                schema: "identitaet");

            migrationBuilder.DropTable(
                name: "Sitzungen",
                schema: "identitaet");

            migrationBuilder.DropTable(
                name: "Konten",
                schema: "identitaet");
        }
    }
}
