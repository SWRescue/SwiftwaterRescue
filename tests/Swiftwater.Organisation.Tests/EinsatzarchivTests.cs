using System.IO.Compression;
using System.Text;
using Swiftwater.Organisation.Application.Datenschutz;
using Swiftwater.Organisation.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Tests;

public sealed class EinsatzarchivTests
{
    private static readonly Guid Anna = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Beat = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly Einsatzarchivteile Teile = new(
        "Einsatz",
        "Einsatzkraft 1 meldet",
        new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero),
        false,
        new Dictionary<Guid, string> { [Anna] = "Einsatzkraft 1" },
        [KeyValuePair.Create("Anna Muster", "Einsatzkraft 1")],
        [new Exportdatei("dokumente/einsatzlog.csv", [1, 2, 3])]);

    private static readonly Exporttabelle Spuren = new(
        "Einsaetze",
        "Spurpunkte",
        ["Id", "KontoId", "Breite", "Laenge", "Zeit"],
        [
            [2L, Anna, 47.1, 8.4, new DateTimeOffset(2026, 5, 1, 10, 5, 0, TimeSpan.Zero)],
            [1L, Anna, 47.0, 8.3, new DateTimeOffset(2026, 5, 1, 10, 0, 0, TimeSpan.Zero)],
            [3L, Beat, 46.0, 7.0, new DateTimeOffset(2026, 5, 1, 10, 1, 0, TimeSpan.Zero)],
            [4L, Beat, null, null, null],
        ]);

    [Fact]
    public void Anonymisieren_ersetzt_Konten_Namen_und_leert_Freitexte()
    {
        var tabellen = new List<Exporttabelle>
        {
            new("Identitaet", "Konten", ["Id", "Anzeigename"], [[Anna, "Anna Muster"], [Beat, "Beat"]]),
            new("Einsaetze", "Feedbackantworten", ["Id", "KontoId"], [[1L, Anna]]),
            new("Einsaetze", "Rettlinge", ["Id", "Name", "Beschreibung", "ErfasstVon"], [[1L, "Bericht von Anna Muster", "rote Jacke", Anna.ToString()]]),
            new("Einsaetze", "Nachrichten", ["Id", "KontoId", "Empfaenger"], [[1L, Beat, $"[\"{Anna}\"]"]]),
        };

        var ergebnis = EinsatzarchivHandler.Anonymisieren(tabellen, Teile);

        Assert.DoesNotContain(ergebnis, t => t.Modul == "Identitaet");
        Assert.DoesNotContain(ergebnis, t => t.Name == "Feedbackantworten");
        var rettling = ergebnis.Single(t => t.Name == "Rettlinge").Zeilen[0];
        Assert.Equal("Bericht von Einsatzkraft 1", rettling[1]);
        Assert.Null(rettling[2]);
        Assert.Equal("Einsatzkraft 1", rettling[3]);
        var nachricht = ergebnis.Single(t => t.Name == "Nachrichten").Zeilen[0];
        Assert.Equal("Person 1", nachricht[1]);
        Assert.DoesNotContain(Anna.ToString(), (string)nachricht[2]!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Verweise_aus_anderen_Tabellen_ergaenzt()
    {
        var option = Guid.NewGuid();
        var tabellen = new List<Exporttabelle> { new("Einsatz", "Teilnahmen", ["Id", "KontoId", "EinrueckoptionId"], [[Guid.NewGuid(), Anna, option]]) };
        var alle = new List<Exporttabelle>
        {
            new("Identitaet", "Konten", ["Id", "Anzeigename"], [[Anna, "Anna Muster"], [Beat, "Beat"]]),
            new("Einsatzkonfiguration", "Einrueckoptionen", ["Id", "Name"], [[option.ToString(), "Boot"]]),
            new("Einsatz", "Teilnahmen", ["Id", "KontoId", "EinrueckoptionId"], [[Guid.NewGuid(), Beat, option]]),
            new("X", "OhneId", ["Name"], [["a"]]),
        };

        var ergebnis = EinsatzarchivHandler.MitVerweisen(tabellen, alle);

        Assert.Equal(["Einsatz/Teilnahmen", "Einsatzkonfiguration/Einrueckoptionen", "Identitaet/Konten"], ergebnis.Select(t => $"{t.Modul}/{t.Name}"));
        Assert.Equal(Anna, Assert.Single(ergebnis.Single(t => t.Name == "Konten").Zeilen)[0]);
        Assert.Single(ergebnis.Single(t => t.Name == "Teilnahmen").Zeilen);
        Assert.Equal("Boot", Assert.Single(ergebnis.Single(t => t.Name == "Einrueckoptionen").Zeilen)[1]);
    }

    [Fact]
    public void Gpx_mit_Spuren_je_Person_nach_Zeit()
    {
        var gpx = Encoding.UTF8.GetString(EinsatzarchivHandler.Gpx([Spuren, new Exporttabelle("X", "Ohne", ["Id"], [[1]])]));
        Assert.Equal(2, gpx.Split("<trk>").Length - 1);
        var erste = gpx.IndexOf("lat=\"47\"", StringComparison.Ordinal);
        var zweite = gpx.IndexOf("lat=\"47.1\"", StringComparison.Ordinal);
        Assert.True(erste >= 0 && zweite > erste, "Punkte nach Zeit geordnet");
        Assert.Contains("<time>2026-05-01T10:00:00", gpx, StringComparison.Ordinal);
    }

    [Fact]
    public void Sicherung_wird_wieder_gelesen()
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            Schreiben(zip, "Einsaetze/Rettlinge.json", "[{\"Id\":1,\"Name\":\"Hans\",\"Gerettet\":true,\"Breite\":47.5,\"Notiz\":null}]");
            Schreiben(zip, "Einsaetze/Rettlinge.csv", "Id;Name");
            Schreiben(zip, "Einsaetze/Fotos/1.jpg", "bild");
            Schreiben(zip, "beschreibung.json", "{}");
        }

        var (tabellen, dateien) = EinsatzarchivHandler.AusSicherung(ms.ToArray());

        var t = Assert.Single(tabellen);
        Assert.Equal(("Einsaetze", "Rettlinge"), (t.Modul, t.Name));
        Assert.Equal(["Id", "Name", "Gerettet", "Breite", "Notiz"], t.Spalten);
        Assert.Equal([1L, "Hans", true, 47.5, null], t.Zeilen[0]);
        Assert.Equal("Einsaetze/Fotos/1.jpg", Assert.Single(dateien).Pfad);
    }

    [Fact]
    public void Archiv_mit_Beschreibung_Pruefsummen_und_Dokumenten()
    {
        var zip = EinsatzarchivHandler.Bauen([Spuren], [], Teile, Guid.NewGuid(), Archivquellen.Aktuell, false, DateTimeOffset.UnixEpoch);
        using var archiv = new ZipArchive(new MemoryStream(zip));
        var namen = archiv.Entries.Select(e => e.FullName).ToList();
        Assert.Equal("beschreibung.json", namen[0]);
        Assert.Contains("daten/Einsaetze/Spurpunkte.json", namen);
        Assert.Contains("daten/Einsaetze/Spurpunkte.csv", namen);
        Assert.Contains("dokumente/einsatzlog.csv", namen);
        Assert.Contains("standorte/standorte.gpx", namen);
        using var r = new StreamReader(archiv.GetEntry("pruefsummen.sha256")!.Open());
        Assert.Contains("039058c6f2c0cb492c533b0a4d14ef77cc0f78abccced5287d84a1a2011cfb81  dokumente/einsatzlog.csv", r.ReadToEnd(), StringComparison.Ordinal);
    }

    private static void Schreiben(ZipArchive zip, string pfad, string inhalt)
    {
        using var s = zip.CreateEntry(pfad).Open();
        s.Write(Encoding.UTF8.GetBytes(inhalt));
    }
}
