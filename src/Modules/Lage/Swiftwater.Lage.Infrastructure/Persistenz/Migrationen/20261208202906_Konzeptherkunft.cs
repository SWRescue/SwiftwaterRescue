using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Lage.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Konzeptherkunft : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AuftragRolleId",
                schema: "lage",
                table: "Markierungen",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "KonzeptElementId",
                schema: "lage",
                table: "Markierungen",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "KonzeptId",
                schema: "lage",
                table: "Markierungen",
                type: "uniqueidentifier",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AuftragRolleId",
                schema: "lage",
                table: "Markierungen");

            migrationBuilder.DropColumn(
                name: "KonzeptElementId",
                schema: "lage",
                table: "Markierungen");

            migrationBuilder.DropColumn(
                name: "KonzeptId",
                schema: "lage",
                table: "Markierungen");
        }
    }
}
