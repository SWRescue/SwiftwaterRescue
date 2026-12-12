using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Umwelt.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Pegelwarnung : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Vorgaben der Warnung (PA-19) auch für bestehende Einstellungen
            migrationBuilder.AddColumn<int>(
                name: "AnstiegCm",
                schema: "umwelt",
                table: "Einstellungen",
                type: "int",
                nullable: false,
                defaultValue: 10);

            migrationBuilder.AddColumn<int>(
                name: "AnstiegProzent",
                schema: "umwelt",
                table: "Einstellungen",
                type: "int",
                nullable: false,
                defaultValue: 20);

            migrationBuilder.AddColumn<int>(
                name: "FlussaufwaertsKm",
                schema: "umwelt",
                table: "Einstellungen",
                type: "int",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.AddColumn<bool>(
                name: "GefahrenstufeWarnen",
                schema: "umwelt",
                table: "Einstellungen",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "WarnungAn",
                schema: "umwelt",
                table: "Einstellungen",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "ZeitfensterMin",
                schema: "umwelt",
                table: "Einstellungen",
                type: "int",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.CreateTable(
                name: "Pegelueberwachungen",
                schema: "umwelt",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Geprueft = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Zustand = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Pegelueberwachungen", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Pegelueberwachungen_EinsatzId",
                schema: "umwelt",
                table: "Pegelueberwachungen",
                column: "EinsatzId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Pegelueberwachungen_TenantId",
                schema: "umwelt",
                table: "Pegelueberwachungen",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Pegelueberwachungen",
                schema: "umwelt");

            migrationBuilder.DropColumn(
                name: "AnstiegCm",
                schema: "umwelt",
                table: "Einstellungen");

            migrationBuilder.DropColumn(
                name: "AnstiegProzent",
                schema: "umwelt",
                table: "Einstellungen");

            migrationBuilder.DropColumn(
                name: "FlussaufwaertsKm",
                schema: "umwelt",
                table: "Einstellungen");

            migrationBuilder.DropColumn(
                name: "GefahrenstufeWarnen",
                schema: "umwelt",
                table: "Einstellungen");

            migrationBuilder.DropColumn(
                name: "WarnungAn",
                schema: "umwelt",
                table: "Einstellungen");

            migrationBuilder.DropColumn(
                name: "ZeitfensterMin",
                schema: "umwelt",
                table: "Einstellungen");
        }
    }
}
