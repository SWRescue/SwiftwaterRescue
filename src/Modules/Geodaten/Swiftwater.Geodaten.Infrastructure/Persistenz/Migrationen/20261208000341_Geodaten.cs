using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Geodaten.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Geodaten : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "geodaten");

            migrationBuilder.CreateTable(
                name: "Einstellungen",
                schema: "geodaten",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Reihenfolge = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    PostGisAn = table.Column<bool>(type: "bit", nullable: false),
                    PostGisApiAn = table.Column<bool>(type: "bit", nullable: false),
                    OverpassAn = table.Column<bool>(type: "bit", nullable: false),
                    OverpassServer = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OverpassAus = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CacheMinuten = table.Column<int>(type: "int", nullable: false),
                    StatistikSeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Einstellungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Netze",
                schema: "geodaten",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Inhalt = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Quelle = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Netze", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Objektkacheln",
                schema: "geodaten",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    X = table.Column<int>(type: "int", nullable: false),
                    Y = table.Column<int>(type: "int", nullable: false),
                    Inhalt = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Quelle = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Objektkacheln", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Quellenstatistik",
                schema: "geodaten",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Adresse = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Herkunft = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Nutzungen = table.Column<int>(type: "int", nullable: false),
                    Erfolge = table.Column<int>(type: "int", nullable: false),
                    Fehler = table.Column<int>(type: "int", nullable: false),
                    ErfolgMs = table.Column<long>(type: "bigint", nullable: false),
                    LetzterErfolg = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    LetzterFehler = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Fehlertext = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Quellenstatistik", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Netze_Zeit",
                schema: "geodaten",
                table: "Netze",
                column: "Zeit");

            migrationBuilder.CreateIndex(
                name: "IX_Objektkacheln_Zeit",
                schema: "geodaten",
                table: "Objektkacheln",
                column: "Zeit");

            migrationBuilder.CreateIndex(
                name: "IX_Quellenstatistik_Adresse_Herkunft",
                schema: "geodaten",
                table: "Quellenstatistik",
                columns: new[] { "Adresse", "Herkunft" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Einstellungen",
                schema: "geodaten");

            migrationBuilder.DropTable(
                name: "Netze",
                schema: "geodaten");

            migrationBuilder.DropTable(
                name: "Objektkacheln",
                schema: "geodaten");

            migrationBuilder.DropTable(
                name: "Quellenstatistik",
                schema: "geodaten");
        }
    }
}
