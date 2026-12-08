using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Mittel.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Mittel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "mittel");

            migrationBuilder.CreateTable(
                name: "EinsatzHelikopter",
                schema: "mittel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    An = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EinsatzHelikopter", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Helikoptereinstellungen",
                schema: "mittel",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    An = table.Column<bool>(type: "bit", nullable: false),
                    Filter = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Sichtbarkeit = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    Oeffentlich = table.Column<bool>(type: "bit", nullable: false),
                    Replay = table.Column<bool>(type: "bit", nullable: false),
                    UmkreisKm = table.Column<int>(type: "int", nullable: false),
                    MaxHoeheM = table.Column<int>(type: "int", nullable: false),
                    MaxAlterS = table.Column<int>(type: "int", nullable: false),
                    SpurMin = table.Column<int>(type: "int", nullable: false),
                    IntervallS = table.Column<int>(type: "int", nullable: false),
                    HeimKm = table.Column<int>(type: "int", nullable: false),
                    EinsatztypenAus = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Quellen = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Rettungsliste = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Helikoptereinstellungen", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EinsatzHelikopter_TenantId",
                schema: "mittel",
                table: "EinsatzHelikopter",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_EinsatzHelikopter_TenantId_EinsatzId",
                schema: "mittel",
                table: "EinsatzHelikopter",
                columns: new[] { "TenantId", "EinsatzId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Helikoptereinstellungen_TenantId",
                schema: "mittel",
                table: "Helikoptereinstellungen",
                column: "TenantId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EinsatzHelikopter",
                schema: "mittel");

            migrationBuilder.DropTable(
                name: "Helikoptereinstellungen",
                schema: "mittel");
        }
    }
}
