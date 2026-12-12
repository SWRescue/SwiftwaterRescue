using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Checklisten.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Fahrzeuglisten : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Laeufe_TenantId_EinsatzId_KontoId_ChecklisteId",
                schema: "checklisten",
                table: "Laeufe");

            migrationBuilder.AddColumn<Guid>(
                name: "FahrzeugId",
                schema: "checklisten",
                table: "Maengel",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FahrzeugmangelId",
                schema: "checklisten",
                table: "Maengel",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FahrzeugId",
                schema: "checklisten",
                table: "Laeufe",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Fahrzeugarten",
                schema: "checklisten",
                table: "Checklisten",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<string>(
                name: "Gruppen",
                schema: "checklisten",
                table: "Checklisten",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<int>(
                name: "IntervallTage",
                schema: "checklisten",
                table: "Checklisten",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Laeufe_TenantId_EinsatzId_KontoId_ChecklisteId_FahrzeugId",
                schema: "checklisten",
                table: "Laeufe",
                columns: new[] { "TenantId", "EinsatzId", "KontoId", "ChecklisteId", "FahrzeugId" },
                unique: true,
                filter: "[EinsatzId] <> '00000000-0000-0000-0000-000000000000'");

            migrationBuilder.CreateIndex(
                name: "IX_Laeufe_TenantId_FahrzeugId",
                schema: "checklisten",
                table: "Laeufe",
                columns: new[] { "TenantId", "FahrzeugId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Laeufe_TenantId_EinsatzId_KontoId_ChecklisteId_FahrzeugId",
                schema: "checklisten",
                table: "Laeufe");

            migrationBuilder.DropIndex(
                name: "IX_Laeufe_TenantId_FahrzeugId",
                schema: "checklisten",
                table: "Laeufe");

            migrationBuilder.DropColumn(
                name: "FahrzeugId",
                schema: "checklisten",
                table: "Maengel");

            migrationBuilder.DropColumn(
                name: "FahrzeugmangelId",
                schema: "checklisten",
                table: "Maengel");

            migrationBuilder.DropColumn(
                name: "FahrzeugId",
                schema: "checklisten",
                table: "Laeufe");

            migrationBuilder.DropColumn(
                name: "Fahrzeugarten",
                schema: "checklisten",
                table: "Checklisten");

            migrationBuilder.DropColumn(
                name: "Gruppen",
                schema: "checklisten",
                table: "Checklisten");

            migrationBuilder.DropColumn(
                name: "IntervallTage",
                schema: "checklisten",
                table: "Checklisten");

            migrationBuilder.CreateIndex(
                name: "IX_Laeufe_TenantId_EinsatzId_KontoId_ChecklisteId",
                schema: "checklisten",
                table: "Laeufe",
                columns: new[] { "TenantId", "EinsatzId", "KontoId", "ChecklisteId" },
                unique: true);
        }
    }
}
