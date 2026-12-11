using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class OeffentlicheAnsicht : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OeffentlicheLinks",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PlanungId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Titel = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    TokenHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    TokenGeschuetzt = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Anonym = table.Column<bool>(type: "bit", nullable: false),
                    Log = table.Column<bool>(type: "bit", nullable: false),
                    Erstellt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OeffentlicheLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OeffentlicheLinks_Einsaetze_EinsatzId",
                        column: x => x.EinsatzId,
                        principalSchema: "einsatz",
                        principalTable: "Einsaetze",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OeffentlicheLinks_EinsatzId",
                schema: "einsatz",
                table: "OeffentlicheLinks",
                column: "EinsatzId");

            migrationBuilder.CreateIndex(
                name: "IX_OeffentlicheLinks_PlanungId",
                schema: "einsatz",
                table: "OeffentlicheLinks",
                column: "PlanungId");

            migrationBuilder.CreateIndex(
                name: "IX_OeffentlicheLinks_TenantId",
                schema: "einsatz",
                table: "OeffentlicheLinks",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_OeffentlicheLinks_TokenHash",
                schema: "einsatz",
                table: "OeffentlicheLinks",
                column: "TokenHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OeffentlicheLinks",
                schema: "einsatz");
        }
    }
}
