using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Organisation.Infrastructure.Persistenz.Organisation.Migrationen
{
    /// <inheritdoc />
    public partial class Organisation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "organisation");

            migrationBuilder.CreateTable(
                name: "Einstellungen",
                schema: "organisation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Vorgabesprache = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false),
                    Geschwindigkeit = table.Column<int>(type: "int", nullable: false),
                    ApplogFristTage = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Einstellungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Faehigkeiten",
                schema: "organisation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Kategorie = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    Beschreibung = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Reihenfolge = table.Column<int>(type: "int", nullable: false),
                    GueltigkeitArt = table.Column<int>(type: "int", nullable: false),
                    GueltigkeitWert = table.Column<int>(type: "int", nullable: false),
                    VorwarnungTage = table.Column<int>(type: "int", nullable: false),
                    GiltFuerGruppen = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Pflicht = table.Column<int>(type: "int", nullable: false),
                    PflichtGruppen = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SelbstErfassbar = table.Column<bool>(type: "bit", nullable: false),
                    Aktiv = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Faehigkeiten", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Gruppen",
                schema: "organisation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Farbe = table.Column<string>(type: "nvarchar(7)", maxLength: 7, nullable: false),
                    FarbeBeimNamen = table.Column<bool>(type: "bit", nullable: false),
                    Aktiv = table.Column<bool>(type: "bit", nullable: false),
                    Mitglieder = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Gruppen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Ausbildungen",
                schema: "organisation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FaehigkeitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Datum = table.Column<DateOnly>(type: "date", nullable: false),
                    Bemerkung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    SelbstErfasst = table.Column<bool>(type: "bit", nullable: false),
                    ErfasstVon = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ErfasstAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ausbildungen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Ausbildungen_Faehigkeiten_FaehigkeitId",
                        column: x => x.FaehigkeitId,
                        principalSchema: "organisation",
                        principalTable: "Faehigkeiten",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Ausbildungen_FaehigkeitId",
                schema: "organisation",
                table: "Ausbildungen",
                column: "FaehigkeitId");

            migrationBuilder.CreateIndex(
                name: "IX_Ausbildungen_TenantId",
                schema: "organisation",
                table: "Ausbildungen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Ausbildungen_TenantId_KontoId",
                schema: "organisation",
                table: "Ausbildungen",
                columns: new[] { "TenantId", "KontoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Einstellungen_TenantId",
                schema: "organisation",
                table: "Einstellungen",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Faehigkeiten_TenantId",
                schema: "organisation",
                table: "Faehigkeiten",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Gruppen_TenantId",
                schema: "organisation",
                table: "Gruppen",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Ausbildungen",
                schema: "organisation");

            migrationBuilder.DropTable(
                name: "Einstellungen",
                schema: "organisation");

            migrationBuilder.DropTable(
                name: "Gruppen",
                schema: "organisation");

            migrationBuilder.DropTable(
                name: "Faehigkeiten",
                schema: "organisation");
        }
    }
}
