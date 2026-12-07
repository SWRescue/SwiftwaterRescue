using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Plattform.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Katalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "plattform");

            migrationBuilder.CreateTable(
                name: "Mandanten",
                schema: "plattform",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kennung = table.Column<string>(type: "varchar(40)", unicode: false, maxLength: 40, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    EigeneVerbindung = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    ErstelltAm = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Mandanten", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Mandanten_Kennung",
                schema: "plattform",
                table: "Mandanten",
                column: "Kennung",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Mandanten",
                schema: "plattform");
        }
    }
}
