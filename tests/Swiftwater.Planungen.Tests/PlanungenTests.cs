using Microsoft.Extensions.Time.Testing;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Contracts;
using Swiftwater.Planungen.Application;
using Swiftwater.Planungen.Contracts;
using Swiftwater.Planungen.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Planungen.Tests;

public sealed class PlanungenTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Typ = Guid.NewGuid();
    private static readonly Guid Leiter = Guid.NewGuid();
    private static readonly Guid Helfer = Guid.NewGuid();
    private static readonly Guid Gruppe = Guid.NewGuid();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static PlanungDaten Daten(bool anmeldung = false, bool aufbieten = false, bool alle = false, IReadOnlyList<Guid>? personen = null, DateTimeOffset? beginn = null) =>
        new("Übung", "Besammlung", Typ, [Leiter], [], personen ?? (aufbieten ? [] : [Helfer]), alle, anmeldung || beginn is not null, beginn ?? (anmeldung ? Jetzt.AddDays(1) : null), null, null, null, anmeldung, true, [], null, aufbieten);

    [Fact]
    public void Planung_prueft_Angaben()
    {
        Assert.True(Planung.Neu(Daten(), Leiter, Jetzt).IstErfolg);
        Assert.Equal("planungen.titel", Planung.Neu(Daten() with { Titel = " " }, Leiter, Jetzt).Fehler!.Code);
        Assert.Equal("planungen.leitung", Planung.Neu(Daten() with { Uebungsleitung = [] }, Leiter, Jetzt).Fehler!.Code);
        Assert.Equal("planungen.aufgebot", Planung.Neu(Daten(personen: []), Leiter, Jetzt).Fehler!.Code);
        Assert.Equal("planungen.beginn", Planung.Neu(Daten() with { ImPlan = true }, Leiter, Jetzt).Fehler!.Code);
        Assert.Equal("planungen.ende", Planung.Neu(Daten(beginn: Jetzt) with { Ende = Jetzt.AddHours(-1) }, Leiter, Jetzt).Fehler!.Code);
        Assert.Equal("planungen.anmeldung_ohne_plan", Planung.Neu(Daten() with { AnmeldungAn = true }, Leiter, Jetzt).Fehler!.Code);
        Assert.Equal("planungen.anmeldeschluss", Planung.Neu(Daten(anmeldung: true) with { Anmeldeschluss = Jetzt.AddDays(2) }, Leiter, Jetzt).Fehler!.Code);
        Assert.Equal("planungen.anmeldung_gruppen", Planung.Neu(Daten(anmeldung: true) with { AnmeldungFuerAlle = false }, Leiter, Jetzt).Fehler!.Code);

        // Nur mit Anmeldung und «Angemeldete aufbieten» darf das Aufgebot leer sein.
        Assert.True(Planung.Neu(Daten(anmeldung: true, aufbieten: true), Leiter, Jetzt).IstErfolg);

        // Die Übungsleitung wird nicht zusätzlich aufgeboten.
        var p = Planung.Neu(Daten(personen: [Helfer, Leiter]), Leiter, Jetzt).Wert;
        Assert.Equal([Helfer], p.Personen);
    }

    [Fact]
    public void Uebungsplan_Anmeldung_Kopie_und_Zuruecksetzen()
    {
        var p = Planung.Neu(Daten(anmeldung: true) with { AnmeldungFuerAlle = false, AnmeldungGruppen = [Gruppe], Anmeldeschluss = Jetzt.AddHours(6) }, Leiter, Jetzt).Wert;
        Assert.True(p.SichtbarImPlan(Jetzt));
        Assert.False(p.SichtbarImPlan(Jetzt.AddDays(1).AddHours(13)));
        Assert.True(p.AnmeldungOffen(Jetzt));
        Assert.False(p.AnmeldungOffen(Jetzt.AddHours(7)));
        Assert.True(p.DarfAnmelden([Gruppe]));
        Assert.False(p.DarfAnmelden([Guid.NewGuid()]));

        Assert.True(p.Starten(Guid.NewGuid(), Leiter, Jetzt).IstErfolg);
        Assert.False(p.AnmeldungOffen(Jetzt));
        Assert.True(p.SichtbarImPlan(Jetzt.AddDays(5)));
        Assert.Equal("planungen.gestartet", p.Aendern(Daten()).Fehler!.Code);

        var kopie = p.Kopieren(Helfer, Jetzt);
        Assert.False(kopie.IstGestartet);
        Assert.False(kopie.ImPlan);
        Assert.Equal("Übung (Kopie)", kopie.Titel);

        Assert.Equal("planungen.laeuft", p.Zuruecksetzen(true).Fehler!.Code);
        Assert.True(p.Zuruecksetzen(false).IstErfolg);
        Assert.False(p.IstGestartet);
        Assert.Equal("planungen.nicht_gestartet", p.Zuruecksetzen(false).Fehler!.Code);
    }

    [Fact]
    public async Task Start_nur_durch_Uebungsleitung_mit_den_Angemeldeten()
    {
        var w = new Welt();
        var p = Planung.Neu(Daten(anmeldung: true, aufbieten: true, alle: true), Leiter, Jetzt).Wert;
        w.Planungen.Add(p);
        var andere = Guid.NewGuid();
        w.Anmeldungen.Add(Anmeldung.Neu(p.Id, Helfer, true, null, Jetzt).Wert);
        w.Anmeldungen.Add(Anmeldung.Neu(p.Id, andere, false, "Ferien", Jetzt).Wert);

        Assert.Equal("planungen.nicht_gefunden", (await w.Handler.Handle(new PlanungStartenBefehl(p.Id, Helfer), Ct)).Fehler!.Code);

        var r = await w.Handler.Handle(new PlanungStartenBefehl(p.Id, Leiter), Ct);
        Assert.True(r.IstErfolg);
        var start = Assert.Single(w.Starts);
        Assert.False(start.Alle);
        Assert.Equal([Helfer], start.Personen);
        Assert.Equal([Leiter], start.Uebungsleitung);
        Assert.True(p.IstGestartet);
        Assert.Equal("planungen.gestartet", (await w.Handler.Handle(new PlanungStartenBefehl(p.Id, Leiter), Ct)).Fehler!.Code);
    }

    [Fact]
    public async Task Plan_zeigt_Namen_nur_der_Uebungsleitung()
    {
        var w = new Welt();
        var p = Planung.Neu(Daten(anmeldung: true, aufbieten: true), Leiter, Jetzt).Wert;
        w.Planungen.Add(p);
        Assert.True((await w.Handler.Handle(new PlanungsanmeldungBefehl(p.Id, Helfer, new PlanungsanmeldungAnfrage(true, "komme später")), Ct)).IstErfolg);

        var helfer = (await w.Handler.Handle(new MeinePlanungenAbfrage(Helfer), Ct)).Wert;
        Assert.Empty(helfer.Startbar);
        var stand = Assert.Single(helfer.Plan).Anmeldung!;
        Assert.Equal(true, stand.Meine);
        Assert.Null(stand.Liste);

        var leiter = (await w.Handler.Handle(new MeinePlanungenAbfrage(Leiter), Ct)).Wert;
        Assert.Single(leiter.Startbar);
        Assert.Equal("Helfer", Assert.Single(Assert.Single(leiter.Plan).Anmeldung!.Liste!).Name);

        // Zurückziehen löscht die Antwort.
        Assert.True((await w.Handler.Handle(new PlanungsanmeldungBefehl(p.Id, Helfer, new PlanungsanmeldungAnfrage(null, null)), Ct)).IstErfolg);
        Assert.Empty(w.Anmeldungen);
    }

    private sealed class Welt : IPlanungenSpeicher, IEinsatzkonfiguration, IGruppenVerzeichnis, IMitgliederVerzeichnis, IBerechtigungen, ISystemstart, IPlanungsstart
    {
        public Welt() => Handler = new PlanungenMitglieder(this, this, this, this, this, this, this, new FakeTimeProvider(Jetzt));

        public PlanungenMitglieder Handler { get; }

        public List<Planung> Planungen { get; } = [];

        public List<Anmeldung> Anmeldungen { get; } = [];

        public List<Planungsstart> Starts { get; } = [];

        public Task<IReadOnlyList<Planung>> PlanungenAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Planung>>([.. Planungen]);

        public Task<Planung?> PlanungAsync(Guid id, CancellationToken ct) => Task.FromResult(Planungen.FirstOrDefault(p => p.Id == id));

        public Task<IReadOnlyList<Anmeldung>> AnmeldungenAsync(IReadOnlyCollection<Guid> planungIds, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Anmeldung>>([.. Anmeldungen.Where(a => planungIds.Contains(a.PlanungId))]);

        public Task<IReadOnlyList<Anmeldung>> AnmeldungenVonAsync(Guid kontoId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Anmeldung>>([.. Anmeldungen.Where(a => a.KontoId == kontoId)]);

        public void Hinzufuegen<T>(T eintrag)
            where T : class
        {
            if (eintrag is Anmeldung a)
            {
                Anmeldungen.Add(a);
            }
            else if (eintrag is Planung p)
            {
                Planungen.Add(p);
            }
        }

        public void Entfernen<T>(T eintrag)
            where T : class
        {
            if (eintrag is Anmeldung a)
            {
                Anmeldungen.Remove(a);
            }
            else if (eintrag is Planung p)
            {
                Planungen.Remove(p);
            }
        }

        public Task SpeichernAsync(CancellationToken ct) => Task.CompletedTask;

        public Task<EinsatztypDto?> EinsatztypAsync(Guid id, CancellationToken ct) =>
            Task.FromResult<EinsatztypDto?>(new(id, "Übung", "#1d7fd1", "Primaer", "Normal", null, null, "Normal", "Normal", false, false, false, true, true, true, "Kein", null, "standard", [], [], [], [], 0, true));

        public Task<bool> FunktionAnAsync(Guid einsatztypId, string funktion, CancellationToken ct) => Task.FromResult(true);

        public Task<bool> DarfStartenAsync(Guid kontoId, Guid einsatztypId, CancellationToken ct) => Task.FromResult(true);

        public Task<EinsatzkonfigurationDto> KonfigurationAsync(CancellationToken ct) => throw new NotSupportedException();

        public Task<VorlageExterneDto?> VorlageAsync(Guid id, CancellationToken ct) => Task.FromResult<VorlageExterneDto?>(null);

        public Task<IReadOnlyList<GruppeDto>> GruppenAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<GruppeDto>>([new GruppeDto(Gruppe, "Boot", "#ff0000", false, true, [Helfer])]);

        public Task<IReadOnlyList<MitgliedKurz>> ImMandantAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<MitgliedKurz>>([new(Leiter, "Leiter", "leiter", MitgliedStatus.Aktiv), new(Helfer, "Helfer", "helfer", MitgliedStatus.Aktiv)]);

        public Task<IReadOnlyList<Guid>> MandantenAsync(Guid kontoId, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<Berechtigung> ImMandantAsync(Guid kontoId, CancellationToken ct) => Task.FromResult(Berechtigung.Keine);

        public Task<Guid?> LaufenderEinsatzAsync(Guid einsatztypId, CancellationToken ct) => Task.FromResult<Guid?>(null);

        public Task<Result<Guid>> StartenAsync(Systemstart start, CancellationToken ct) => throw new NotSupportedException();

        public Task<SystemEinsatzDto?> EinsatzAsync(Guid einsatzId, CancellationToken ct) =>
            Task.FromResult<SystemEinsatzDto?>(new(einsatzId, Typ, "Übung", true, Jetzt, []));

        public Task<IReadOnlyList<EinsatzkraftStandDto>> EinsatzkraefteAsync(Guid einsatzId, CancellationToken ct) => Task.FromResult<IReadOnlyList<EinsatzkraftStandDto>>([]);

        public Task<Result<Guid>> StartenAsync(Planungsstart start, CancellationToken ct)
        {
            Starts.Add(start);
            return Task.FromResult(Result<Guid>.Erfolg(Guid.NewGuid()));
        }
    }
}
