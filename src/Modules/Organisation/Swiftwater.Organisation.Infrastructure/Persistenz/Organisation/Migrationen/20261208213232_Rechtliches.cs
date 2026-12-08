using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Organisation.Infrastructure.Persistenz.Organisation.Migrationen
{
    /// <inheritdoc />
    public partial class Rechtliches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Rechtliches",
                schema: "organisation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Adresse = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Kontakt = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Verantwortlich = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Datenschutzkontakt = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Hosting = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ZusatzImpressum = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true),
                    ZusatzDatenschutz = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: true),
                    Logo = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Geaendert = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Rechtliches", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Rechtliches_TenantId",
                schema: "organisation",
                table: "Rechtliches",
                column: "TenantId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Rechtliches",
                schema: "organisation");
        }
    }
}
