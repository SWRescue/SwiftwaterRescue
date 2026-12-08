using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Planungen.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Planungen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "planungen");

            migrationBuilder.CreateTable(
                name: "Planungen",
                schema: "planungen",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Titel = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Meldung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    EinsatztypId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Uebungsleitung = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Gruppen = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Personen = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Alle = table.Column<bool>(type: "bit", nullable: false),
                    ImPlan = table.Column<bool>(type: "bit", nullable: false),
                    Beginn = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Ende = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Ort = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Angaben = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    AnmeldungAn = table.Column<bool>(type: "bit", nullable: false),
                    AnmeldungFuerAlle = table.Column<bool>(type: "bit", nullable: false),
                    AnmeldungGruppen = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Anmeldeschluss = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    AngemeldeteAufbieten = table.Column<bool>(type: "bit", nullable: false),
                    Erstellt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ErstelltVon = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Gestartet = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    GestartetVon = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Planungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Anmeldungen",
                schema: "planungen",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanungId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Teilnahme = table.Column<bool>(type: "bit", nullable: false),
                    Bemerkung = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Anmeldungen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Anmeldungen_Planungen_PlanungId",
                        column: x => x.PlanungId,
                        principalSchema: "planungen",
                        principalTable: "Planungen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Anmeldungen_PlanungId",
                schema: "planungen",
                table: "Anmeldungen",
                column: "PlanungId");

            migrationBuilder.CreateIndex(
                name: "IX_Anmeldungen_TenantId",
                schema: "planungen",
                table: "Anmeldungen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Anmeldungen_TenantId_KontoId",
                schema: "planungen",
                table: "Anmeldungen",
                columns: new[] { "TenantId", "KontoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Anmeldungen_TenantId_PlanungId_KontoId",
                schema: "planungen",
                table: "Anmeldungen",
                columns: new[] { "TenantId", "PlanungId", "KontoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Planungen_TenantId",
                schema: "planungen",
                table: "Planungen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Planungen_TenantId_EinsatzId",
                schema: "planungen",
                table: "Planungen",
                columns: new[] { "TenantId", "EinsatzId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Anmeldungen",
                schema: "planungen");

            migrationBuilder.DropTable(
                name: "Planungen",
                schema: "planungen");
        }
    }
}
