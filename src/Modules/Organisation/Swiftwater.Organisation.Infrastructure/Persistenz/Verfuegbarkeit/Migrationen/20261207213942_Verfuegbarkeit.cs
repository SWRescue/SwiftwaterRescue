using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Organisation.Infrastructure.Persistenz.Verfuegbarkeit.Migrationen
{
    /// <inheritdoc />
    public partial class Verfuegbarkeit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "verfuegbarkeit");

            migrationBuilder.CreateTable(
                name: "Abwesenheiten",
                schema: "verfuegbarkeit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Art = table.Column<int>(type: "int", nullable: false),
                    Von = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Bis = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Bemerkung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Mandanten = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ErfasstVon = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ErfasstAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Abwesenheiten", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Regeln",
                schema: "verfuegbarkeit",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Art = table.Column<int>(type: "int", nullable: false),
                    Tage = table.Column<int>(type: "int", nullable: false),
                    Von = table.Column<TimeOnly>(type: "time", nullable: true),
                    Bis = table.Column<TimeOnly>(type: "time", nullable: true),
                    Bemerkung = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Mandanten = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Regeln", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Abwesenheiten_KontoId_Bis",
                schema: "verfuegbarkeit",
                table: "Abwesenheiten",
                columns: new[] { "KontoId", "Bis" });

            migrationBuilder.CreateIndex(
                name: "IX_Regeln_KontoId",
                schema: "verfuegbarkeit",
                table: "Regeln",
                column: "KontoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Abwesenheiten",
                schema: "verfuegbarkeit");

            migrationBuilder.DropTable(
                name: "Regeln",
                schema: "verfuegbarkeit");
        }
    }
}
