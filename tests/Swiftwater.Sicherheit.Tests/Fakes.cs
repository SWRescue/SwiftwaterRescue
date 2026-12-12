using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.SharedKernel;
using Swiftwater.Sicherheit.Application;
using Swiftwater.Sicherheit.Domain;
using Swiftwater.Umwelt.Contracts;

namespace Swiftwater.Sicherheit.Tests;

internal sealed class SpeicherFake : ISicherheitsSpeicher
{
    public Sicherheitseinstellungen Einstellungen { get; } = Sicherheitseinstellungen.Neu();

    public List<Notruf> Notrufe { get; } = [];

    public List<Wasserzeit> Wasserzeiten { get; } = [];

    public List<Totmannmeldung> Totmann { get; } = [];

    public List<Einsatzkraftzustand> Zustaende { get; } = [];

    public List<Einsatzsicherheit> Einsaetze { get; } = [];

    public List<Kaelteschutzvorgabe> Kaelteschutz { get; } = [];

    public int Gespeichert { get; private set; }

    public Task<Sicherheitseinstellungen> EinstellungenAsync(CancellationToken ct) => Task.FromResult(Einstellungen);

    public Task<Einsatzsicherheit> EinsatzAsync(Guid einsatzId, CancellationToken ct)
    {
        var e = Einsaetze.FirstOrDefault(x => x.Id == einsatzId);
        if (e is null)
        {
            e = Einsatzsicherheit.Neu(einsatzId);
            Einsaetze.Add(e);
        }

        return Task.FromResult(e);
    }

