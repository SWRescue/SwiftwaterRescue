using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Uebungsleitung : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PlanungId",
                schema: "einsatz",
                table: "Einsaetze",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Uebungsleitung",
                schema: "einsatz",
                table: "Einsaetze",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.CreateIndex(
                name: "IX_Einsaetze_PlanungId",
                schema: "einsatz",
                table: "Einsaetze",
                column: "PlanungId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Einsaetze_PlanungId",
                schema: "einsatz",
                table: "Einsaetze");

            migrationBuilder.DropColumn(
                name: "PlanungId",
                schema: "einsatz",
                table: "Einsaetze");

            migrationBuilder.DropColumn(
                name: "Uebungsleitung",
                schema: "einsatz",
                table: "Einsaetze");
        }
    }
}
