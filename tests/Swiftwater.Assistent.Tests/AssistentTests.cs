using System.Text.Json.Nodes;
using Microsoft.Extensions.Time.Testing;
using Swiftwater.Assistent.Application;
using Swiftwater.Assistent.Contracts;
using Swiftwater.Assistent.Domain;
using Swiftwater.Assistent.Infrastructure;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Assistent.Tests;

public sealed class FreigaberegelnTests
{
    private static readonly Guid Rolle = Guid.NewGuid();
    private static readonly Guid Spezial = Guid.NewGuid();
    private static readonly string Typ = Guid.NewGuid().ToString();

    [Fact]
    public void Ohne_Freigaben_erhaelt_nur_die_Systemadministration_Auf_Abruf()
    {
        Assert.Equal(Modus.AufAbruf, Freigaberegeln.Modus([], [Rolle], true, null, "sit", Typ));
        Assert.Equal(Modus.Aus, Freigaberegeln.Modus([], [Rolle], false, null, "sit", Typ));
    }

    [Fact]
    public void Hoechster_Modus_ueber_Benutzerrolle_und_Spezialrolle()
    {
        List<Freigabe> f = [new("u:" + Rolle, "sit", Typ, Modus.AufAbruf), new("r:" + Spezial, "sit", Typ, Modus.Begleitend)];
        Assert.Equal(Modus.AufAbruf, Freigaberegeln.Modus(f, [Rolle], false, null, "sit", Typ));
        Assert.Equal(Modus.Begleitend, Freigaberegeln.Modus(f, [Rolle], false, Spezial, "sit", Typ));
        Assert.Equal(Modus.Aus, Freigaberegeln.Modus(f, [Rolle], false, Spezial, "log", Typ));
    }

    [Fact]
    public void Spezialrolle_zaehlt_in_der_Verwaltung_nicht()
    {
        List<Freigabe> f = [new("r:" + Spezial, "stats", Freigaberegeln.Verwaltung, Modus.AufAbruf)];
        Assert.Equal(Modus.Aus, Freigaberegeln.Modus(f, [], false, Spezial, "stats", Freigaberegeln.Verwaltung));
    }

    [Fact]
    public void Freie_Fragen_hoechstens_auf_Abruf_und_Wahl_senkt_nur()
    {
        List<Freigabe> f = [new("u:" + Rolle, "chat", Typ, Modus.Begleitend)];
        Assert.Equal(Modus.AufAbruf, Freigaberegeln.Modus(f, [Rolle], false, null, "chat", Typ));
        var wahl = new Dictionary<string, Modus> { ["sit"] = Modus.Begleitend, ["log"] = Modus.Aus };
        Assert.Equal(Modus.AufAbruf, Freigaberegeln.MitWahl(Modus.AufAbruf, wahl, "sit"));
        Assert.Equal(Modus.Aus, Freigaberegeln.MitWahl(Modus.Begleitend, wahl, "log"));
    }
}

public sealed class DatenschutzfilterTests
{
    [Fact]
    public void Namen_werden_ersetzt_und_in_der_Antwort_zurueckgesetzt()
    {
        var f = new Datenschutzfilter(["Anna Muster", "Anna", "Bea Beispiel"], true);
        var gesendet = f.Ersetzen("Anna Muster sucht mit Bea Beispiel; Annalena bleibt, ANNA nicht.");
        Assert.DoesNotContain("Anna Muster", gesendet, StringComparison.Ordinal);
        Assert.Contains("Annalena", gesendet, StringComparison.Ordinal);
        // Längere Namen zuerst: «Bea Beispiel» = Person 1, «Anna Muster» = Person 2
        Assert.Equal("Person 2 sucht mit Person 1; Annalena bleibt, Person 3 nicht.", gesendet);
        Assert.Equal("Bea Beispiel und Anna Muster sowie Anna", f.Zurueck("Person 1 und Person 2 sowie Person 3"));
        Assert.True(f.Aktiv);
    }

