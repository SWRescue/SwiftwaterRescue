using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Umwelt.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Unwetter : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Unwettereinstellungen",
                schema: "umwelt",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Mindeststufe = table.Column<int>(type: "int", nullable: false),
                    OhneEinsatz = table.Column<bool>(type: "bit", nullable: false),
                    Melden = table.Column<bool>(type: "bit", nullable: false),
                    UmkreisKm = table.Column<int>(type: "int", nullable: false),
                    Typen = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Unwettereinstellungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Unwettermeldungen",
                schema: "umwelt",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Schluessel = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Stufe = table.Column<int>(type: "int", nullable: false),
                    Bis = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Unwettermeldungen", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Unwettereinstellungen_TenantId",
                schema: "umwelt",
                table: "Unwettereinstellungen",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Unwettermeldungen_EinsatzId",
                schema: "umwelt",
                table: "Unwettermeldungen",
                column: "EinsatzId");

            migrationBuilder.CreateIndex(
                name: "IX_Unwettermeldungen_TenantId",
                schema: "umwelt",
                table: "Unwettermeldungen",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Unwettereinstellungen",
                schema: "umwelt");

            migrationBuilder.DropTable(
                name: "Unwettermeldungen",
                schema: "umwelt");
        }
    }
}
