using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Identitaet.Infrastructure.Persistenz.Organisation.Migrationen
{
    /// <inheritdoc />
    public partial class Rollen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "berechtigung");

            migrationBuilder.CreateTable(
                name: "Rollen",
                schema: "berechtigung",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IstSystemadministrator = table.Column<bool>(type: "bit", nullable: false),
                    Vorausgewaehlt = table.Column<bool>(type: "bit", nullable: false),
                    Rechte = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Rollen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Zuweisungen",
                schema: "berechtigung",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RolleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Zuweisungen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Zuweisungen_Rollen_RolleId",
                        column: x => x.RolleId,
                        principalSchema: "berechtigung",
                        principalTable: "Rollen",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Rollen_TenantId",
                schema: "berechtigung",
                table: "Rollen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Rollen_TenantId_IstSystemadministrator",
                schema: "berechtigung",
                table: "Rollen",
                columns: new[] { "TenantId", "IstSystemadministrator" },
                unique: true,
                filter: "[IstSystemadministrator] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Zuweisungen_RolleId",
                schema: "berechtigung",
                table: "Zuweisungen",
                column: "RolleId");

            migrationBuilder.CreateIndex(
                name: "IX_Zuweisungen_TenantId",
                schema: "berechtigung",
                table: "Zuweisungen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Zuweisungen_TenantId_KontoId_RolleId",
                schema: "berechtigung",
                table: "Zuweisungen",
                columns: new[] { "TenantId", "KontoId", "RolleId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Zuweisungen",
                schema: "berechtigung");

            migrationBuilder.DropTable(
                name: "Rollen",
                schema: "berechtigung");
        }
    }
}
