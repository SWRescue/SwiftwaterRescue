using Swiftwater.Einsaetze.Domain;

namespace Swiftwater.Einsaetze.Tests;

/// <summary>Einrichtung, Anfrage und Antworten des Einsatzfeedbacks (LO-17, LO-18, LO-20).</summary>
public sealed class FeedbackTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private static readonly Reviewfeld[] Fragen =
    [
        new("q1", Reviewfeldarten.Zwischentitel, "Ablauf"),
        new("q2", Reviewfeldarten.Mehrzeilig, "Was lief gut?"),
        new("q3", Reviewfeldarten.Auswahl, "Note", null, ["gut", "schlecht"]),
        new("q4", Reviewfeldarten.JaNein, "Material"),
    ];

    [Fact]
    public void Einrichtung_hat_Standardfragen_und_vergibt_q_Kennungen()
    {
        var e = Revieweinrichtung.Standard();
        Assert.True(e.FeedbackMoeglich);
        Assert.Equal(4, e.FeedbackFelder.Count);
        Assert.True(e.Zeigt(Reviewabschnitte.Feedback));

        var typ = Guid.NewGuid();
        var felder = e.FeedbackFelder.Append(new Reviewfeld(string.Empty, Reviewfeldarten.Text, "Neu")).ToList();
        Assert.True(e.FeedbackSetzen(true, " Hallo ", 10, true, [typ, typ], felder).IstErfolg);
        Assert.Equal("q5", e.FeedbackFelder[4].Id);
        Assert.Equal([typ], e.FeedbackTypen);
        Assert.Equal("Hallo", e.FeedbackEinleitung);
        Assert.True(e.FeedbackAnonym);

        Assert.Equal("feedback.frist_ungueltig", e.FeedbackSetzen(true, null, 0, false, [], []).Fehler!.Code);
        Assert.Equal("review.feld_ungueltig", e.FeedbackSetzen(true, null, 7, false, [], [new Reviewfeld(string.Empty, Reviewfeldarten.Bilder, "Bilder")]).Fehler!.Code);

        // Ohne Fragen mit Wert oder ausgeschaltet nicht möglich
        Assert.True(e.FeedbackSetzen(true, null, 7, false, [], [new Reviewfeld(string.Empty, Reviewfeldarten.Zwischentitel, "Nur Titel")]).IstErfolg);
        Assert.False(e.FeedbackMoeglich);
        Assert.Equal("q6", e.FeedbackFelder[0].Id);
    }

    [Fact]
    public void Anfrage_erinnern_schliessen_und_anonymisieren()
    {
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var anfrage = Feedbackanfrage.Neu(Guid.NewGuid(), [a], 7, " Bitte ", a, Jetzt).Wert;
        Assert.True(anfrage.Offen(Jetzt));
        Assert.False(anfrage.Offen(Jetzt.AddDays(7)));
        Assert.Equal("Bitte", anfrage.Mitteilung);

        anfrage.Schliessen(Jetzt);
        Assert.False(anfrage.Offen(Jetzt));
        Assert.True(anfrage.Erinnern([b], 3, null, Jetzt.AddDays(1)).IstErfolg);
        Assert.True(anfrage.Offen(Jetzt.AddDays(1)));
        Assert.Equal([a, b], anfrage.Gefragte);
        Assert.Equal(Jetzt.AddDays(4), anfrage.Bis);
        Assert.NotNull(anfrage.Erinnert);
        Assert.Equal("feedback.frist_ungueltig", anfrage.Erinnern([], 91, null, Jetzt).Fehler!.Code);
        Assert.Equal("feedback.mitteilung_ungueltig", Feedbackanfrage.Neu(Guid.NewGuid(), [a], 7, new string('x', 501), null, Jetzt).Fehler!.Code);

        anfrage.FreitexteEntfernen(Jetzt.AddDays(2));
        Assert.Null(anfrage.Mitteilung);
        Assert.False(anfrage.Offen(Jetzt.AddDays(2)));
        anfrage.VomKontoLoesen();
        Assert.Empty(anfrage.Gefragte);
        Assert.Null(anfrage.ErstelltVon);
    }

    [Fact]
    public void Antwort_prueft_Werte_und_ersetzt()
    {
        var konto = Guid.NewGuid();
        Assert.Equal("feedback.leer", Feedbackantwort.Neu(Guid.NewGuid(), konto, new Dictionary<string, string?> { ["q4"] = "0", ["q1"] = "Titel" }, Fragen, Jetzt).Fehler!.Code);
        Assert.Equal("feedback.wert_ungueltig", Feedbackantwort.Neu(Guid.NewGuid(), konto, new Dictionary<string, string?> { ["q3"] = "mittel" }, Fragen, Jetzt).Fehler!.Code);

        var antwort = Feedbackantwort.Neu(Guid.NewGuid(), konto, new Dictionary<string, string?> { ["q2"] = " Gut ", ["q3"] = "gut", ["x"] = "fremd" }, Fragen, Jetzt).Wert;
        Assert.Equal(new Dictionary<string, string> { ["q2"] = "Gut", ["q3"] = "gut" }, antwort.Werte);

        Assert.True(antwort.Setzen(new Dictionary<string, string?> { ["q4"] = "1" }, Fragen, Jetzt.AddHours(1)).IstErfolg);
        Assert.Equal(new Dictionary<string, string> { ["q4"] = "1" }, antwort.Werte);
        Assert.Equal(Jetzt.AddHours(1), antwort.Geaendert);

        antwort.VomKontoLoesen();
        Assert.Null(antwort.KontoId);
    }
}
