using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Organisation.Infrastructure.Persistenz.Applog.Migrationen
{
    /// <inheritdoc />
    public partial class Applog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "applog");

            migrationBuilder.CreateTable(
                name: "Eintraege",
                schema: "applog",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Stufe = table.Column<int>(type: "int", nullable: false),
                    Bereich = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Text = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Eintraege", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Eintraege_TenantId",
                schema: "applog",
                table: "Eintraege",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Eintraege_TenantId_Zeit",
                schema: "applog",
                table: "Eintraege",
                columns: new[] { "TenantId", "Zeit" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Eintraege",
                schema: "applog");
        }
    }
}
