using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Einsatzkonfiguration.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class LoeschenEndgueltig : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Geloescht",
                schema: "einsatzkonfiguration",
                table: "Spezialrollen",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "Geloescht",
                schema: "einsatzkonfiguration",
                table: "Einrueckoptionen",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Geloescht",
                schema: "einsatzkonfiguration",
                table: "Spezialrollen");

            migrationBuilder.DropColumn(
                name: "Geloescht",
                schema: "einsatzkonfiguration",
                table: "Einrueckoptionen");
        }
    }
}
