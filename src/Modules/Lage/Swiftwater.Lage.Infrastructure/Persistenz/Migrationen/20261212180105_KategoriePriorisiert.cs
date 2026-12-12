using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Lage.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class KategoriePriorisiert : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Priorisiert",
                schema: "lage",
                table: "Kategorien",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Priorisiert",
                schema: "lage",
                table: "Kategorien");
        }
    }
}
