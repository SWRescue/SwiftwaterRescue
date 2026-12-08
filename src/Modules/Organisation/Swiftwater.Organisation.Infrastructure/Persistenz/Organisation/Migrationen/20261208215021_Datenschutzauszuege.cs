using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Organisation.Infrastructure.Persistenz.Organisation.Migrationen
{
    /// <inheritdoc />
    public partial class Datenschutzauszuege : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Datenschutzauszuege",
                schema: "organisation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Art = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Format = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Dateien = table.Column<bool>(type: "bit", nullable: false),
                    ErstelltVon = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ErstelltVonName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Betroffen = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BetroffenName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Datenschutzauszuege", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Datenschutzauszuege_TenantId",
                schema: "organisation",
                table: "Datenschutzauszuege",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Datenschutzauszuege_Zeit",
                schema: "organisation",
                table: "Datenschutzauszuege",
                column: "Zeit");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Datenschutzauszuege",
                schema: "organisation");
        }
    }
}
