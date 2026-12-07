using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz.Push.Migrationen
{
    /// <inheritdoc />
    public partial class Push : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "push");

            migrationBuilder.CreateTable(
                name: "Geraete",
                schema: "push",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SitzungId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Token = table.Column<string>(type: "nvarchar(max)", maxLength: 4096, nullable: false),
                    Plattform = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Aktualisiert = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Geraete", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Geraete_KontoId",
                schema: "push",
                table: "Geraete",
                column: "KontoId");

            migrationBuilder.CreateIndex(
                name: "IX_Geraete_SitzungId",
                schema: "push",
                table: "Geraete",
                column: "SitzungId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Geraete",
                schema: "push");
        }
    }
}
