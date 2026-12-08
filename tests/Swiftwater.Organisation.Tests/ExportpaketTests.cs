using System.IO.Compression;
using System.Text;
using Swiftwater.Organisation.Application.Datenschutz;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Tests;

public sealed class ExportpaketTests
{
    private static readonly Exporttabelle Spuren = new(
        "Einsaetze",
        "Spurpunkte",
        ["Id", "Name", "Breite", "Laenge", "Zeit"],
        [
            [1L, "Muster; \"Max\"", 47.05, 8.3, new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero)],
            [2L, null, null, null, null],
        ]);

    [Fact]
    public void Csv_mit_Strichpunkt_BOM_und_Anfuehrungszeichen()
    {
        var csv = Exportpaket.Csv(Spuren);
        Assert.Equal(Encoding.UTF8.GetPreamble(), csv[..3]);
        var zeilen = Encoding.UTF8.GetString(csv[3..]).Split("\r\n");
        Assert.Equal("Id;Name;Breite;Laenge;Zeit", zeilen[0]);
        Assert.Equal("1;\"Muster; \"\"Max\"\"\";47.05;8.3;2026-05-01T10:00:00.0000000+00:00", zeilen[1]);
        Assert.Equal("2;;;;", zeilen[2]);
    }

    [Fact]
    public void GeoJson_nur_mit_Standort()
    {
        var geo = Exportpaket.GeoJson([Spuren, new Exporttabelle("X", "Ohne", ["Id"], [[1]])]);
        var features = geo["features"]!.AsArray();
        Assert.Single(features);
        Assert.Equal(8.3, features[0]!["geometry"]!["coordinates"]![0]!.GetValue<double>());
        Assert.Equal("Spurpunkte", features[0]!["properties"]!["tabelle"]!.GetValue<string>());
    }

    [Fact]
    public void Zip_mit_Tabellen_Dateien_und_Uebersicht()
    {
        var zip = Exportpaket.Zip([Spuren], [new Exportdatei("dateien/a.png", [1, 2])], new { art = "test" }, standorte: true);
        using var archiv = new ZipArchive(new MemoryStream(zip));
        Assert.Equal(
            ["uebersicht.json", "Einsaetze/Spurpunkte.json", "Einsaetze/Spurpunkte.csv", "standorte.geojson", "dateien/a.png"],
            archiv.Entries.Select(e => e.FullName));
    }

    [Theory]
    [InlineData("Rettung See", "Rettung_See")]
    [InlineData("../x", "___x")]
    public void Dateiname_ohne_Sonderzeichen(string ein, string aus) => Assert.Equal(aus, Exportpaket.Dateiname(ein));
}
