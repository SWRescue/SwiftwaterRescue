using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Identitaet.Infrastructure.Persistenz.Katalog.Migrationen
{
    /// <inheritdoc />
    public partial class Direktanruf : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "TelefonAnrufen",
                schema: "identitaet",
                table: "Richtlinien",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "TelefonAnzeigen",
                schema: "identitaet",
                table: "Richtlinien",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "TelefonNurLeitung",
                schema: "identitaet",
                table: "Richtlinien",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "TelefonSelbst",
                schema: "identitaet",
                table: "Richtlinien",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Telefon",
                schema: "identitaet",
                table: "Mitgliedschaften",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TelefonAnrufen",
                schema: "identitaet",
                table: "Richtlinien");

            migrationBuilder.DropColumn(
                name: "TelefonAnzeigen",
                schema: "identitaet",
                table: "Richtlinien");

            migrationBuilder.DropColumn(
                name: "TelefonNurLeitung",
                schema: "identitaet",
                table: "Richtlinien");

            migrationBuilder.DropColumn(
                name: "TelefonSelbst",
                schema: "identitaet",
                table: "Richtlinien");

            migrationBuilder.DropColumn(
                name: "Telefon",
                schema: "identitaet",
                table: "Mitgliedschaften");
        }
    }
}
