using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Konzepte.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Start : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "konzepte");

            migrationBuilder.CreateTable(
                name: "Konzepte",
                schema: "konzepte",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Beschreibung = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Geltung = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    A = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    B = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    Puffer = table.Column<int>(type: "int", nullable: false),
                    Km = table.Column<double>(type: "float", nullable: true),
                    Verhalten = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Sortierung = table.Column<int>(type: "int", nullable: false),
                    Aktiv = table.Column<bool>(type: "bit", nullable: false),
                    Erstellt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Bereich = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Einsatztypen = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Elemente = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Linien = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Konzepte", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Ladungen",
                schema: "konzepte",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KonzeptId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Zustand = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Anschluss = table.Column<bool>(type: "bit", nullable: false),
                    Automatisch = table.Column<bool>(type: "bit", nullable: false),
                    Von = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Ausloeser = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Gesendet = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Objekte = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Offen = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ladungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Typverhalten",
                schema: "konzepte",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatztypId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Verhalten = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Anschluss = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Typverhalten", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Konzepte_TenantId",
                schema: "konzepte",
                table: "Konzepte",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Ladungen_TenantId",
                schema: "konzepte",
                table: "Ladungen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Ladungen_TenantId_EinsatzId_KonzeptId",
                schema: "konzepte",
                table: "Ladungen",
                columns: new[] { "TenantId", "EinsatzId", "KonzeptId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Ladungen_TenantId_KonzeptId",
                schema: "konzepte",
                table: "Ladungen",
                columns: new[] { "TenantId", "KonzeptId" });

            migrationBuilder.CreateIndex(
                name: "IX_Typverhalten_TenantId",
                schema: "konzepte",
                table: "Typverhalten",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Typverhalten_TenantId_EinsatztypId",
                schema: "konzepte",
                table: "Typverhalten",
                columns: new[] { "TenantId", "EinsatztypId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Konzepte",
                schema: "konzepte");

            migrationBuilder.DropTable(
                name: "Ladungen",
                schema: "konzepte");

            migrationBuilder.DropTable(
                name: "Typverhalten",
                schema: "konzepte");
        }
    }
}
