using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Organisation.Infrastructure.Persistenz.Organisation.Migrationen
{
    /// <inheritdoc />
    public partial class Einsatzsicherungen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Einsatzsicherungen",
                schema: "organisation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Erstellt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Daten = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    Groesse = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Einsatzsicherungen", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Einsatzsicherungen_EinsatzId",
                schema: "organisation",
                table: "Einsatzsicherungen",
                column: "EinsatzId");

            migrationBuilder.CreateIndex(
                name: "IX_Einsatzsicherungen_TenantId",
                schema: "organisation",
                table: "Einsatzsicherungen",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Einsatzsicherungen",
                schema: "organisation");
        }
    }
}