    [Fact]
    public void Person_1_wird_nicht_in_Person_10_ersetzt()
    {
        var namen = Enumerable.Range(1, 10).Select(i => $"Name{i:00} Nachname").ToList();
        var f = new Datenschutzfilter(namen, true);
        var text = f.Zurueck("Person 10 und Person 1");
        Assert.DoesNotContain("Person", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Ersetztes_wird_nicht_nochmals_ersetzt_und_Schluessel_bleiben()
    {
        var f = new Datenschutzfilter(["Max Muster", "Person", "Rück"], true);
        Assert.Equal("Person 1 und Person 2", f.Ersetzen("Max Muster und Person"));
        var o = new JsonObject { ["person"] = "Max Muster", ["liste"] = new JsonArray("Rück", 3) };
        f.Ersetzen(o);
        Assert.Equal("Person 1", o["person"]!.GetValue<string>());
        Assert.Equal("Person 3", o["liste"]![0]!.GetValue<string>());
        Assert.Equal(3, o["liste"]![1]!.GetValue<int>());
    }

    [Fact]
    public void Ohne_Ersetzen_bleibt_der_Text()
    {
        var f = new Datenschutzfilter(["Anna"], false);
        Assert.Equal("Anna", f.Ersetzen("Anna"));
        Assert.False(f.Aktiv);
    }

    [Fact]
    public void Koordinaten_werden_auf_drei_Stellen_gerundet()
    {
        var o = new JsonObject { ["pls"] = new JsonObject { ["breite"] = 46.9512345, ["laenge"] = 7.4398765 }, ["liste"] = new JsonArray(new JsonObject { ["lat"] = 1.23456 }), ["tiefe"] = 1.23456 };
        Datenschutzfilter.Runden(o);
        Assert.Equal(46.951, o["pls"]!["breite"]!.GetValue<double>());
        Assert.Equal(7.44, o["pls"]!["laenge"]!.GetValue<double>());
        Assert.Equal(1.235, o["liste"]![0]!["lat"]!.GetValue<double>());
        Assert.Equal(1.23456, o["tiefe"]!.GetValue<double>());
    }
}

public sealed class EinstellungenTests
{
    [Fact]
    public void Anthropic_braucht_einen_Schluessel_und_nutzt_die_Standardadresse()
    {
        var e = Assistenteinstellungen.Neu();
        Assert.True(e.Aendern(true, Assistenteinstellungen.Anthropic, null, "claude-opus-5-5", null, 60, 1500, 0, 0).IstErfolg);
        Assert.False(e.Bereit);
        e.Aendern(true, Assistenteinstellungen.Anthropic, null, "claude-opus-5-5", "geschuetzt", 60, 1500, 0, 0);
        Assert.True(e.Bereit);
        Assert.Equal(Assistenteinstellungen.AnthropicUrl, e.Url);
        e.Aendern(true, Assistenteinstellungen.Anthropic, null, "claude-opus-5-5", null, 60, 1500, 0, 0);
        Assert.Equal("geschuetzt", e.Schluessel);
        e.Aendern(true, Assistenteinstellungen.Anthropic, null, "claude-opus-5-5", string.Empty, 60, 1500, 0, 0);
        Assert.Null(e.Schluessel);
    }

    [Theory]
    [InlineData("ftp://x", "assistent.url")]
    [InlineData("https://nutzer:pw@x.ch", "assistent.url")]
    [InlineData("https://x.ch", null)]
    public void Basis_url_wird_geprueft(string url, string? code)
    {
        var r = Assistenteinstellungen.Neu().Aendern(true, Assistenteinstellungen.OpenAi, url, "m", null, 60, 1500, 0, 0);
        Assert.Equal(code, r.Fehler?.Code);
    }

    [Fact]
    public void Freigaben_ohne_Aus_und_ohne_Doppel_Datenschutz_nur_abweichend()
    {
        var e = Assistenteinstellungen.Neu();
        var rolle = "u:" + Guid.NewGuid();
        var typ = Guid.NewGuid();
        var r = e.FreigabenSetzen(
            [new(rolle, "sit", typ.ToString(), Modus.AufAbruf), new(rolle, "sit", typ.ToString(), Modus.Begleitend), new(rolle, "log", "adm", Modus.Aus)],
            [new(typ, true, true), new(Guid.NewGuid(), false, true)],
            Assistentfunktionen.Alle.ToList());
        Assert.True(r.IstErfolg);
        Assert.Single(e.Freigaben);
        Assert.Single(e.Datenschutzliste);
        Assert.True(e.DatenschutzVon(typ).NamenErsetzen);
        Assert.Equal("assistent.freigabe", e.FreigabenSetzen([new("x:1", "sit", "adm", Modus.AufAbruf)], [], Assistentfunktionen.Alle.ToList()).Fehler?.Code);
    }
}

public sealed class SprachmodellTests
{
    [Fact]
    public void Anthropic_Antwort_mit_Text_und_Verbrauch()
    {
        var json = JsonNode.Parse("""{"content":[{"type":"text","text":"Hallo"},{"type":"text","text":" Welt"}],"stop_reason":"end_turn","usage":{"input_tokens":12,"output_tokens":3}}""")!.AsObject();
        var a = Sprachmodell.LesenAnthropic(json);
        Assert.True(a.Ok);
        Assert.Equal("Hallo Welt", a.Text);
        Assert.Equal(12, a.Eingabe);
        Assert.Equal(3, a.Ausgabe);
    }

    [Fact]
    public void Anthropic_Ablehnung_ergibt_Fehler()
    {
        var json = JsonNode.Parse("""{"content":[],"stop_reason":"refusal"}""")!.AsObject();
        Assert.Equal("assistent.abgelehnt", Sprachmodell.LesenAnthropic(json).Fehlercode);
    }

    [Fact]
    public void OpenAi_Antwort_mit_Text_und_Verbrauch()
    {
        var json = JsonNode.Parse("""{"choices":[{"message":{"role":"assistant","content":"OK"}}],"usage":{"prompt_tokens":5,"completion_tokens":1}}""")!.AsObject();
        var a = Sprachmodell.LesenOpenAi(json);
        Assert.Equal(("OK", 5, 1), (a.Text, a.Eingabe, a.Ausgabe));
    }
}

public sealed class FragenTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Ich = Guid.NewGuid();
    private static readonly Guid Rolle = Guid.NewGuid();
    private static readonly Guid Typ = Guid.NewGuid();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static (AssistentFragen Handler, Speicher Speicher, Modell Modell) Erstellen(Action<Assistenteinstellungen>? einrichten = null, bool sysadmin = true)
    {
        var speicher = new Speicher();
        speicher.E.Aendern(true, Assistenteinstellungen.OpenAi, "https://llm.example", "modell", null, 60, 1500, 2, 1);
        einrichten?.Invoke(speicher.E);
        var modell = new Modell();
        var h = new AssistentFragen(speicher, modell, new Schutz(), new Rollen(), new Rechte(sysadmin), [new Quelle()], new Log(), new FakeTimeProvider(Jetzt));
        return (h, speicher, modell);
    }

    private static AssistentAnfrageDto Anfrage(string funktion = "sit", string? frage = null, bool begleitend = false, string? ueber = null) =>
        new(funktion, Guid.NewGuid(), false, null, frage, ueber, null, begleitend);

    [Fact]
    public async Task Namen_gehen_ersetzt_hinaus_und_kommen_zurueck()
    {
        var (h, speicher, modell) = Erstellen();
        var r = await h.Handle(new AssistentFragenBefehl(Ich, Anfrage()), Ct);
        Assert.True(r.IstErfolg, r.Fehler?.Code);
        Assert.Equal("Anna Muster leitet.", r.Wert.Text);
        Assert.True(r.Wert.Anonymisiert);
        var gesendet = string.Join('\n', modell.Nachrichten.Select(n => n.Text));
        Assert.DoesNotContain("Anna Muster", gesendet, StringComparison.Ordinal);
        Assert.Contains("46.951", gesendet, StringComparison.Ordinal);
        Assert.DoesNotContain("46.95123", gesendet, StringComparison.Ordinal);
        Assert.Single(speicher.Nutzungen);
    }

    [Fact]
    public async Task Datenschutz_des_Typs_kann_Ersetzen_ausschalten()
    {
        var (h, _, modell) = Erstellen(e => e.FreigabenSetzen([], [new(Typ, false, false)], Assistentfunktionen.Alle.ToList()));
        var r = await h.Handle(new AssistentFragenBefehl(Ich, Anfrage()), Ct);
        Assert.False(r.Wert.Anonymisiert);
        Assert.Contains("Anna Muster", modell.Nachrichten[^1].Text, StringComparison.Ordinal);
        Assert.Contains("46.95123", modell.Nachrichten[^1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ohne_Freigabe_verboten_und_Begleitend_verlangt_Begleitend()
    {
        var (h, _, _) = Erstellen(sysadmin: false);
        Assert.Equal("assistent.aus", (await h.Handle(new AssistentFragenBefehl(Ich, Anfrage()), Ct)).Fehler?.Code);
        var (h2, _, _) = Erstellen();
        Assert.Equal("assistent.aus", (await h2.Handle(new AssistentFragenBefehl(Ich, Anfrage(begleitend: true)), Ct)).Fehler?.Code);
        var (h3, _, _) = Erstellen(e => e.FreigabenSetzen([new("u:" + Rolle, "sit", Typ.ToString(), Modus.Begleitend)], [], Assistentfunktionen.Alle.ToList()));
        Assert.True((await h3.Handle(new AssistentFragenBefehl(Ich, Anfrage(begleitend: true)), Ct)).IstErfolg);
    }

    [Fact]
    public async Task Grenze_pro_Person_und_Tag()
    {
        var (h, _, _) = Erstellen();
        Assert.True((await h.Handle(new AssistentFragenBefehl(Ich, Anfrage()), Ct)).IstErfolg);
        Assert.Equal("assistent.limit_person", (await h.Handle(new AssistentFragenBefehl(Ich, Anfrage()), Ct)).Fehler?.Code);
    }

    [Fact]
    public async Task Ausgeschaltet_ergibt_Konflikt()
    {
        var (h, _, _) = Erstellen(e => e.Aendern(false, Assistenteinstellungen.OpenAi, "https://llm.example", "modell", null, 60, 1500, 0, 0));
        Assert.Equal("assistent.nicht_bereit", (await h.Handle(new AssistentFragenBefehl(Ich, Anfrage()), Ct)).Fehler?.Code);
    }

    [Fact]
    public async Task Freie_Frage_ohne_Daten_und_ohne_Begleitend()
    {
        var (h, _, modell) = Erstellen();
        var r = await h.Handle(new AssistentFragenBefehl(Ich, Anfrage("chat", "Wie lange dauert Unterkühlung?")), Ct);
        Assert.True(r.IstErfolg);
        Assert.DoesNotContain("Daten (JSON)", modell.Nachrichten[^1].Text, StringComparison.Ordinal);
        Assert.Equal("assistent.begleitend", (await h.Handle(new AssistentFragenBefehl(Ich, Anfrage("chat", "x", true)), Ct)).Fehler?.Code);
    }

    [Fact]
    public void Feldentwuerfe_nur_fuer_bekannte_Felder()
    {
        var filter = new Datenschutzfilter(["Anna Muster"], true);
        var f = AssistentFragen.Felder(
            "Hier: {\"lage\":\"Person 1 fand die Person.\",\"fremd\":\"x\",\"leer\":\"\"}",
            [new("lage", "Lage", null), new("leer", "Leer", null)],
            filter);
        Assert.Equal(new Dictionary<string, string> { ["lage"] = "Anna Muster fand die Person." }, f);
        Assert.Null(AssistentFragen.Felder("kein json", [new("lage", "Lage", null)], filter));
    }

    [Fact]
    public void Heute_beginnt_um_Mitternacht_Schweizer_Zeit()
    {
        Assert.Equal(new DateTimeOffset(2026, 12, 10, 23, 0, 0, TimeSpan.Zero), AssistentVerwaltung.HeuteAb(new DateTimeOffset(2026, 12, 11, 10, 0, 0, TimeSpan.Zero)).ToUniversalTime());
        Assert.Equal(new DateTimeOffset(2026, 7, 1, 22, 0, 0, TimeSpan.Zero), AssistentVerwaltung.HeuteAb(new DateTimeOffset(2026, 7, 1, 22, 30, 0, TimeSpan.Zero)).ToUniversalTime());
    }

    private sealed class Speicher : IAssistentSpeicher
    {
        public Assistenteinstellungen E { get; } = Assistenteinstellungen.Neu();

        public List<Assistentnutzung> Nutzungen { get; } = [];

        public Task<Assistenteinstellungen> EinstellungenAsync(CancellationToken ct) => Task.FromResult(E);

        public Task<Assistentwahl?> WahlAsync(Guid kontoId, bool erstellen, CancellationToken ct) => Task.FromResult<Assistentwahl?>(null);

        public void Hinzufuegen(Assistentnutzung nutzung) => Nutzungen.Add(nutzung);

        public Task<int> AnzahlAsync(DateTimeOffset seit, Guid? kontoId, CancellationToken ct) =>
            Task.FromResult(Nutzungen.Count(n => n.Zeit >= seit && (kontoId is null || n.KontoId == kontoId)));

        public Task<IReadOnlyList<Assistentnutzung>> NutzungenAsync(DateTimeOffset seit, CancellationToken ct) => Task.FromResult<IReadOnlyList<Assistentnutzung>>(Nutzungen);

        public Task PersonLoeschenAsync(Guid kontoId, CancellationToken ct) => Task.CompletedTask;

        public Task SpeichernAsync(CancellationToken ct) => Task.CompletedTask;
    }

    private sealed class Modell : ISprachmodell
    {
        public List<Sprachnachricht> Nachrichten { get; private set; } = [];

        public Task<Sprachantwort> FragenAsync(Sprachzugang zugang, string system, IReadOnlyList<Sprachnachricht> nachrichten, CancellationToken ct)
        {
            Nachrichten = [.. nachrichten];
            return Task.FromResult(new Sprachantwort(true, "Person 1 leitet.", null, 10, 2));
        }
    }

    private sealed class Quelle : IAssistentquelle
    {
        public IReadOnlyList<string> Funktionen { get; } = ["sit"];

        public Task<Result<Assistentdaten>> DatenAsync(Assistentkontext kontext, CancellationToken ct) =>
            Task.FromResult<Result<Assistentdaten>>(new Assistentdaten(
                Typ.ToString(),
                null,
                new JsonObject { ["leitung"] = "Anna Muster", ["pls"] = new JsonObject { ["breite"] = 46.95123, ["laenge"] = 7.43987 } },
                ["Anna Muster"]));

        public Task<Assistenteinsatz?> EinsatzAsync(Guid akteur, Guid einsatzId, CancellationToken ct) => Task.FromResult<Assistenteinsatz?>(new(Typ.ToString(), null));
    }

    private sealed class Schutz : IGeheimnisschutz
    {
        public string Schuetzen(string klartext) => klartext;

        public string? Lesen(string? geschuetzt) => geschuetzt;
    }

    private sealed class Rollen : IRollenVerzeichnis
    {
        public Task<IReadOnlyList<RolleKurz>> ImMandantAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<RolleKurz>>([new(Rolle, "Rolle", true)]);

        public Task<IReadOnlyList<Guid>> RollenVonAsync(Guid kontoId, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>([Rolle]);

        public Task<Aufgebotsrecht> AufgebotsrechtAsync(Guid kontoId, CancellationToken ct) => Task.FromResult(new Aufgebotsrecht(true, []));
    }

    private sealed class Rechte(bool sysadmin) : IBerechtigungen
    {
        public Task<Berechtigung> ImMandantAsync(Guid kontoId, CancellationToken ct) => Task.FromResult(new Berechtigung(true, false, sysadmin, new HashSet<string>()));
    }

    private sealed class Log : IApplikationslog
    {
        public Task SchreibenAsync(Logstufe stufe, string bereich, string text, Guid? kontoId, CancellationToken ct) => Task.CompletedTask;
    }
}
