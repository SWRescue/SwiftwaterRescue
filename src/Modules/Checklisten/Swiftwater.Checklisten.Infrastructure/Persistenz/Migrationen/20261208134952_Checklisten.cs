using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Checklisten.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Checklisten : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "checklisten");

            migrationBuilder.CreateTable(
                name: "Checklisten",
                schema: "checklisten",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Beschreibung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Ziel = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Zeitpunkt = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Reihenfolge = table.Column<int>(type: "int", nullable: false),
                    Aktiv = table.Column<bool>(type: "bit", nullable: false),
                    Einsatztypen = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Punkte = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Rollen = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Checklisten", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Laeufe",
                schema: "checklisten",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChecklisteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Zeitpunkt = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Erstellt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Erledigt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ErledigtVon = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Punkte = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Werte = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Laeufe", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Maengel",
                schema: "checklisten",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LaufId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PunktId = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Liste = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Punkt = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Bemerkung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Einsatzrelevant = table.Column<bool>(type: "bit", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Gemeldet = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Maengel", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Checklisten_TenantId",
                schema: "checklisten",
                table: "Checklisten",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Laeufe_TenantId",
                schema: "checklisten",
                table: "Laeufe",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Laeufe_TenantId_ChecklisteId",
                schema: "checklisten",
                table: "Laeufe",
                columns: new[] { "TenantId", "ChecklisteId" });

            migrationBuilder.CreateIndex(
                name: "IX_Laeufe_TenantId_EinsatzId_KontoId_ChecklisteId",
                schema: "checklisten",
                table: "Laeufe",
                columns: new[] { "TenantId", "EinsatzId", "KontoId", "ChecklisteId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Maengel_TenantId",
                schema: "checklisten",
                table: "Maengel",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Maengel_TenantId_EinsatzId",
                schema: "checklisten",
                table: "Maengel",
                columns: new[] { "TenantId", "EinsatzId" });

            migrationBuilder.CreateIndex(
                name: "IX_Maengel_TenantId_LaufId",
                schema: "checklisten",
                table: "Maengel",
                columns: new[] { "TenantId", "LaufId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Checklisten",
                schema: "checklisten");

            migrationBuilder.DropTable(
                name: "Laeufe",
                schema: "checklisten");

            migrationBuilder.DropTable(
                name: "Maengel",
                schema: "checklisten");
        }
    }
}