    public Task<IReadOnlyList<Notruf>> NotrufeAsync(Guid einsatzId, bool nurLaufende, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Notruf>>([.. Notrufe.Where(n => n.EinsatzId == einsatzId && (!nurLaufende || n.Laeuft))]);

    public Task<IReadOnlyList<Wasserzeit>> WasserzeitenAsync(Guid einsatzId, bool nurLaufende, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Wasserzeit>>([.. Wasserzeiten.Where(w => w.EinsatzId == einsatzId && (!nurLaufende || w.Laeuft))]);

    public Task<IReadOnlyList<Wasserzeit>> WasserzeitenAsync(IReadOnlyCollection<Guid> einsatzIds, Guid? kontoId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Wasserzeit>>([.. Wasserzeiten.Where(w => einsatzIds.Contains(w.EinsatzId) && !w.Laeuft && (kontoId is null || w.KontoId == kontoId))]);

    public Task<IReadOnlyList<Totmannmeldung>> TotmannAsync(Guid einsatzId, bool nurOffene, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Totmannmeldung>>([.. Totmann.Where(t => t.EinsatzId == einsatzId && (!nurOffene || t.Offen))]);

    public Task<IReadOnlyList<Einsatzkraftzustand>> ZustaendeAsync(Guid einsatzId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Einsatzkraftzustand>>([.. Zustaende.Where(z => z.EinsatzId == einsatzId)]);

    public Task<Einsatzkraftzustand> ZustandAsync(Guid einsatzId, Guid kontoId, CancellationToken ct)
    {
        var z = Zustaende.FirstOrDefault(x => x.EinsatzId == einsatzId && x.KontoId == kontoId);
        if (z is null)
        {
            z = Einsatzkraftzustand.Neu(einsatzId, kontoId);
            Zustaende.Add(z);
        }

        return Task.FromResult(z);
    }

    public Task<Kaelteschutzvorgabe?> KaelteschutzAsync(Guid kontoId, CancellationToken ct) =>
        Task.FromResult(Kaelteschutz.FirstOrDefault(k => k.KontoId == kontoId));

    public void Hinzufuegen(Notruf notruf) => Notrufe.Add(notruf);

    public void Hinzufuegen(Wasserzeit wasserzeit) => Wasserzeiten.Add(wasserzeit);

    public void Hinzufuegen(Totmannmeldung meldung) => Totmann.Add(meldung);

    public void Hinzufuegen(Kaelteschutzvorgabe vorgabe) => Kaelteschutz.Add(vorgabe);

    public Task PersonLoeschenAsync(Guid kontoId, CancellationToken ct)
    {
        Notrufe.RemoveAll(x => x.KontoId == kontoId);
        Wasserzeiten.RemoveAll(x => x.KontoId == kontoId);
        Kaelteschutz.RemoveAll(x => x.KontoId == kontoId);
        return Task.CompletedTask;
    }

    public Task SpeichernAsync(CancellationToken ct)
    {
        Gespeichert++;
        return Task.CompletedTask;
    }
}

internal sealed class EinsatzFake : IEinsatzZugriff
{
    public EinsatzZugriffDto? Einsatz { get; set; }

    public List<EinsatzkraftStandDto> Kraefte { get; } = [];

    public List<(string Art, IReadOnlyDictionary<string, string>? Daten)> Log { get; } = [];

    public List<(IReadOnlyCollection<Guid> Konten, string Art, string Stufe, string Text)> Meldungen { get; } = [];

    public int Geaendert { get; private set; }

    public static EinsatzZugriffDto Neu(bool leitung = true, bool teilnehmend = true, params string[] aus)
    {
        string[] alle = ["sos", "wtime", "dman", "hydro"];
        return new EinsatzZugriffDto(Guid.CreateVersion7(), Guid.CreateVersion7(), new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero), true, leitung, teilnehmend,
            [.. alle.Except(aus)], []);
    }

    public EinsatzkraftStandDto Kraft(Guid konto, string name, bool leitung = false, double? breite = null, double? laenge = null, DateTimeOffset? zeit = null,
        Guid? option = null, bool teilen = true)
    {
        var k = new EinsatzkraftStandDto(konto, name, leitung, option ?? Guid.Empty, null, teilen, breite, laenge, zeit, false);
        Kraefte.RemoveAll(x => x.KontoId == konto);
        Kraefte.Add(k);
        return k;
    }

    public Task<Result<EinsatzZugriffDto>> LadenAsync(Guid akteur, Guid einsatzId, CancellationToken ct) =>
        Task.FromResult(Einsatz?.Id == einsatzId ? Result.Erfolg(Einsatz) : (Result<EinsatzZugriffDto>)Fehler.NichtGefunden("einsatz.nicht_gefunden", "x"));

    public Task<Result<EinsatzZugriffDto>> OeffentlichAsync(string token, CancellationToken ct) =>
        Task.FromResult<Result<EinsatzZugriffDto>>(Fehler.NichtGefunden("oeffentlich.ungueltig", "Ungültig."));

    public Task LoggenAsync(Guid einsatzId, Guid? kontoId, string art, IReadOnlyDictionary<string, string>? daten, CancellationToken ct)
    {
        Log.Add((art, daten));
        return Task.CompletedTask;
    }

    public Task GeaendertAsync(Guid einsatzId, CancellationToken ct)
    {
        Geaendert++;
        return Task.CompletedTask;
    }

    public Task<Result<IReadOnlyList<EinsatzkraftStandDto>>> EinsatzkraefteAsync(Guid akteur, Guid einsatzId, CancellationToken ct) =>
        Task.FromResult(Result.Erfolg<IReadOnlyList<EinsatzkraftStandDto>>([.. Kraefte]));

    public Task MeldenAsync(IReadOnlyCollection<Guid> konten, Guid einsatzId, string art, string stufe, string titel, string text, CancellationToken ct)
    {
        Meldungen.Add((konten, art, stufe, text));
        return Task.CompletedTask;
    }
}

internal sealed class OrteFake : IEinsatzorte
{
    public List<OrtDto> Orte { get; } = [];

    public Task<IReadOnlyList<OrtDto>> PlsAsync(Guid einsatzId, CancellationToken ct) => Task.FromResult<IReadOnlyList<OrtDto>>(Orte);

    public Task<IReadOnlyList<OrtDto>> LageorteAsync(Guid einsatzId, CancellationToken ct) => Task.FromResult<IReadOnlyList<OrtDto>>(Orte);

    public Task<IReadOnlyList<OrtDto>> FesteStandorteAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<OrtDto>>(Orte);

    public Task<IReadOnlyList<BenannterOrtDto>> SchwallbetriebeAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<BenannterOrtDto>>([]);

    public Task<Swiftwater.SharedKernel.Result> SystemPlsAsync(Guid einsatzId, DateTimeOffset alarmzeit, double breite, double laenge, CancellationToken ct) =>
        Task.FromResult(Swiftwater.SharedKernel.Result.Erfolg());

    public Task<Swiftwater.SharedKernel.Result> UebungsPlsAsync(Guid einsatzId, Guid? rettlingId, int? rettlingNummer, double breite, double laenge, DateTimeOffset plsZeit, Guid? akteur, CancellationToken ct) =>
        Task.FromResult(Swiftwater.SharedKernel.Result.Erfolg());
}

internal sealed class TemperaturFake : IWassertemperatur
{
    public WassertemperaturErgebnis Ergebnis { get; set; } = new(true, null, null, null);

    public int Abrufe { get; private set; }

    public Task<WassertemperaturErgebnis> NaechsteAsync(IReadOnlyList<(double Breite, double Laenge)> punkte, double umkreisKm, CancellationToken ct)
    {
        Abrufe++;
        return Task.FromResult(Ergebnis);
    }
}
