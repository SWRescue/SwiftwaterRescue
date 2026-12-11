using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Plattform.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Versionswechsel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LetzteVersion",
                schema: "plattform",
                table: "Mandanten",
                type: "varchar(100)",
                unicode: false,
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LetzteVersion",
                schema: "plattform",
                table: "Mandanten");
        }
    }
}
