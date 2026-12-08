using Swiftwater.Einsaetze.Application;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Tests;

/// <summary>Pseudonyme, Textersatz und Einstellung der Anonymisierung (LO-07 bis LO-10).</summary>
public sealed class AnonymisierungTests
{
    private static readonly DateTimeOffset Alarm = new(2026, 11, 30, 22, 0, 0, TimeSpan.Zero);
    private static readonly Guid Option = Guid.NewGuid();

    private static Einsatz Beendet()
    {
        var e = Einsatz.Starten(new EinsatzStart(Guid.NewGuid(), "Einsatz", "#1d7fd1", "Primaer", "Aare", Alarm, Alarm, Guid.NewGuid(), [], [], true, null)).Wert;
        e.Beenden(Guid.NewGuid(), Alarm.AddHours(2));
        return e;
    }

    [Fact]
    public void Pseudonyme_sind_fest_und_bilden_auf_sich_selbst_ab()
    {
        var e = Beendet();
        var anna = Guid.NewGuid();
        var bea = Guid.NewGuid();
        var fremd = Guid.NewGuid();
        var teilnahmen = new[]
        {
            Teilnahme.Annehmen(e.Id, bea, Option, Alarm.AddMinutes(9)),
            Teilnahme.Annehmen(e.Id, anna, Option, Alarm.AddMinutes(3)),
        };
        var namen = new Dictionary<Guid, string> { [anna] = "Anna Muster", [bea] = "Bea", [fremd] = "Fritz Fremd" };
        var rettling = Rettling.Erfassen(e.Id, 1, "Hans Fluss", "rote Jacke").Wert;
        var externe = Externe.Erfassen(e.Id, new ExterneAngaben("Rega", null, null, null, null, null, null)).Wert;
        var k = new Anonymisierungskontext(e.Id, teilnahmen, namen, [rettling], [externe]);

        Assert.Equal(Anonymisierungskontext.Pseudonym(e.Id, 1), k.PseudonymVon(anna));
        Assert.Equal(Anonymisierungskontext.Pseudonym(e.Id, 2), k.PseudonymVon(bea));
        Assert.Equal(Anonymisierungskontext.Pseudonym(e.Id, 0), k.PseudonymVon(fremd));
        Assert.NotEqual(Anonymisierungskontext.Pseudonym(Guid.NewGuid(), 1), k.PseudonymVon(anna));
        Assert.Equal(k.PseudonymVon(anna), k.PseudonymVon(k.PseudonymVon(anna)));
        Assert.Equal(Guid.Empty, k.PseudonymVon(Guid.Empty));
        Assert.Equal("Einsatzkraft 1", k.Bezeichnung(anna));
        Assert.Equal("Einsatzkraft 2", k.Bezeichnung(k.PseudonymVon(bea)));
        Assert.Equal("Person", k.Bezeichnung(fremd));
        Assert.True(k.IstKonto(fremd));
        Assert.False(k.IstKonto(Guid.NewGuid()));

        // Wortgrenzen, gross/klein egal, längere Namen zuerst
        Assert.Equal(
            "Einsatzkraft 1 und Einsatzkraft 2 sehen Rettling 1, Externe 1 landet; Beat bleibt, Person informiert",
            k.Text("anna muster und Bea sehen Hans Fluss, Rega landet; Beat bleibt, Fritz Fremd informiert"));
    }

    [Fact]
    public void Bezeichnungen_folgen_dem_ersten_Eintritt()
    {
        var e = Beendet();
        var spaet = Teilnahme.Annehmen(e.Id, Guid.NewGuid(), Option, Alarm.AddMinutes(20));
        var frueh = Teilnahme.Annehmen(e.Id, Guid.NewGuid(), Option, Alarm.AddMinutes(1));
        var b = Anonymisierungskontext.Bezeichnungen(e.Id, [spaet, frueh]).ToDictionary();

        Assert.Equal(3, b.Count);
        Assert.Equal("Person", b[Anonymisierungskontext.Pseudonym(e.Id, 0)]);
        Assert.Equal("Einsatzkraft 1", b[Anonymisierungskontext.Pseudonym(e.Id, 1)]);
        Assert.Equal([frueh.KontoId, spaet.KontoId], Anonymisierungskontext.Reihenfolge([spaet, frueh]));
    }

