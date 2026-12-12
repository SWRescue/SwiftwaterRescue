using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Lage.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Schwallvorgabe : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SchwallVorgabe",
                schema: "lage",
                table: "Einstellungen",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SchwallVorgabe",
                schema: "lage",
                table: "Einstellungen");
        }
    }
}
