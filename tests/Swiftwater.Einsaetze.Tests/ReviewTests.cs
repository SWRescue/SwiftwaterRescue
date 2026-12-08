using Swiftwater.Einsaetze.Application;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Tests;

/// <summary>Einrichtung, Werte, Zustand und Bilder des After Action Review (LO-13, LO-14).</summary>
public sealed class ReviewTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    [Fact]
    public void Standard_hat_Felder_und_Downloads_erst_nach_Freigabe()
    {
        var e = Revieweinrichtung.Standard();
        Assert.Equal(13, e.Felder.Count);
        Assert.Equal(13, e.Seq);
        Assert.True(e.Erlaubt(Reviewformate.Pdf, Reviewstatus.Freigegeben));
        Assert.False(e.Erlaubt(Reviewformate.Pdf, Reviewstatus.InArbeit));
        Assert.False(e.Erlaubt(Reviewformate.Pdf, null));
        Assert.True(e.Zeigt(Reviewabschnitte.Einsatzkraefte));
        Assert.False(e.Zeigt(Reviewabschnitte.Log));
    }

    [Fact]
    public void Setzen_vergibt_neue_Kennungen_und_prueft_Felder()
    {
        var e = Revieweinrichtung.Standard();
        var felder = e.Felder.Take(2).Append(new Reviewfeld(string.Empty, Reviewfeldarten.Auswahl, " Wetter ", null, ["Regen", "Regen", " Sonne "])).ToList();
        Assert.True(e.Setzen(" AAR ", null, null, felder, [Reviewabschnitte.Log], ["pdf:wip"]).IstErfolg);
        Assert.Equal("AAR", e.Titel);
        Assert.Equal("f14", e.Felder[2].Id);
        Assert.Equal(["Regen", "Sonne"], e.Felder[2].Optionen);
        Assert.Equal([Reviewabschnitte.Log], e.Abschnitte);
        Assert.True(e.Erlaubt(Reviewformate.Pdf, Reviewstatus.InArbeit));

        Assert.Equal("review.feld_unbekannt", e.Setzen("AAR", null, null, [new Reviewfeld("f99", Reviewfeldarten.Text, "X")], [], []).Fehler!.Code);
        Assert.Equal("review.feld_unbekannt", e.Setzen("AAR", null, null, [e.Felder[0], e.Felder[0]], [], []).Fehler!.Code);
        Assert.Equal("review.feld_ungueltig", e.Setzen("AAR", null, null, [new Reviewfeld(string.Empty, "video", "X")], [], []).Fehler!.Code);
        Assert.Equal("review.optionen_ungueltig", e.Setzen("AAR", null, null, [new Reviewfeld(string.Empty, Reviewfeldarten.Auswahl, "X", null, [" "])], [], []).Fehler!.Code);
        Assert.Equal("review.titel_ungueltig", e.Setzen(" ", null, null, [], [], []).Fehler!.Code);
        Assert.Equal("review.einstellung_ungueltig", e.Setzen("AAR", null, null, [], ["chat"], []).Fehler!.Code);
        Assert.Equal("review.logo_ungueltig", e.Setzen("AAR", null, "data:text/plain;base64,QQ==", [], [], []).Fehler!.Code);
        Assert.Equal("f14", e.Felder[2].Id);
    }

    [Fact]
    public void Speichern_prueft_Werte_je_Art_und_behaelt_entfernte_Felder()
    {
        Reviewfeld[] felder =
        [
            new("f1", Reviewfeldarten.Datum, "Datum"),
            new("f2", Reviewfeldarten.Uhrzeit, "Zeit"),
            new("f3", Reviewfeldarten.Zahl, "Anzahl"),
            new("f4", Reviewfeldarten.Auswahl, "Wetter", null, ["Regen"]),
            new("f5", Reviewfeldarten.JaNein, "Nachbesprechung"),
            new("f6", Reviewfeldarten.Text, "Kurz"),
        ];
        var r = Review.Neu(Guid.NewGuid(), Guid.NewGuid(), Jetzt);
        Assert.True(r.Speichern(new Dictionary<string, string?> { ["f1"] = "2026-12-01", ["f2"] = "22:15", ["f3"] = "2.5", ["f4"] = "Regen", ["f5"] = "1", ["alt"] = "x" }, felder, Guid.NewGuid(), Jetzt).IstErfolg);
        Assert.Equal(5, r.Werte.Count);
        Assert.False(r.Werte.ContainsKey("alt"));

        foreach (var (id, wert) in new[] { ("f1", "1.12.2026"), ("f2", "25:00"), ("f3", "NaN"), ("f4", "Schnee"), ("f5", "ja"), ("f6", "a\nb") })
        {
            Assert.Equal("review.wert_ungueltig", r.Speichern(new Dictionary<string, string?> { [id] = wert }, felder, Guid.NewGuid(), Jetzt).Fehler!.Code);
        }

        // Werte eines nicht mehr eingerichteten Feldes bleiben; ein leerer Wert entfernt
        Assert.True(r.Speichern(new Dictionary<string, string?> { ["f1"] = string.Empty }, felder[..1], Guid.NewGuid(), Jetzt).IstErfolg);
        Assert.False(r.Werte.ContainsKey("f1"));
        Assert.Equal("Regen", r.Werte["f4"]);
    }

    [Fact]
    public void Freigabe_schliesst_ab_und_nicht_relevant_wird_bei_Aenderung_wieder_in_Arbeit()
    {
        var von = Guid.NewGuid();
        var r = Review.Neu(Guid.NewGuid(), von, Jetzt);
        Assert.True(r.StatusSetzen(Reviewstatus.Freigegeben, von, Jetzt.AddHours(1)).IstErfolg);
        Assert.Equal(Jetzt.AddHours(1), r.Freigegeben);
        Assert.Equal("review.freigegeben", r.Speichern(new Dictionary<string, string?>(), [], von, Jetzt).Fehler!.Code);
        Assert.Equal("review.status_ungueltig", r.StatusSetzen(7, von, Jetzt).Fehler!.Code);

        Assert.True(r.StatusSetzen(Reviewstatus.NichtRelevant, von, Jetzt.AddHours(2)).IstErfolg);
        Assert.Null(r.Freigegeben);
        r.Beruehren(von, Jetzt.AddHours(3));
        Assert.Equal(Reviewstatus.InArbeit, r.Status);
    }

    [Fact]
    public void Zustand_fuer_Statistik()
    {
        var e = Einsatz.Starten(new EinsatzStart(Guid.NewGuid(), "Einsatz", "#1d7fd1", "Primaer", "Aare", Jetzt, Jetzt, Guid.NewGuid(), [], [], true, null)).Wert;
        e.Beenden(Guid.NewGuid(), Jetzt.AddHours(2));
        var r = Review.Neu(e.Id, Guid.NewGuid(), Jetzt);
        Assert.Equal(Reviewzustand.Keins, Reviewzustand.Von(e, null, false));
        Assert.Equal(Reviewzustand.InArbeit, Reviewzustand.Von(e, r, false));
        Assert.Equal(Reviewzustand.Gesichert, Reviewzustand.Von(e, r, true));

        // LO-15: nach der Anonymisierung ohne Freigabe kein Review mehr
        Assert.True(e.StufeVermerken(Anonymisierungsstufen.Anzeige).IstErfolg);
        Assert.Equal(Reviewzustand.Gesperrt, Reviewzustand.Von(e, r, false));
        Assert.True(r.StatusSetzen(Reviewstatus.Freigegeben, Guid.NewGuid(), Jetzt).IstErfolg);
        Assert.Equal(Reviewzustand.Freigegeben, Reviewzustand.Von(e, r, false));
    }

    [Fact]
    public void Bilder_nur_als_PNG_oder_JPEG_mit_kurzer_Beschriftung()
    {
        var bild = Reviewbild.Neu(Guid.NewGuid(), "f13", Png, " Fundort ");
        Assert.True(bild.IstErfolg);
        Assert.Equal("png", bild.Wert.Typ);
        Assert.Equal(1, bild.Wert.Breite);
        Assert.Equal("Fundort", bild.Wert.Beschriftung);
        Assert.Equal($"[Bild {bild.Wert.Id}]", bild.Wert.Marke);
        Assert.Equal("review.bild_ungueltig", Reviewbild.Neu(Guid.NewGuid(), "f13", [1, 2, 3], null).Fehler!.Code);
        Assert.Equal("review.beschriftung_ungueltig", Reviewbild.Neu(Guid.NewGuid(), "f13", Png, new string('x', 301)).Fehler!.Code);
    }
}
