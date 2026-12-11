using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Foederation.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Foederation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "foederation");

            migrationBuilder.CreateTable(
                name: "Einmalwerte",
                schema: "foederation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kid = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Wert = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Einmalwerte", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Partner",
                schema: "foederation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Art = table.Column<int>(type: "int", nullable: false),
                    Adresse = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Kennung = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Schluessel = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Kid = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    Aktiv = table.Column<bool>(type: "bit", nullable: false),
                    AlleGruppen = table.Column<bool>(type: "bit", nullable: false),
                    Info = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Geprueft = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Fehler = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Gruppen = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Typen = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Partner", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Einmalwerte_TenantId",
                schema: "foederation",
                table: "Einmalwerte",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Einmalwerte_TenantId_Kid_Wert",
                schema: "foederation",
                table: "Einmalwerte",
                columns: new[] { "TenantId", "Kid", "Wert" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Einmalwerte_TenantId_Zeit",
                schema: "foederation",
                table: "Einmalwerte",
                columns: new[] { "TenantId", "Zeit" });

            migrationBuilder.CreateIndex(
                name: "IX_Partner_TenantId",
                schema: "foederation",
                table: "Partner",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Partner_TenantId_Kid",
                schema: "foederation",
                table: "Partner",
                columns: new[] { "TenantId", "Kid" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Einmalwerte",
                schema: "foederation");

            migrationBuilder.DropTable(
                name: "Partner",
                schema: "foederation");
        }
    }
}
