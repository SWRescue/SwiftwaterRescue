using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz.Migrationen
{
    /// <inheritdoc />
    public partial class Teilnahmestatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "Eta",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EtaQuelle",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FolgezielId",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Folgezielart",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "RoutingBreite",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "RoutingLaenge",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RoutingZeit",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "StatusSeit",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StatusVorher",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "Tempo",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ZielBreite",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ZielId",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "ZielLaenge",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ZielName",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Zielart",
                schema: "einsatz",
                table: "Teilnahmen",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Eta",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "EtaQuelle",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "FolgezielId",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "Folgezielart",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "RoutingBreite",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "RoutingLaenge",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "RoutingZeit",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "StatusSeit",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "StatusVorher",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "Tempo",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "ZielBreite",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "ZielId",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "ZielLaenge",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "ZielName",
                schema: "einsatz",
                table: "Teilnahmen");

            migrationBuilder.DropColumn(
                name: "Zielart",
                schema: "einsatz",
                table: "Teilnahmen");
        }
    }
}
