using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Planungen.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class GemeinsameUebungen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Partner",
                schema: "planungen",
                table: "Planungen",
                type: "nvarchar(max)",
                maxLength: 20000,
                nullable: false,
                defaultValue: "[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Partner",
                schema: "planungen",
                table: "Planungen");
        }
    }
}
