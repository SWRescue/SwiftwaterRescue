using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Einsatzkonfiguration.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Statusmeldungen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "einsatzkonfiguration",
                table: "Einstellungen",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Status",
                schema: "einsatzkonfiguration",
                table: "Einstellungen");
        }
    }
}
