using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class FahrtStatistik : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "FahrtMeter",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<int>(
                name: "Fahrten",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FahrtMeter",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "Fahrten",
                schema: "einsatz",
                table: "Teilnahmen");
        }
    }
}
