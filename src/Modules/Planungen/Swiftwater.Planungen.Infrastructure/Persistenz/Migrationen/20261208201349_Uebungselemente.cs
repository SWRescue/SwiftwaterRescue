using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Planungen.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Uebungselemente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Elemente",
                schema: "planungen",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlanungId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reihenfolge = table.Column<int>(type: "int", nullable: false),
                    Art = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Breite = table.Column<double>(type: "float", nullable: true),
                    Laenge = table.Column<double>(type: "float", nullable: true),
                    Vorlauf = table.Column<int>(type: "int", nullable: true),
                    Automatisch = table.Column<int>(type: "int", nullable: true),
                    Meldung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    BezugId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Beschreibung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Kuerzel = table.Column<string>(type: "nvarchar(6)", maxLength: 6, nullable: true),
                    Farbe = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: true),
                    SpezialrolleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VorlageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Freigegeben = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ErgebnisId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ErgebnisNummer = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Elemente", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Elemente_Planungen_PlanungId",
                        column: x => x.PlanungId,
                        principalSchema: "planungen",
                        principalTable: "Planungen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Elemente_PlanungId",
                schema: "planungen",
                table: "Elemente",
                column: "PlanungId");

            migrationBuilder.CreateIndex(
                name: "IX_Elemente_TenantId",
                schema: "planungen",
                table: "Elemente",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Elemente_TenantId_PlanungId",
                schema: "planungen",
                table: "Elemente",
                columns: new[] { "TenantId", "PlanungId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Elemente",
                schema: "planungen");
        }
    }
}
