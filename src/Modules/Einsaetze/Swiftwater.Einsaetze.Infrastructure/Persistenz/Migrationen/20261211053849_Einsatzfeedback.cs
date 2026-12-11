using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Einsatzfeedback : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "FeedbackAn",
                schema: "einsatz",
                table: "Revieweinrichtungen",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "FeedbackAnonym",
                schema: "einsatz",
                table: "Revieweinrichtungen",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "FeedbackEinleitung",
                schema: "einsatz",
                table: "Revieweinrichtungen",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "FeedbackFelderJson",
                schema: "einsatz",
                table: "Revieweinrichtungen",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<int>(
                name: "FeedbackSeq",
                schema: "einsatz",
                table: "Revieweinrichtungen",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "FeedbackTage",
                schema: "einsatz",
                table: "Revieweinrichtungen",
                type: "int",
                nullable: false,
                defaultValue: 7);

            migrationBuilder.AddColumn<string>(
                name: "FeedbackTypenJson",
                schema: "einsatz",
                table: "Revieweinrichtungen",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.CreateTable(
                name: "Feedbackanfragen",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Erstellt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ErstelltVon = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Bis = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Mitteilung = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    GefragteJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Geschlossen = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Erinnert = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Feedbackanfragen", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Feedbackanfragen_Einsaetze_EinsatzId",
                        column: x => x.EinsatzId,
                        principalSchema: "einsatz",
                        principalTable: "Einsaetze",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Feedbackantworten",
                schema: "einsatz",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EinsatzId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    KontoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    WerteJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Erstellt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Geaendert = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Feedbackantworten", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Feedbackantworten_Einsaetze_EinsatzId",
                        column: x => x.EinsatzId,
                        principalSchema: "einsatz",
                        principalTable: "Einsaetze",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Feedbackanfragen_EinsatzId",
                schema: "einsatz",
                table: "Feedbackanfragen",
                column: "EinsatzId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Feedbackanfragen_TenantId",
                schema: "einsatz",
                table: "Feedbackanfragen",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Feedbackantworten_EinsatzId_KontoId",
                schema: "einsatz",
                table: "Feedbackantworten",
                columns: new[] { "EinsatzId", "KontoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Feedbackantworten_TenantId",
                schema: "einsatz",
                table: "Feedbackantworten",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Feedbackanfragen",
                schema: "einsatz");

            migrationBuilder.DropTable(
                name: "Feedbackantworten",
                schema: "einsatz");

            migrationBuilder.DropColumn(
                name: "FeedbackAn",
                schema: "einsatz",
                table: "Revieweinrichtungen");

            migrationBuilder.DropColumn(
                name: "FeedbackAnonym",
                schema: "einsatz",
                table: "Revieweinrichtungen");

            migrationBuilder.DropColumn(
                name: "FeedbackEinleitung",
                schema: "einsatz",
                table: "Revieweinrichtungen");

            migrationBuilder.DropColumn(
                name: "FeedbackFelderJson",
                schema: "einsatz",
                table: "Revieweinrichtungen");

            migrationBuilder.DropColumn(
                name: "FeedbackSeq",
                schema: "einsatz",
                table: "Revieweinrichtungen");

            migrationBuilder.DropColumn(
                name: "FeedbackTage",
                schema: "einsatz",
                table: "Revieweinrichtungen");

            migrationBuilder.DropColumn(
                name: "FeedbackTypenJson",
                schema: "einsatz",
                table: "Revieweinrichtungen");
        }
    }
}
