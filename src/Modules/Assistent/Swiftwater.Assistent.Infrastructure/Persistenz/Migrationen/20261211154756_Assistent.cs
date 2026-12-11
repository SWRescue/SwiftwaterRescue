using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Assistent.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Assistent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "assistent");

            migrationBuilder.CreateTable(
                name: "Einstellungen",
                schema: "assistent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Aktiv = table.Column<bool>(type: "bit", nullable: false),
                    Anbieter = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    BasisUrl = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Modell = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Schluessel = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    WartezeitS = table.Column<int>(type: "int", nullable: false),
                    Antwortlaenge = table.Column<int>(type: "int", nullable: false),
                    ProTag = table.Column<int>(type: "int", nullable: false),
                    ProPersonTag = table.Column<int>(type: "int", nullable: false),
                    Datenschutz = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Freigaben = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Einstellungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Nutzungen",
                schema: "assistent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Funktion = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Erfolg = table.Column<bool>(type: "bit", nullable: false),
                    Eingabe = table.Column<int>(type: "int", nullable: false),
                    Ausgabe = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Nutzungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Wahlen",
                schema: "assistent",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Wahl = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Wahlen", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Einstellungen_TenantId",
                schema: "assistent",
                table: "Einstellungen",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Nutzungen_TenantId",
                schema: "assistent",
                table: "Nutzungen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Nutzungen_TenantId_KontoId_Zeit",
                schema: "assistent",
                table: "Nutzungen",
                columns: new[] { "TenantId", "KontoId", "Zeit" });

            migrationBuilder.CreateIndex(
                name: "IX_Nutzungen_TenantId_Zeit",
                schema: "assistent",
                table: "Nutzungen",
                columns: new[] { "TenantId", "Zeit" });

            migrationBuilder.CreateIndex(
                name: "IX_Wahlen_TenantId",
                schema: "assistent",
                table: "Wahlen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Wahlen_TenantId_KontoId",
                schema: "assistent",
                table: "Wahlen",
                columns: new[] { "TenantId", "KontoId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Einstellungen",
                schema: "assistent");

            migrationBuilder.DropTable(
                name: "Nutzungen",
                schema: "assistent");

            migrationBuilder.DropTable(
                name: "Wahlen",
                schema: "assistent");
        }
    }
}
