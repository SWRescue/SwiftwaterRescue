using System.Text;
using Swiftwater.Dokumente.Domain;
using Swiftwater.Dokumente.Infrastructure.Dienste;

namespace Swiftwater.Dokumente.Tests;

public sealed class DokumenteTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static readonly IReadOnlyList<string> AlleTypen = [.. Dateipruefung.Katalog.Select(t => t.Code)];

    private static Ordner Ordner(Guid? eltern, Zugriff lesen, Zugriff? redaktion = null) =>
        Domain.Ordner.Neu(eltern, "Ordner", lesen, redaktion ?? Zugriff.Niemand, Zugriff.Niemand, false, 0).Wert;

    private static Leser Person(Guid? gruppe = null, bool verwalten = false) =>
        new(Guid.NewGuid(), gruppe is { } g ? [g] : [], [], verwalten);

    [Fact]
    public void Lesen_verlangt_den_ganzen_Pfad_Redaktion_wird_vererbt()
    {
        var gruppe = Guid.NewGuid();
        var oben = Ordner(null, new Zugriff(false, [gruppe], []), new Zugriff(false, [gruppe], []));
        var unten = Ordner(oben.Id, Zugriff.Jede);
        var baum = new Ablagebaum([oben, unten]);

        var mitglied = Person(gruppe);
        var andere = Person();
        Assert.True(baum.Lesen(unten.Id, mitglied));
        Assert.False(baum.Lesen(unten.Id, andere));
        Assert.True(baum.Lesen(unten.Id, Person(verwalten: true)));
        Assert.True(baum.Redigieren(unten.Id, mitglied));
        Assert.False(baum.Redigieren(unten.Id, andere));
        Assert.True(baum.Eingeschraenkt(unten.Id));
    }

    [Fact]
    public void Ordner_nicht_in_den_eigenen_Teilbaum_verschieben()
    {
        var oben = Ordner(null, Zugriff.Jede);
        var unten = Ordner(oben.Id, Zugriff.Jede);
        var daneben = Ordner(null, Zugriff.Jede);
        var baum = new Ablagebaum([oben, unten, daneben]);

        Assert.False(baum.DarfVerschieben(oben.Id, unten.Id));
        Assert.False(baum.DarfVerschieben(oben.Id, oben.Id));
        Assert.True(baum.DarfVerschieben(unten.Id, daneben.Id));
        Assert.True(baum.DarfVerschieben(unten.Id, null));
    }

    [Fact]
    public void Dateipruefung_erkennt_Inhalt_und_verbietet_aktive_Dateien()
    {
        var pdf = Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj\n");
        Assert.Equal("application/pdf", Dateipruefung.Pruefen("plan.pdf", pdf, AlleTypen, []).Wert);
        Assert.False(Dateipruefung.Pruefen("plan.pdf", Encoding.ASCII.GetBytes("kein pdf"), AlleTypen, []).IstErfolg);
        Assert.False(Dateipruefung.Pruefen("seite.html", Encoding.ASCII.GetBytes("<html>"), AlleTypen, ["html"]).IstErfolg);
        Assert.False(Dateipruefung.Pruefen("bild.svg", Encoding.ASCII.GetBytes("<svg>"), AlleTypen, ["svg"]).IstErfolg);
        Assert.False(Dateipruefung.Pruefen("tool.pdf", [0x4D, 0x5A, 0x90, 0x00], AlleTypen, []).IstErfolg);
        Assert.False(Dateipruefung.Pruefen("notiz.txt", Encoding.UTF8.GetBytes("<script>alert(1)</script>"), AlleTypen, []).IstErfolg);
        Assert.Equal("text/plain", Dateipruefung.Pruefen("notiz.txt", Encoding.UTF8.GetBytes("Treffpunkt Brücke"), AlleTypen, []).Wert);
        Assert.False(Dateipruefung.Pruefen("plan.pdf", pdf, ["bild"], []).IstErfolg);
        Assert.Equal("application/octet-stream", Dateipruefung.Pruefen("karte.dwg", [0x41, 0x43, 0x31, 0x30], AlleTypen, ["dwg"]).Wert);
    }

    [Fact]
    public void Dateiname_ohne_Pfad_und_Steuerzeichen()
    {
        Assert.Equal("plan.pdf", Dateipruefung.Dateiname("../../etc/plan.pdf"));
        Assert.Equal("plan.pdf", Dateipruefung.Dateiname("C:\\temp\\plan.pdf"));
        Assert.Equal("datei", Dateipruefung.Dateiname("  "));
    }

    [Fact]
    public void Jpeg_ohne_Exif_Bilddaten_unveraendert()
    {
        byte[] exif = [0xFF, 0xE1, 0x00, 0x08, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0x00, 0x00];
        byte[] jfif = [0xFF, 0xE0, 0x00, 0x04, 0x4A, 0x46];
        byte[] kommentar = [0xFF, 0xFE, 0x00, 0x05, (byte)'G', (byte)'P', (byte)'S'];
        byte[] bild = [0xFF, 0xDA, 0x00, 0x02, 0x11, 0x22, 0x33, 0xFF, 0xD9];
        byte[] ein = [0xFF, 0xD8, .. jfif, .. exif, .. kommentar, .. bild];

        var aus = Jpeg.Bereinigen(ein);
        Assert.Equal([0xFF, 0xD8, .. jfif, .. bild], aus);
        Assert.Null(Jpeg.Bereinigen(Encoding.ASCII.GetBytes("kein Bild")));
        Assert.Null(Jpeg.Bereinigen([0xFF, 0xD8, 0xFF, 0xE1, 0x00, 0x40]));
    }

    [Fact]
    public void Externe_Abrufe_je_Stunde_begrenzt_und_nach_Ruecknahme_gesperrt()
    {
        var f = Externfreigabe.Neu(Guid.NewGuid(), Guid.NewGuid(), new string('a', 64), true, 2, Guid.NewGuid(), Jetzt).Wert;
        Assert.True(f.Abrufen(Jetzt));
        Assert.True(f.Abrufen(Jetzt.AddMinutes(10)));
        Assert.False(f.Abrufen(Jetzt.AddMinutes(20)));
        Assert.True(f.Abrufen(Jetzt.AddMinutes(70)));
        f.Zuruecknehmen(Jetzt.AddMinutes(80));
        Assert.False(f.Gueltig);
    }

    [Fact]
    public void Wesentliche_Aenderung_verlangt_neue_Bestaetigung()
    {
        var w = new Eintragswerte("Merkblatt", string.Empty, [], null, true, [], [], "Text", null, false,
            new Bestaetigung(Bestaetigung.Alle, Zugriff.Niemand, 7, true));
        var d = Dokument.Neu(Guid.NewGuid(), Dokument.Seite, w, Guid.NewGuid(), Jetzt).Wert;
        var erste = d.BestaetigungsVersion;
        Assert.True(d.Bestaetigt(erste));
        Assert.Equal(Jetzt.AddDays(7), d.Frist);

        d.NeueVersion(false, Guid.NewGuid(), Jetzt.AddDays(1));
        Assert.True(d.Bestaetigt(erste));

        d.NeueVersion(true, Guid.NewGuid(), Jetzt.AddDays(2));
        Assert.False(d.Bestaetigt(erste));
        Assert.Equal(Jetzt.AddDays(9), d.Frist);
    }

    [Fact]
    public void Suchtreffer_mit_Seite_und_Ausschnitt()
    {
        var t = Dateitext.Neu(Guid.NewGuid(), Guid.NewGuid(), ["Einleitung", "Die Wurfsackleine misst 20 m."]);
        var treffer = t.Finden("wurfsack");
        Assert.NotNull(treffer);
        Assert.Equal(2, treffer.Value.Seite);
        Assert.Contains("Wurfsackleine", treffer.Value.Ausschnitt, StringComparison.Ordinal);
    }

    [Fact]
    public void Textauszug_liest_Textdateien_und_ignoriert_Bilder()
    {
        var a = new Textauszug();
        Assert.Equal(["Hallo"], a.Seiten(Encoding.UTF8.GetBytes("Hallo"), "text/plain"));
        Assert.Empty(a.Seiten([0xFF, 0xD8], "image/jpeg"));
    }
}
