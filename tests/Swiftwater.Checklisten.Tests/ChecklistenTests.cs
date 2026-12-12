using Microsoft.Extensions.Time.Testing;
using Swiftwater.Checklisten.Application;
using Swiftwater.Checklisten.Contracts;
using Swiftwater.Checklisten.Domain;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Mittel.Contracts;
using Swiftwater.Organisation.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Checklisten.Tests;

public sealed class ChecklistenTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Typ = Guid.NewGuid();
    private static readonly Guid Rolle = Guid.NewGuid();
    private static readonly Guid Person = Guid.NewGuid();
    private static readonly Guid Art = Guid.NewGuid();
    private static readonly FahrzeugEintrag Boot = new(Guid.NewGuid(), "Boot 1", Art, "B1", 0);
    private static readonly FahrzeugEintrag Boot2 = new(Guid.NewGuid(), "Boot 2", Art, "B2", 1);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Checkliste Vorlage(string zeitpunkt = Checklistenkatalog.Annehmen, string ziel = Checklistenkatalog.Alle, IReadOnlyList<Guid>? rollen = null, IReadOnlyList<Guid>? typen = null) =>
        Checkliste.Neu(0, "Material", null, [new Punkt(string.Empty, "Helm", Checklistenkatalog.Haken), new Punkt(string.Empty, "Seile", Checklistenkatalog.Zahl)], typen ?? [], ziel, rollen ?? [], zeitpunkt).Wert;

    [Fact]
    public void Vorlage_prueft_Punkte_und_vergibt_Kennungen()
    {
        var c = Vorlage();
        Assert.Equal(2, c.Punkte.Count);
        Assert.All(c.Punkte, p => Assert.Equal(8, p.Id.Length));
        Assert.NotEqual(c.Punkte[0].Id, c.Punkte[1].Id);

        var id = c.Punkte[0].Id;
        Assert.True(c.Aendern("Material", null, [new Punkt(id, "Helm", "haken")], [], "alle", [], "abfahrt", true).IstErfolg);
        Assert.Equal(id, c.Punkte[0].Id);

        Assert.False(Checkliste.Neu(0, "Leer", null, [], [], "alle", [], "annehmen").IstErfolg);
        Assert.False(Checkliste.Neu(0, "X", null, [new Punkt(string.Empty, "A", "datum")], [], "alle", [], "annehmen").IstErfolg);
        Assert.False(Checkliste.Neu(0, "X", null, [new Punkt(string.Empty, "A", "haken")], [], "rollen", [], "annehmen").IstErfolg);
        Assert.False(Checkliste.Neu(0, "X", null, [new Punkt(string.Empty, "A", "haken")], [], "alle", [], "periodisch").IstErfolg);
        var zuViele = Enumerable.Range(0, Checkliste.PunkteMax + 1).Select(i => new Punkt(string.Empty, $"P{i}", "haken")).ToList();
        Assert.False(Checkliste.Neu(0, "X", null, zuViele, [], "alle", [], "annehmen").IstErfolg);
    }

    [Fact]
    public void Vorlage_gilt_je_Einsatztyp_und_Spezialrolle()
    {
        Assert.True(Vorlage().GiltFuer(Typ, null));
        Assert.True(Vorlage(typen: [Typ]).GiltFuer(Typ, null));
        Assert.False(Vorlage(typen: [Guid.NewGuid()]).GiltFuer(Typ, null));
        var r = Vorlage(ziel: "rollen", rollen: [Rolle]);
        Assert.True(r.GiltFuer(Typ, Rolle));
        Assert.False(r.GiltFuer(Typ, null));
        Assert.False(r.GiltFuer(Typ, Guid.NewGuid()));
        r.Deaktivieren();
        Assert.False(r.GiltFuer(Typ, Rolle));
    }

    [Fact]
    public void Lauf_prueft_Werte_und_sperrt_nach_Erledigt()
    {
        var c = Vorlage();
        var l = Checklistenlauf.Neu(c, Guid.NewGuid(), Person, Jetzt);
        Assert.True(l.Setzen(c.Punkte[0].Id, "true", Person, Jetzt).IstErfolg);
        Assert.Equal("1", l.Werte.Single().Wert);
        Assert.True(l.Setzen(c.Punkte[1].Id, "3.5", Person, Jetzt).IstErfolg);
        Assert.Equal("checklisten.zahl", l.Setzen(c.Punkte[1].Id, "drei", Person, Jetzt).Fehler!.Code);
        Assert.Equal("checklisten.punkt_fehlt", l.Setzen("xyz", "1", Person, Jetzt).Fehler!.Code);
        Assert.True(l.Setzen(c.Punkte[0].Id, string.Empty, Person, Jetzt).IstErfolg);
        Assert.Single(l.Werte);

        l.Abschliessen(Person, Jetzt);
        Assert.Equal("checklisten.erledigt", l.Setzen(c.Punkte[0].Id, "1", Person, Jetzt).Fehler!.Code);
        Assert.False(Mangel.Melden(l, c.Punkte[0].Id, "kaputt", false, Person, Jetzt).IstErfolg);
        l.WiederOeffnen();
        var m = Mangel.Melden(l, c.Punkte[0].Id, "  kaputt ", true, Person, Jetzt);
        Assert.True(m.IstErfolg);
        Assert.Equal("kaputt", m.Wert.Bemerkung);
        Assert.Equal("Helm", m.Wert.Punkt);
        Assert.False(Mangel.Melden(l, c.Punkte[0].Id, " ", false, Person, Jetzt).IstErfolg);
    }

    [Fact]
    public async Task Im_Einsatz_Listen_ausfuellen_und_Maengel_melden()
    {
        var w = new Welt();
        var annehmen = w.Vorlage(Vorlage());
        w.Vorlage(Vorlage(Checklistenkatalog.Ende));
        w.Vorlage(Vorlage(ziel: "rollen", rollen: [Guid.NewGuid()]));

        var listen = await w.Handler.Handle(new EinsatzChecklistenAbfrage(Person, w.Einsatz), Ct);
        Assert.Equal(annehmen.Id, Assert.Single(listen.Wert.Listen).ChecklisteId);

        var punkt = annehmen.Punkte[0].Id;
        var r = await w.Handler.Handle(new PunktSetzenBefehl(Person, w.Einsatz, annehmen.Id, punkt, "1"), Ct);
        Assert.True(r.Wert.Begonnen);
        Assert.Equal("1", r.Wert.Punkte[0].Wert);

        r = await w.Handler.Handle(new MangelMeldenBefehl(Person, w.Einsatz, annehmen.Id, new MangelAnfrage(punkt, "Riss", true)), Ct);
        var mangel = Assert.Single(r.Wert.Punkte[0].Maengel);
        Assert.True(mangel.Zurueckziehbar);
        Assert.Contains(w.Log, l => l.Art == "checkliste_mangel" && l.Daten["bemerkung"] == "Riss");

        Assert.False((await w.Handler.Handle(new MangelZurueckziehenBefehl(Guid.NewGuid(), w.Einsatz, mangel.Id), Ct)).IstErfolg);

        r = await w.Handler.Handle(new ChecklisteErledigtBefehl(Person, w.Einsatz, annehmen.Id, true), Ct);
        Assert.NotNull(r.Wert.Erledigt);
        Assert.False(r.Wert.Punkte[0].Maengel[0].Zurueckziehbar);
        Assert.Equal("checklisten.erledigt", (await w.Handler.Handle(new MangelZurueckziehenBefehl(Person, w.Einsatz, mangel.Id), Ct)).Fehler!.Code);

        await w.Handler.Handle(new ChecklisteErledigtBefehl(Person, w.Einsatz, annehmen.Id, false), Ct);
        r = await w.Handler.Handle(new MangelZurueckziehenBefehl(Person, w.Einsatz, mangel.Id), Ct);
        Assert.Empty(r.Wert.Punkte[0].Maengel);
        Assert.Equal(1, (await w.Speicher.AusgefuelltAsync(Ct))[annehmen.Id]);
    }

    [Fact]
    public async Task Nur_Teilnehmende_und_nur_mit_eingeschalteter_Funktion()
    {
        var w = new Welt { Teilnehmend = false };
        Assert.Equal("checklisten.kein_zugriff", (await w.Handler.Handle(new EinsatzChecklistenAbfrage(Person, w.Einsatz), Ct)).Fehler!.Code);
        w = new Welt { Funktionen = [] };
        Assert.Equal("checklisten.funktion_aus", (await w.Handler.Handle(new EinsatzChecklistenAbfrage(Person, w.Einsatz), Ct)).Fehler!.Code);
    }

    [Fact]
    public async Task Listen_nach_Einsatzende_bis_30_Tage()
    {
        var w = new Welt { Laeuft = false };
        var ende = w.Vorlage(Vorlage(Checklistenkatalog.Ende));
        w.Vorlage(Vorlage());
        w.Beendet.Add(new BeendeteTeilnahmeDto(w.Einsatz, Typ, "Fluss", "Person im Wasser", Jetzt.AddDays(-2), null, ["check"]));

        var meine = await w.Handler.Handle(new MeineChecklistenAbfrage(Person), Ct);
        Assert.Equal(ende.Id, Assert.Single(meine.Wert.Listen).Liste.ChecklisteId);

        var listen = await w.Handler.Handle(new EinsatzChecklistenAbfrage(Person, w.Einsatz), Ct);
        Assert.Equal(ende.Id, Assert.Single(listen.Wert.Listen).ChecklisteId);
        Assert.False((await w.Handler.Handle(new PunktSetzenBefehl(Person, w.Einsatz, w.Vorlagen[1].Id, w.Vorlagen[1].Punkte[0].Id, "1"), Ct)).IstErfolg);

        await w.Handler.Handle(new ChecklisteErledigtBefehl(Person, w.Einsatz, ende.Id, true), Ct);
        Assert.Empty((await w.Handler.Handle(new MeineChecklistenAbfrage(Person), Ct)).Wert.Listen);

        w.Beendet.Clear();
        Assert.Equal("checklisten.abgelaufen", (await w.Handler.Handle(new EinsatzChecklistenAbfrage(Person, w.Einsatz), Ct)).Fehler!.Code);
    }

    private static Checkliste Fahrzeugliste(string zeitpunkt = Checklistenkatalog.Abfahrt, int? intervall = null, IReadOnlyList<Guid>? gruppen = null) =>
        Checkliste.Neu(0, "Boot", null, [new Punkt(string.Empty, "Motor", Checklistenkatalog.Haken)], [], Checklistenkatalog.Fahrzeuge, [], zeitpunkt, new Fahrzeugvorgaben([Art], intervall, gruppen ?? [])).Wert;

    [Fact]
    public void Fahrzeugliste_gilt_je_Fahrzeugart_und_periodisch_nur_mit_Intervall()
    {
        var f = Fahrzeugliste();
        Assert.True(f.GiltFuerFahrzeug(Typ, Art));
        Assert.False(f.GiltFuerFahrzeug(Typ, Guid.NewGuid()));
        Assert.False(f.GiltFuer(Typ, null));
        Assert.False(Checkliste.Neu(0, "X", null, [new Punkt(string.Empty, "A", "haken")], [], "fahrzeuge", [], "abfahrt").IstErfolg);
        Assert.False(Checkliste.Neu(0, "X", null, [new Punkt(string.Empty, "A", "haken")], [], "fahrzeuge", [], "periodisch", new Fahrzeugvorgaben([Art], 0, [])).IstErfolg);
        var p = Fahrzeugliste(Checklistenkatalog.Periodisch, 30);
        Assert.True(p.PeriodischFuer(Art));
        Assert.False(p.GiltFuerFahrzeug(Typ, Art));
        Assert.Equal(30, p.IntervallTage);
    }

    [Fact]
    public async Task Fahrzeugliste_im_Einsatz_gilt_fuer_die_Besatzung_und_meldet_Maengel_ans_Fahrzeug()
    {
        var w = new Welt { MeinFahrzeug = Boot.Id };
        var v = w.Vorlage(Fahrzeugliste());
        var d = (await w.Handler.Handle(new EinsatzChecklistenAbfrage(Person, w.Einsatz), Ct)).Wert;
        var eigen = Assert.Single(d.Listen);
        Assert.Equal(Boot.Id, eigen.FahrzeugId);
        Assert.Equal("Boot 1", eigen.Fahrzeug);
        Assert.Equal(Boot2.Id, Assert.Single(d.Weitere).FahrzeugId);

        var punkt = v.Punkte[0].Id;
        var m = await w.Handler.Handle(new MangelMeldenBefehl(Person, w.Einsatz, v.Id, new MangelAnfrage(punkt, "Startet nicht", true), Boot2.Id), Ct);
        Assert.True(m.IstErfolg);
        Assert.Equal(Boot2.Id, m.Wert.FahrzeugId);
        var gemeldet = Assert.Single(w.Fahrzeugmaengel);
        Assert.Equal(Boot2.Id, gemeldet.Fahrzeug);
        Assert.Contains("Startet nicht", gemeldet.Text);

        var mangel = m.Wert.Punkte[0].Maengel[0];
        Assert.True((await w.Handler.Handle(new MangelZurueckziehenBefehl(Person, w.Einsatz, mangel.Id), Ct)).IstErfolg);
        Assert.Empty(w.Fahrzeugmaengel);
        Assert.Single(w.Speicher.Laeufe, l => l.FahrzeugId == Boot2.Id);
    }

    [Fact]
    public async Task Periodische_Kontrolle_ist_nach_dem_Erledigen_erst_wieder_nach_n_Tagen_faellig()
    {
        var w = new Welt { Recht = true };
        var v = w.Vorlage(Fahrzeugliste(Checklistenkatalog.Periodisch, 7));
        var meine = (await w.Handler.Handle(new MeineChecklistenAbfrage(Person), Ct)).Wert;
        Assert.Equal(2, meine.Kontrollen.Count);
        Assert.All(meine.Kontrollen, k => Assert.Null(k.Faellig));

        var r = await w.Handler.Handle(new ChecklisteErledigtBefehl(Person, Guid.Empty, v.Id, true, Boot.Id), Ct);
        Assert.NotNull(r.Wert.Erledigt);
        meine = (await w.Handler.Handle(new MeineChecklistenAbfrage(Person), Ct)).Wert;
        Assert.Equal(Boot2.Id, Assert.Single(meine.Kontrollen).Liste.FahrzeugId);

        var k = new FahrzeugkontrollenKalender(w.Kontrollen, new FakeTimeProvider(Jetzt));
        var eintraege = await k.EintraegeAsync(Person, Jetzt.AddDays(-1), Jetzt.AddDays(10), Ct);
        Assert.Contains(eintraege, e => e.Bezug == Boot.Id && e.Von == Jetzt.AddDays(7) && e.Stand is null);
        Assert.Contains(eintraege, e => e.Bezug == Boot2.Id && e.Stand == "ueberfaellig");

        // Wieder setzen beginnt eine neue Kontrolle; ohne Recht und ohne Gruppe nicht zuständig.
        Assert.True((await w.Handler.Handle(new PunktSetzenBefehl(Person, Guid.Empty, v.Id, v.Punkte[0].Id, "1", Boot.Id), Ct)).IstErfolg);
        Assert.Equal(2, w.Speicher.Laeufe.Count(l => l.FahrzeugId == Boot.Id));
        var ohne = new Welt();
        ohne.Vorlage(Fahrzeugliste(Checklistenkatalog.Periodisch, 7));
        Assert.Empty((await ohne.Handler.Handle(new MeineChecklistenAbfrage(Person), Ct)).Wert.Kontrollen);
        Assert.Equal("checklisten.nicht_zustaendig", (await ohne.Handler.Handle(new ChecklisteErledigtBefehl(Person, Guid.Empty, ohne.Vorlagen[0].Id, true, Boot.Id), Ct)).Fehler!.Code);
    }

    [Fact]
    public async Task Periodische_Kontrolle_gilt_fuer_die_gewaehlten_Gruppen()
    {
        var gruppe = Guid.NewGuid();
        var w = new Welt();
        w.Vorlage(Fahrzeugliste(Checklistenkatalog.Periodisch, 7, [gruppe]));
        Assert.Empty((await w.Handler.Handle(new MeineChecklistenAbfrage(Person), Ct)).Wert.Kontrollen);
        w.Gruppen.Add(new GruppeDto(gruppe, "Boote", "#000000", false, true, [Person]));
        Assert.Equal(2, (await w.Handler.Handle(new MeineChecklistenAbfrage(Person), Ct)).Wert.Kontrollen.Count);
    }

    [Fact]
    public async Task Verwaltung_loescht_benutzte_Vorlagen_nicht()
    {
        var w = new Welt();
        var v = new ChecklistenVerwaltung(w.Speicher);
        var neu = await v.Handle(new ChecklisteNeuBefehl(new ChecklisteAnfrage("Abfahrt", null, [new ChecklistenpunktDto(null, "Tank", "haken")], null, "alle", null, "abfahrt", null)), Ct);
        var zwei = await v.Handle(new ChecklisteNeuBefehl(new ChecklisteAnfrage("Nachher", null, [new ChecklistenpunktDto(null, "Reinigen", "haken")], null, "alle", null, "ende", null)), Ct);
        Assert.Equal(1, zwei.Wert.Reihenfolge);

        Assert.True((await v.Handle(new ChecklistenEinordnenBefehl([zwei.Wert.Id, neu.Wert.Id]), Ct)).IstErfolg);
        Assert.False((await v.Handle(new ChecklistenEinordnenBefehl([zwei.Wert.Id]), Ct)).IstErfolg);
        Assert.Equal(zwei.Wert.Id, (await v.Handle(new ChecklistenAbfrage(), Ct)).Wert[0].Id);

        await w.Handler.Handle(new PunktSetzenBefehl(Person, w.Einsatz, neu.Wert.Id, neu.Wert.Punkte[0].Id!, "1"), Ct);
        await v.Handle(new ChecklisteLoeschenBefehl(neu.Wert.Id), Ct);
        await v.Handle(new ChecklisteLoeschenBefehl(zwei.Wert.Id), Ct);
        var rest = Assert.Single((await v.Handle(new ChecklistenAbfrage(), Ct)).Wert);
        Assert.False(rest.Aktiv);
        Assert.Equal(1, rest.Ausgefuellt);
    }

    private sealed class Welt : IEinsatzZugriff, ITeilnahmeVerlauf, IMitgliedernamen, IFahrzeugVerzeichnis, IBerechtigungen, IGruppenVerzeichnis
    {
        public Welt()
        {
            Kontrollen = new Fahrzeugkontrollen(Speicher, this, this, this);
            Handler = new ChecklistenAusfuellen(Speicher, this, this, this, this, Kontrollen, new FakeTimeProvider(Jetzt));
        }

        public Guid? MeinFahrzeug { get; init; }

        public bool Recht { get; init; }

        public List<GruppeDto> Gruppen { get; } = [];

        public List<(Guid Id, Guid Fahrzeug, string Text)> Fahrzeugmaengel { get; } = [];

        public Fahrzeugkontrollen Kontrollen { get; }

        public Task<IReadOnlyList<FahrzeugEintrag>> FahrzeugeAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<FahrzeugEintrag>>([Boot, Boot2]);

        public Task<Guid?> FahrzeugImEinsatzAsync(Guid einsatzId, Guid kontoId, CancellationToken ct) => Task.FromResult(MeinFahrzeug);

        public Task<Guid?> MangelMeldenAsync(Guid fahrzeugId, string text, bool einsatzrelevant, Guid von, CancellationToken ct)
        {
            var id = Guid.NewGuid();
            Fahrzeugmaengel.Add((id, fahrzeugId, text));
            return Task.FromResult<Guid?>(id);
        }

        public Task MangelEntfernenAsync(Guid mangelId, CancellationToken ct)
        {
            Fahrzeugmaengel.RemoveAll(m => m.Id == mangelId);
            return Task.CompletedTask;
        }

        public Task<Berechtigung> ImMandantAsync(Guid kontoId, CancellationToken ct) =>
            Task.FromResult(new Berechtigung(true, false, false, Recht ? new HashSet<string> { Rechte.ChecklistenVerwalten } : new HashSet<string>()));

        public Task<IReadOnlyList<GruppeDto>> GruppenAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<GruppeDto>>([.. Gruppen]);

        public Guid Einsatz { get; } = Guid.NewGuid();

        public bool Laeuft { get; init; } = true;

        public bool Teilnehmend { get; init; } = true;

        public IReadOnlyList<string> Funktionen { get; init; } = ["check"];

        public List<BeendeteTeilnahmeDto> Beendet { get; } = [];

        public List<(string Art, IReadOnlyDictionary<string, string> Daten)> Log { get; } = [];

        public Speicher Speicher { get; } = new();

        public List<Checkliste> Vorlagen => Speicher.Vorlagen;

        public ChecklistenAusfuellen Handler { get; }

        public Checkliste Vorlage(Checkliste c)
        {
            c.Einordnen(Speicher.Vorlagen.Count);
            Speicher.Vorlagen.Add(c);
            return c;
        }

        public Task<Result<EinsatzZugriffDto>> LadenAsync(Guid akteur, Guid einsatzId, CancellationToken ct) =>
            Task.FromResult<Result<EinsatzZugriffDto>>(new EinsatzZugriffDto(einsatzId, Typ, Jetzt, Laeuft, false, Teilnehmend && Laeuft, Funktionen, []));

        public Task<Result<EinsatzZugriffDto>> OeffentlichAsync(string token, CancellationToken ct) =>
            Task.FromResult<Result<EinsatzZugriffDto>>(Fehler.NichtGefunden("oeffentlich.ungueltig", "Ungültig."));

        public Task LoggenAsync(Guid einsatzId, Guid? kontoId, string art, IReadOnlyDictionary<string, string>? daten, CancellationToken ct)
        {
            Log.Add((art, daten ?? new Dictionary<string, string>()));
            return Task.CompletedTask;
        }

        public Task GeaendertAsync(Guid einsatzId, CancellationToken ct) => Task.CompletedTask;

        public Task<Result<IReadOnlyList<EinsatzkraftStandDto>>> EinsatzkraefteAsync(Guid akteur, Guid einsatzId, CancellationToken ct) =>
            Task.FromResult(Result<IReadOnlyList<EinsatzkraftStandDto>>.Erfolg([new EinsatzkraftStandDto(Person, "P", false, Guid.NewGuid(), null, false, null, null, null, false)]));

        public Task MeldenAsync(IReadOnlyCollection<Guid> konten, Guid einsatzId, string art, string stufe, string titel, string text, CancellationToken ct) => Task.CompletedTask;

        public Task<IReadOnlyList<BeendeteTeilnahmeDto>> BeendeteAsync(Guid kontoId, DateTimeOffset seit, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<BeendeteTeilnahmeDto>>([.. Beendet.Where(b => b.Beendet >= seit)]);

        public Task<IReadOnlyDictionary<Guid, string>> NamenAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<Guid, string>>(new Dictionary<Guid, string> { [Person] = "Person" });
    }

    private sealed class Speicher : IChecklistenSpeicher
    {
        public List<Checkliste> Vorlagen { get; } = [];

        public List<Checklistenlauf> Laeufe { get; } = [];

        public List<Mangel> Maengel { get; } = [];

        public Task<IReadOnlyList<Checkliste>> ChecklistenAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Checkliste>>([.. Vorlagen]);

        public Task<Checkliste?> ChecklisteAsync(Guid id, CancellationToken ct) => Task.FromResult(Vorlagen.FirstOrDefault(v => v.Id == id));

        public Task<IReadOnlyDictionary<Guid, int>> AusgefuelltAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<Guid, int>>(Laeufe.GroupBy(l => l.ChecklisteId).ToDictionary(g => g.Key, g => g.Count()));

        public Task<IReadOnlyList<Checklistenlauf>> LaeufeAsync(Guid kontoId, IReadOnlyCollection<Guid> einsatzIds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Checklistenlauf>>([.. Laeufe.Where(l => l.KontoId == kontoId && einsatzIds.Contains(l.EinsatzId))]);

        public Task<IReadOnlyList<Checklistenlauf>> EinsatzlaeufeAsync(Guid einsatzId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Checklistenlauf>>([.. Laeufe.Where(l => l.EinsatzId == einsatzId)]);

        public Task<IReadOnlyList<Mangel>> MaengelAsync(IReadOnlyCollection<Guid> laufIds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Mangel>>([.. Maengel.Where(m => laufIds.Contains(m.LaufId))]);

        public Task<Mangel?> MangelAsync(Guid id, CancellationToken ct) => Task.FromResult(Maengel.FirstOrDefault(m => m.Id == id));

        public Task<IReadOnlyList<Checklistenlauf>> KontrollenAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Checklistenlauf>>([.. Laeufe.Where(l => l.EinsatzId == Guid.Empty)]);

        public Task<Checklistenlauf?> LaufAsync(Guid id, CancellationToken ct) => Task.FromResult(Laeufe.FirstOrDefault(l => l.Id == id));

        public void Hinzufuegen<T>(T eintrag)
            where T : class
        {
            switch (eintrag)
            {
                case Checkliste c: Vorlagen.Add(c); break;
                case Checklistenlauf l: Laeufe.Add(l); break;
                case Mangel m: Maengel.Add(m); break;
            }
        }

        public void Entfernen<T>(T eintrag)
            where T : class
        {
            switch (eintrag)
            {
                case Checkliste c: Vorlagen.Remove(c); break;
                case Checklistenlauf l: Laeufe.Remove(l); break;
                case Mangel m: Maengel.Remove(m); break;
            }
        }

        public Task SpeichernAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
