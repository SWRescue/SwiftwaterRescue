using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Verbund : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Verbuende",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Schluessel = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Gastgeber = table.Column<bool>(type: "bit", nullable: false),
                    GastgeberPartnerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GastgeberName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Beendet = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Beteiligte = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Partner = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Verbuende", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Verbuende_Einsaetze_EinsatzId",
                        column: x => x.EinsatzId,
                        principalSchema: "einsatz",
                        principalTable: "Einsaetze",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Verbundnachrichten",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kennung = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Organisation = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Text = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Zeit = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Verbundnachrichten", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Verbundnachrichten_Einsaetze_EinsatzId",
                        column: x => x.EinsatzId,
                        principalSchema: "einsatz",
                        principalTable: "Einsaetze",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Verbuende_EinsatzId",
                schema: "einsatz",
                table: "Verbuende",
                column: "EinsatzId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Verbuende_Schluessel",
                schema: "einsatz",
                table: "Verbuende",
                column: "Schluessel");

            migrationBuilder.CreateIndex(
                name: "IX_Verbuende_TenantId",
                schema: "einsatz",
                table: "Verbuende",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Verbundnachrichten_EinsatzId_Kennung",
                schema: "einsatz",
                table: "Verbundnachrichten",
                columns: new[] { "EinsatzId", "Kennung" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Verbundnachrichten_KontoId",
                schema: "einsatz",
                table: "Verbundnachrichten",
                column: "KontoId");

            migrationBuilder.CreateIndex(
                name: "IX_Verbundnachrichten_TenantId",
                schema: "einsatz",
                table: "Verbundnachrichten",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Verbuende",
                schema: "einsatz");

            migrationBuilder.DropTable(
                name: "Verbundnachrichten",
                schema: "einsatz");
        }
    }
}
