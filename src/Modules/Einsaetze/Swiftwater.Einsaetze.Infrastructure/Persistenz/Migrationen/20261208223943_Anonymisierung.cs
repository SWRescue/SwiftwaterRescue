using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Anonymisierung : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Anonymisiert",
                schema: "einsatz",
                table: "Einsaetze",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.CreateTable(
                name: "Anonymisierungseinstellungen",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StufenJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OhneSicherung = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    LetzterLauf = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Anonymisierungseinstellungen", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Anonymisierungseinstellungen_TenantId",
                schema: "einsatz",
                table: "Anonymisierungseinstellungen",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Anonymisierungseinstellungen",
                schema: "einsatz");

            migrationBuilder.DropColumn(
                name: "Anonymisiert",
                schema: "einsatz",
                table: "Einsaetze");
        }
    }
}
