using Microsoft.Extensions.Time.Testing;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Konzepte.Application;
using Swiftwater.Konzepte.Domain;
using Swiftwater.Lage.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Konzepte.Tests;

public sealed class KonzepteTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Typ = Guid.NewGuid();
    private static readonly Guid Leiter = Guid.NewGuid();
    private static readonly Guid Helfer = Guid.NewGuid();
    private static readonly Guid Gruppe = Guid.NewGuid();
    private static readonly Guid Rolle = Guid.NewGuid();

    // Quadrat von etwa 1 km um Bremgarten an der Reuss
    private static readonly IReadOnlyList<double[]> Quadrat = [[47.35, 8.33], [47.36, 8.33], [47.36, 8.345], [47.35, 8.345]];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Konzeptelement Element(Konzeptelementart art, string? name = "Posten", IReadOnlyList<double[]>? punkte = null, string? text = null, IReadOnlyList<Guid>? personen = null, IReadOnlyList<Guid>? gruppen = null, bool vorausgewaehlt = true) =>
        new(Guid.Empty, art, vorausgewaehlt, name, "#ff0000", null, punkte ?? [], text, art == Konzeptelementart.Posten ? Rolle : null, false, personen ?? [], gruppen ?? [], null, null, null);

    private static KonzeptDaten Bereich(params Konzeptelement[] elemente) =>
        new("Reuss Bremgarten", null, Geltung.Bereich, Quadrat, [], null, null, 0, null, null, [], elemente);

    [Fact]
    public void Konzept_prueft_Geltung_und_Elemente()
    {
        Assert.True(Konzept.Neu(Bereich(), 1, true, Jetzt).IstErfolg);
        Assert.Equal("konzepte.name", Konzept.Neu(Bereich() with { Name = " " }, 1, true, Jetzt).Fehler!.Code);
        Assert.Equal("konzepte.bereich", Konzept.Neu(Bereich() with { Bereich = [[47, 8], [47.1, 8]] }, 1, true, Jetzt).Fehler!.Code);
        Assert.Equal("konzepte.ab", Konzept.Neu(Bereich() with { Geltung = Geltung.Gewaesser }, 1, true, Jetzt).Fehler!.Code);
        var gewaesser = Bereich() with { Geltung = Geltung.Gewaesser, A = [47.35, 8.33], B = [47.36, 8.34], Linien = [[[47.35, 8.33], [47.36, 8.34]]], Puffer = 100 };
        Assert.True(Konzept.Neu(gewaesser, 1, true, Jetzt).IstErfolg);
        Assert.Equal("konzepte.puffer", Konzept.Neu(gewaesser with { Puffer = 5 }, 1, true, Jetzt).Fehler!.Code);

        Assert.Equal("konzepte.element_ort", Konzept.Neu(Bereich(Element(Konzeptelementart.Posten)), 1, true, Jetzt).Fehler!.Code);
        Assert.Equal("konzepte.element_angaben", Konzept.Neu(Bereich(Element(Konzeptelementart.Nachricht, text: null)), 1, true, Jetzt).Fehler!.Code);
        Assert.Equal("konzepte.element_angaben", Konzept.Neu(Bereich(Element(Konzeptelementart.Nachbieten)), 1, true, Jetzt).Fehler!.Code);
        Assert.Equal("konzepte.element_farbe", Konzept.Neu(Bereich(Element(Konzeptelementart.Markierung, punkte: [[47.355, 8.34]]) with { Farbe = "rot" }), 1, true, Jetzt).Fehler!.Code);

        // Angaben, die zur Art nicht passen, fallen weg; neue Elemente erhalten eine Kennung.
        var k = Konzept.Neu(Bereich(Element(Konzeptelementart.Nachricht, text: "Achtung Wehr", personen: [Helfer])), 1, true, Jetzt).Wert;
        var e = Assert.Single(k.Elemente);
        Assert.NotEqual(Guid.Empty, e.Id);
        Assert.Empty(e.Personen);
        Assert.Null(e.Name);
    }

    [Fact]
    public void Geltungsbereich_trifft_Punkte()
    {
        var bereich = Konzept.Neu(Bereich(), 1, true, Jetzt).Wert;
        Assert.True(bereich.Trifft(47.355, 8.34));
        Assert.False(bereich.Trifft(47.37, 8.34));

        var gewaesser = Konzept.Neu(Bereich() with { Geltung = Geltung.Gewaesser, A = [47.35, 8.33], B = [47.35, 8.35], Linien = [[[47.35, 8.33], [47.35, 8.35]]], Puffer = 200 }, 1, true, Jetzt).Wert;
        Assert.True(gewaesser.Trifft(47.351, 8.34)); // etwa 110 m neben dem Abschnitt
        Assert.False(gewaesser.Trifft(47.355, 8.34)); // etwa 550 m
        Assert.False(gewaesser.Trifft(47.35, 8.36)); // hinter dem Ende
    }

    [Fact]
    public void Kopie_ist_deaktiviert_mit_neuen_Elementen()
    {
        var k = Konzept.Neu(Bereich(Element(Konzeptelementart.Posten, punkte: [[47.355, 8.34]], personen: [Helfer])), 1, true, Jetzt).Wert;
        var kopie = k.Kopieren("Kopie", 2, Jetzt);
        Assert.False(kopie.Aktiv);
        Assert.NotEqual(k.Elemente[0].Id, kopie.Elemente[0].Id);

        k.PersonEntfernen(Helfer);
        Assert.Empty(k.Elemente[0].Personen);
        Assert.Equal([Helfer], kopie.Elemente[0].Personen);
    }

    [Fact]
    public async Task Vorschlag_beim_PLS_nur_einmal()
    {
        var w = new Welt();
        w.Konzept(Bereich(Element(Konzeptelementart.Markierung, "Wehr", [[47.355, 8.34]])));
        var stand = (await w.Handler.Handle(new EinsatzkonzepteAbfrage(Leiter, w.EinsatzId), Ct)).Wert;
        Assert.Equal("passend", Assert.Single(stand.Konzepte).Zustand);

        w.Pls.Add(new OrtDto(47.355, 8.34));
        stand = (await w.Handler.Handle(new EinsatzkonzepteAbfrage(Leiter, w.EinsatzId), Ct)).Wert;
        Assert.Equal("vorschlag", stand.Konzepte[0].Zustand);
        Assert.True(stand.Konzepte[0].Trifft);
        Assert.Single(w.Logs, l => l == "konzept_vorschlag");

        await w.Handler.Handle(new KonzeptVorschlagVerwerfenBefehl(Leiter, w.EinsatzId, stand.Konzepte[0].Id), Ct);
        stand = (await w.Handler.Handle(new EinsatzkonzepteAbfrage(Leiter, w.EinsatzId), Ct)).Wert;
        Assert.Equal("verworfen", stand.Konzepte[0].Zustand);
        Assert.Single(w.Logs, l => l == "konzept_vorschlag");
        Assert.Empty(w.Markierungen);

        // Ohne Leitung sieht die Person keine ungeladenen Konzepte und darf nichts laden.
        Assert.Empty((await w.Handler.Handle(new EinsatzkonzepteAbfrage(Helfer, w.EinsatzId), Ct)).Wert.Konzepte);
        Assert.Equal("einsatz.keine_leitung", (await w.Handler.Handle(new KonzeptLadenBefehl(Helfer, w.EinsatzId, stand.Konzepte[0].Id, new([])), Ct)).Fehler!.Code);
    }

    [Fact]
    public async Task Automatisch_laden_laesst_Personenaktionen_offen()
    {
        var w = new Welt();
        var posten = Element(Konzeptelementart.Posten, "Posten Brücke", [[47.355, 8.34]], "Seil bereitstellen", personen: [Helfer]);
        var k = w.Konzept(Bereich(posten, Element(Konzeptelementart.Nachricht, null, text: "Achtung Wehr"), Element(Konzeptelementart.Linie, "Sperre", [[47.35, 8.33], [47.36, 8.34]], vorausgewaehlt: false)) with { Verhalten = Konzeptverhalten.Automatisch });
        w.Pls.Add(new OrtDto(47.355, 8.34));
        w.Kraefte.Add(Helfer);

        var stand = (await w.Handler.Handle(new EinsatzkonzepteAbfrage(Helfer, w.EinsatzId), Ct)).Wert;
        var geladen = Assert.Single(stand.Konzepte);
        Assert.Equal("geladen", geladen.Zustand);
        Assert.True(geladen.Automatisch);
        Assert.Single(w.Markierungen); // Linie war nicht vorausgewählt
        Assert.Equal(2, geladen.Offen.Count); // Zuteilung des Postens und Nachricht
        Assert.Empty(w.Nachrichten);

        // Die Leitung löst aus: Nachricht an alle, Auftrag an die zugeteilte Person mit Standort.
        await w.Handler.Handle(new KonzeptOffeneBefehl(Leiter, w.EinsatzId, k.Id, new(geladen.Offen, true)), Ct);
        Assert.Contains(w.Nachrichten, n => n == $"alle:{Leiter}:Achtung Wehr");
        Assert.Contains(w.Nachrichten, n => n == $"{Helfer}:{Leiter}:Posten Brücke – Seil bereitstellen");

        // Nicht doppelt bei weiteren Abfragen.
        await w.Handler.Handle(new EinsatzkonzepteAbfrage(Helfer, w.EinsatzId), Ct);
        Assert.Equal(2, w.Nachrichten.Count);

        // Nachladen der Linie bringt den Posten nicht doppelt.
        stand = (await w.Handler.Handle(new KonzeptLadenBefehl(Leiter, w.EinsatzId, k.Id, new([.. k.Elemente.Select(e => e.Id)])), Ct)).Wert;
        Assert.Equal(2, w.Markierungen.Count);
        Assert.Equal(2, w.Nachrichten.Count);
        Assert.Empty(stand.Konzepte[0].Offen);
    }

    [Fact]
    public async Task Spaeter_eintreffende_erhalten_Auftrag_und_Entfernen()
    {
        var w = new Welt();
        var k = w.Konzept(Bereich(
            Element(Konzeptelementart.Posten, "Posten Brücke", [[47.355, 8.34]], gruppen: [Gruppe]),
            Element(Konzeptelementart.Extern, "Feuerwehr", [[47.356, 8.34]])));
        var stand = (await w.Handler.Handle(new KonzeptLadenBefehl(Leiter, w.EinsatzId, k.Id, new([.. k.Elemente.Select(e => e.Id)])), Ct)).Wert;
        Assert.Equal("geladen", stand.Konzepte[0].Zustand);
        Assert.Single(w.Externe);
        Assert.Empty(w.Nachrichten);

        w.Kraefte.Add(Helfer);
        await w.Handler.Handle(new EinsatzkonzepteAbfrage(Helfer, w.EinsatzId), Ct);
        Assert.Equal([$"{Helfer}:{Leiter}:Posten Brücke"], w.Nachrichten);

        stand = (await w.Handler.Handle(new KonzeptEntfernenBefehl(Leiter, w.EinsatzId, k.Id), Ct)).Wert;
        Assert.Equal("entfernt", stand.Konzepte[0].Zustand);
        Assert.Empty(w.Markierungen);
        Assert.Empty(w.Externe);
        Assert.Contains("konzept_entfernt", w.Logs);
    }

    [Fact]
    public async Task Funktion_aus_und_Anschluss()
    {
        var w = new Welt();
        var k = w.Konzept(Bereich());
        w.Funktionen = [];
        Assert.Equal("konzepte.funktion_aus", (await w.Handler.Handle(new EinsatzkonzepteAbfrage(Leiter, w.EinsatzId), Ct)).Fehler!.Code);

        w.Funktionen = ["cc"];
        var stand = (await w.Handler.Handle(new AnschlussBefehl(Leiter, w.EinsatzId, k.Id), Ct)).Wert;
        Assert.Equal("vorschlag", stand.Konzepte[0].Zustand);
        Assert.True(stand.Konzepte[0].Anschluss);

        // Typ mit vorbereiteten Übungen: Standard «nur von Hand», kein Vorschlag beim PLS.
        var u = new Welt { Planungen = true };
        u.Konzept(Bereich());
        u.Pls.Add(new OrtDto(47.355, 8.34));
        Assert.Equal("passend", (await u.Handler.Handle(new EinsatzkonzepteAbfrage(Leiter, u.EinsatzId), Ct)).Wert.Konzepte[0].Zustand);
    }

    private sealed class Welt : IKonzepteSpeicher, IEinsatzZugriff, IEinsatzkonfiguration, IEinsatzorte, IKonzeptlage, IUebungsablauf, ISystemstart, IGeraeteversand
    {
        public Welt() => Handler = new KonzepteImEinsatz(this, this, this, this, this, this, this, this, new FakeTimeProvider(Jetzt));

        public KonzepteImEinsatz Handler { get; }

        public Guid EinsatzId { get; } = Guid.NewGuid();

        public bool Planungen { get; init; }

        public IReadOnlyList<string> Funktionen { get; set; } = ["cc"];

        public List<Konzept> Konzepte { get; } = [];

        public List<Konzeptladung> Ladungen { get; } = [];

        public List<OrtDto> Pls { get; } = [];

        public List<Guid> Kraefte { get; } = [];

        public List<string> Logs { get; } = [];

        public List<string> Nachrichten { get; } = [];

        public List<(Guid Id, Guid KonzeptId)> Markierungen { get; } = [];

        public List<Guid> Externe { get; } = [];

        public Konzept Konzept(KonzeptDaten daten)
        {
            var k = Domain.Konzept.Neu(daten, Konzepte.Count + 1, true, Jetzt).Wert;
            Konzepte.Add(k);
            return k;
        }

        // ---------- Speicher ----------
        public Task<IReadOnlyList<Konzept>> KonzepteAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Konzept>>([.. Konzepte]);

        public Task<IReadOnlyList<Konzeptladung>> LadungenAsync(Guid einsatzId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Konzeptladung>>([.. Ladungen.Where(l => l.EinsatzId == einsatzId)]);

        public Task<IReadOnlyList<Konzeptladung>> AlleLadungenAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Konzeptladung>>([.. Ladungen]);

        public Task<IReadOnlyList<Typverhalten>> TypverhaltenAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Typverhalten>>([]);

        public Task<bool> VersuchenAsync(CancellationToken ct) => Task.FromResult(true);

        public void Hinzufuegen<T>(T eintrag)
            where T : class
        {
            if (eintrag is Konzeptladung l)
            {
                Ladungen.Add(l);
            }
        }

        public void Entfernen<T>(T eintrag)
            where T : class
        {
        }

        public Task SpeichernAsync(CancellationToken ct) => Task.CompletedTask;

        // ---------- Einsatz ----------
        public Task<Result<EinsatzZugriffDto>> LadenAsync(Guid akteur, Guid einsatzId, CancellationToken ct) =>
            Task.FromResult(Result<EinsatzZugriffDto>.Erfolg(new EinsatzZugriffDto(einsatzId, Typ, Jetzt, true, akteur == Leiter, true, Funktionen, [])));

        public Task<Result<EinsatzZugriffDto>> OeffentlichAsync(string token, CancellationToken ct) =>
            Task.FromResult<Result<EinsatzZugriffDto>>(Fehler.NichtGefunden("oeffentlich.ungueltig", "Ungültig."));

        public Task LoggenAsync(Guid einsatzId, Guid? kontoId, string art, IReadOnlyDictionary<string, string>? daten, CancellationToken ct)
        {
            Logs.Add(art);
            return Task.CompletedTask;
        }

        public Task GeaendertAsync(Guid einsatzId, CancellationToken ct) => Task.CompletedTask;

        public Task<Result<IReadOnlyList<EinsatzkraftStandDto>>> EinsatzkraefteAsync(Guid akteur, Guid einsatzId, CancellationToken ct) => throw new NotSupportedException();

        public Task MeldenAsync(IReadOnlyCollection<Guid> konten, Guid einsatzId, string art, string stufe, string titel, string text, CancellationToken ct) => Task.CompletedTask;

        public Task<EinsatztypDto?> EinsatztypAsync(Guid id, CancellationToken ct) =>
            Task.FromResult<EinsatztypDto?>(new(id, "Einsatz", "#1d7fd1", "Primaer", "Normal", null, null, "Normal", "Normal", false, false, false, true, true, Planungen, "Kein", null, "standard", [], [], [], [], 0, true));

        public Task<bool> FunktionAnAsync(Guid einsatztypId, string funktion, CancellationToken ct) => Task.FromResult(true);

        public Task<bool> DarfStartenAsync(Guid kontoId, Guid einsatztypId, CancellationToken ct) => Task.FromResult(true);

        public Task<EinsatzkonfigurationDto> KonfigurationAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<StatusvorgabenDto> StatusAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<VorlageExterneDto?> VorlageAsync(Guid id, CancellationToken ct) => Task.FromResult<VorlageExterneDto?>(null);

        public Task<IReadOnlyList<VorlageExterneDto>> VorlagenAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<VorlageExterneDto>>([]);

        // ---------- Lage ----------
        public Task<IReadOnlyList<OrtDto>> PlsAsync(Guid einsatzId, CancellationToken ct) => Task.FromResult<IReadOnlyList<OrtDto>>([.. Pls]);

        public Task<IReadOnlyList<OrtDto>> LageorteAsync(Guid einsatzId, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<OrtDto>> FesteStandorteAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<BenannterOrtDto>> SchwallbetriebeAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<Result> SystemPlsAsync(Guid einsatzId, DateTimeOffset alarmzeit, double breite, double laenge, CancellationToken ct) => throw new NotSupportedException();

        public Task<Result> UebungsPlsAsync(Guid einsatzId, Guid? rettlingId, int? rettlingNummer, double breite, double laenge, DateTimeOffset plsZeit, Guid? akteur, CancellationToken ct) => throw new NotSupportedException();

        public Task<Result<Guid>> MarkierungAsync(Guid einsatzId, Guid? akteur, KonzeptmarkierungAnfrage daten, CancellationToken ct)
        {
            var id = Guid.NewGuid();
            Markierungen.Add((id, daten.KonzeptId));
            return Task.FromResult(Result<Guid>.Erfolg(id));
        }

        public Task<IReadOnlyList<EinsatzmarkierungDto>> MarkierungenAsync(Guid einsatzId, CancellationToken ct) => throw new NotSupportedException();

        public Task<int> KonzeptEntfernenAsync(Guid einsatzId, Guid konzeptId, Guid? akteur, CancellationToken ct) =>
            Task.FromResult(Markierungen.RemoveAll(m => m.KonzeptId == konzeptId));

        // ---------- Abläufe ----------
        public Task<Result<UebungsrettlingDto>> RettlingAsync(Guid einsatzId, Guid? akteur, string? name, string? beschreibung, CancellationToken ct) => throw new NotSupportedException();

        public Task<UebungsrettlingDto?> RettlingSuchenAsync(Guid einsatzId, Guid rettlingId, CancellationToken ct) => throw new NotSupportedException();

        public Task<Result<Guid>> ExterneAsync(Guid einsatzId, Guid? akteur, ExterneAnfrage daten, CancellationToken ct)
        {
            var id = Guid.NewGuid();
            Externe.Add(id);
            return Task.FromResult(Result<Guid>.Erfolg(id));
        }

        public Task<Result> ExterneEntfernenAsync(Guid einsatzId, Guid? akteur, Guid externeId, CancellationToken ct)
        {
            Externe.Remove(externeId);
            return Task.FromResult(Result.Erfolg());
        }

        public Task NachrichtAsync(Guid einsatzId, Guid absender, string text, CancellationToken ct)
        {
            Nachrichten.Add($"alle:{absender}:{text}");
            return Task.CompletedTask;
        }

        public Task NachrichtAnAsync(Guid einsatzId, Guid absender, string text, IReadOnlyList<Guid> empfaenger, double? breite, double? laenge, CancellationToken ct)
        {
            Nachrichten.Add($"{string.Join(',', empfaenger)}:{absender}:{text}");
            return Task.CompletedTask;
        }

        public Task<Result> RolleSetzenAsync(Guid einsatzId, Guid? akteur, Guid kontoId, Guid spezialrolleId, CancellationToken ct) => Task.FromResult(Result.Erfolg());

        public Task<Result> NachbietenAsync(Guid akteur, Guid einsatzId, IReadOnlyList<Guid> gruppen, CancellationToken ct) => Task.FromResult(Result.Erfolg());

        public Task<IReadOnlyList<ExterneStandDto>> ExterneListeAsync(Guid einsatzId, CancellationToken ct) => throw new NotSupportedException();

        // ---------- Systemdienste ----------
        public Task<Guid?> LaufenderEinsatzAsync(Guid einsatztypId, CancellationToken ct) => Task.FromResult<Guid?>(null);

        public Task<Result<Guid>> StartenAsync(Systemstart start, CancellationToken ct) => throw new NotSupportedException();

        public Task<SystemEinsatzDto?> EinsatzAsync(Guid einsatzId, CancellationToken ct) => throw new NotSupportedException();

        public Task<IReadOnlyList<EinsatzkraftStandDto>> EinsatzkraefteAsync(Guid einsatzId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<EinsatzkraftStandDto>>([.. Kraefte.Select(k => new EinsatzkraftStandDto(k, "Person", false, Guid.NewGuid(), null, true, null, null, null, false))]);

        public Task<bool> ScharfLaeuftAsync(CancellationToken ct) => Task.FromResult(false);

        public Task<int> ProbealarmAsync(IReadOnlyList<Guid> gruppen, string stufe, CancellationToken ct) => Task.FromResult(0);

        public Task StillerTestAsync(IReadOnlyCollection<Guid> konten, Guid kennung, CancellationToken ct) => Task.CompletedTask;

        public Task<IReadOnlyList<PersonGruppenDto>> PersonenAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<PersonGruppenDto>>([new(Helfer, "Helfer", [Gruppe]), new(Leiter, "Leiter", [])]);

        public Task HinweisAsync(IReadOnlyCollection<Guid> konten, string art, string titel, string text, CancellationToken ct) => Task.CompletedTask;
    }
}