    [Fact]
    public void Einstellung_mit_Vorgaben_eigenen_Fristen_und_Sicherung()
    {
        var typ = Guid.NewGuid();
        var a = Anonymisierungseinstellung.Standard();
        Assert.Equal(Anonymisierungsstufen.Alle, a.Stufen.Select(s => s.Stufe));
        Assert.True(a.Angeboten(Anonymisierungsstufen.Fotos));
        Assert.Equal(90, a.Frist(Anonymisierungsstufen.Anzeige, typ, false));
        Assert.Equal(30, a.Frist(Anonymisierungsstufen.Anzeige, typ, true));
        Assert.True(a.Sichern(typ));

        var gesetzt = a.Setzen(
            [
                new Stufeneinstellung(Anonymisierungsstufen.Fotos, false, []),
                new Stufeneinstellung(Anonymisierungsstufen.Anzeige, true, [new Typfrist(typ, 5, null)]),
            ],
            [typ]);
        Assert.True(gesetzt.IstErfolg);
        Assert.False(a.Angeboten(Anonymisierungsstufen.Fotos));
        Assert.Equal(5, a.Frist(Anonymisierungsstufen.Anzeige, typ, false));
        Assert.Null(a.Frist(Anonymisierungsstufen.Anzeige, typ, true));
        Assert.Equal(90, a.Frist(Anonymisierungsstufen.Anzeige, Guid.NewGuid(), false));
        Assert.False(a.Sichern(typ));

        Assert.Equal("anonymisierung.stufe_ungueltig", a.Setzen([new Stufeneinstellung("x", true, [])], []).Fehler!.Code);
        Assert.Equal("anonymisierung.frist_ungueltig", a.Setzen([new Stufeneinstellung(Anonymisierungsstufen.Replay, true, [new Typfrist(typ, -1, 1)])], []).Fehler!.Code);
    }

    [Fact]
    public void Lauf_hoechstens_alle_zehn_Minuten()
    {
        var a = Anonymisierungseinstellung.Standard();
        Assert.True(a.LaufBeginnen(Alarm));
        Assert.False(a.LaufBeginnen(Alarm.AddMinutes(5)));
        Assert.True(a.LaufBeginnen(Alarm.AddMinutes(11)));
    }

    [Fact]
    public void Stufen_nur_bei_beendeten_Einsaetzen_und_Anzeige_umkehrbar()
    {
        var laufend = Einsatz.Starten(new EinsatzStart(Guid.NewGuid(), "Einsatz", "#1d7fd1", "Primaer", "Aare", Alarm, Alarm, Guid.NewGuid(), [], [], true, null)).Wert;
        Assert.Equal("anonymisierung.einsatz_laeuft", laufend.StufeVermerken(Anonymisierungsstufen.Anzeige).Fehler!.Code);

        var e = Beendet();
        Assert.True(e.StufeVermerken(Anonymisierungsstufen.Anzeige).IstErfolg);
        Assert.True(e.FuerEinsatzkraefteAnonym);
        Assert.True(e.AnzeigeAufheben());
        Assert.False(e.AnzeigeAufheben());
        Assert.True(e.StufeVermerken(Anonymisierungsstufen.Aufzeichnung).IstErfolg);
        Assert.False(e.FuerEinsatzkraefteAnonym);
        Assert.False(Anonymisierungsstufen.IstEndgueltig(Anonymisierungsstufen.Anzeige));
        Assert.True(Anonymisierungsstufen.IstEndgueltig(Anonymisierungsstufen.Sprache));
    }

    [Fact]
    public void Offen_ohne_Aufzeichnung_ohne_Replay()
    {
        var e = Beendet();
        var a = Anonymisierungseinstellung.Standard();
        var offen = Anonymisierer.Offen(e, a);
        Assert.DoesNotContain(Anonymisierungsstufen.Replay, offen);
        Assert.DoesNotContain(Anonymisierungsstufen.Aufzeichnung, offen);
        Assert.Contains(Anonymisierungsstufen.Teilnahmen, offen);
    }
}
