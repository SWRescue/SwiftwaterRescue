using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Umwelt.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Umwelt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "umwelt");

            migrationBuilder.CreateTable(
                name: "Einsatzmessungen",
                schema: "umwelt",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Phase = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    StationId = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(170)", maxLength: 170, nullable: false),
                    DistanzM = table.Column<double>(type: "float", nullable: false),
                    Abfluss = table.Column<double>(type: "float", nullable: true),
                    PegelMeereshoehe = table.Column<double>(type: "float", nullable: true),
                    Pegel = table.Column<double>(type: "float", nullable: true),
                    Temperatur = table.Column<double>(type: "float", nullable: true),
                    Gefahrenstufe = table.Column<int>(type: "int", nullable: true),
                    Messzeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Einsatzmessungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Einstellungen",
                schema: "umwelt",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UmkreisKm = table.Column<int>(type: "int", nullable: false),
                    Anzahl = table.Column<int>(type: "int", nullable: false),
                    Seen = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Einstellungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PersoenlicheStationen",
                schema: "umwelt",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Stationen = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersoenlicheStationen", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Einsatzmessungen_EinsatzId",
                schema: "umwelt",
                table: "Einsatzmessungen",
                column: "EinsatzId");

            migrationBuilder.CreateIndex(
                name: "IX_Einsatzmessungen_TenantId",
                schema: "umwelt",
                table: "Einsatzmessungen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Einstellungen_TenantId",
                schema: "umwelt",
                table: "Einstellungen",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PersoenlicheStationen_TenantId",
                schema: "umwelt",
                table: "PersoenlicheStationen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_PersoenlicheStationen_TenantId_KontoId",
                schema: "umwelt",
                table: "PersoenlicheStationen",
                columns: new[] { "TenantId", "KontoId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Einsatzmessungen",
                schema: "umwelt");

            migrationBuilder.DropTable(
                name: "Einstellungen",
                schema: "umwelt");

            migrationBuilder.DropTable(
                name: "PersoenlicheStationen",
                schema: "umwelt");
        }
    }
}
