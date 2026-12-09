using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Review : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Reviewbilder",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FeldId = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Beschriftung = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Daten = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    Typ = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Breite = table.Column<int>(type: "int", nullable: false),
                    Hoehe = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reviewbilder", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Reviewbilder_Einsaetze_EinsatzId",
                        column: x => x.EinsatzId,
                        principalSchema: "einsatz",
                        principalTable: "Einsaetze",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Revieweinrichtungen",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Titel = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Organisation = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Logo = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    FelderJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Seq = table.Column<int>(type: "int", nullable: false),
                    Abschnitte = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Downloads = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Revieweinrichtungen", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Reviews",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WerteJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Geaendert = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    GeaendertVon = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Freigegeben = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FreigegebenVon = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Reviews_Einsaetze_EinsatzId",
                        column: x => x.EinsatzId,
                        principalSchema: "einsatz",
                        principalTable: "Einsaetze",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Reviewsicherungen",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Pdf = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    Erstellt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reviewsicherungen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Reviewsicherungen_Einsaetze_EinsatzId",
                        column: x => x.EinsatzId,
                        principalSchema: "einsatz",
                        principalTable: "Einsaetze",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Reviewbilder_EinsatzId",
                schema: "einsatz",
                table: "Reviewbilder",
                column: "EinsatzId");

            migrationBuilder.CreateIndex(
                name: "IX_Reviewbilder_TenantId",
                schema: "einsatz",
                table: "Reviewbilder",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Revieweinrichtungen_TenantId",
                schema: "einsatz",
                table: "Revieweinrichtungen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_EinsatzId",
                schema: "einsatz",
                table: "Reviews",
                column: "EinsatzId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_TenantId",
                schema: "einsatz",
                table: "Reviews",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Reviewsicherungen_EinsatzId",
                schema: "einsatz",
                table: "Reviewsicherungen",
                column: "EinsatzId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reviewsicherungen_TenantId",
                schema: "einsatz",
                table: "Reviewsicherungen",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Reviewbilder",
                schema: "einsatz");

            migrationBuilder.DropTable(
                name: "Revieweinrichtungen",
                schema: "einsatz");

            migrationBuilder.DropTable(
                name: "Reviews",
                schema: "einsatz");

            migrationBuilder.DropTable(
                name: "Reviewsicherungen",
                schema: "einsatz");
        }
    }
}
