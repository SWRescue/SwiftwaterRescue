using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Identitaet.Infrastructure.Persistenz.Organisation.Migrationen
{
    /// <inheritdoc />
    public partial class Aufgebot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AlleGruppen",
                schema: "berechtigung",
                table: "Rollen",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "AufbietbareGruppen",
                schema: "berechtigung",
                table: "Rollen",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AlleGruppen",
                schema: "berechtigung",
                table: "Rollen");

            migrationBuilder.DropColumn(
                name: "AufbietbareGruppen",
                schema: "berechtigung",
                table: "Rollen");
        }
    }
}
