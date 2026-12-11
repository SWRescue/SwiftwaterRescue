using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Geodaten.Contracts;
using Swiftwater.Lage.Application;
using Swiftwater.Lage.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Tests;

internal sealed class SpeicherFake : ILageSpeicher
{
    public List<Einsatzlage> Lagen { get; } = [];

    public List<Markierung> Markierungen { get; } = [];

    public List<Absuche> Absuche { get; } = [];

    public List<Standortkategorie> Kategorien { get; } = [];

    public List<Standorteigenschaft> Eigenschaften { get; } = [];

    public List<FesterStandort> Standorte { get; } = [];

    public Lageeinstellungen Einstellungen { get; } = Lageeinstellungen.Neu();

    public int Gespeichert { get; private set; }

    public Task<Einsatzlage?> LageAsync(Guid einsatzId, CancellationToken ct) => Task.FromResult(Lagen.FirstOrDefault(l => l.Id == einsatzId));

    public Task<IReadOnlyList<Markierung>> MarkierungenAsync(Guid einsatzId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Markierung>>([.. Markierungen.Where(m => m.EinsatzId == einsatzId && m.Entfernt is null)]);

    public Task<IReadOnlyList<Markierung>> AlleMarkierungenAsync(Guid einsatzId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Markierung>>([.. Markierungen.Where(m => m.EinsatzId == einsatzId)]);

    public Task<Markierung?> MarkierungAsync(Guid einsatzId, Guid id, CancellationToken ct) =>
        Task.FromResult(Markierungen.FirstOrDefault(m => m.EinsatzId == einsatzId && m.Id == id));

    public Task<(int Anzahl, DateTimeOffset? Letzte)> AbsuchestandAsync(Guid einsatzId, CancellationToken ct)
    {
        var z = Absuche.Where(a => a.EinsatzId == einsatzId).ToList();
        return Task.FromResult((z.Count, z.Count == 0 ? (DateTimeOffset?)null : z.Max(a => a.Zeit)));
    }

    public Task<IReadOnlyList<Absuche>> AbsucheAsync(Guid einsatzId, DateTimeOffset seit, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Absuche>>([.. Absuche.Where(a => a.EinsatzId == einsatzId && a.Zeit > seit)]);

    public Task<IReadOnlyList<Absuche>> AbsucheAsync(Guid einsatzId, Absucheart art, IReadOnlyCollection<string> schluessel, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Absuche>>([.. Absuche.Where(a => a.EinsatzId == einsatzId && a.Art == art && schluessel.Contains(a.Schluessel))]);

    public Task<Lageeinstellungen> EinstellungenAsync(CancellationToken ct) => Task.FromResult(Einstellungen);

    public Task<IReadOnlyList<Standortkategorie>> KategorienAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Standortkategorie>>(Kategorien);

    public Task<IReadOnlyList<Standorteigenschaft>> EigenschaftenAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Standorteigenschaft>>(Eigenschaften);

    public Task<IReadOnlyList<FesterStandort>> StandorteAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<FesterStandort>>(Standorte);

    public Task<FesterStandort?> StandortAsync(Guid id, CancellationToken ct) => Task.FromResult(Standorte.FirstOrDefault(s => s.Id == id));

    public Task<IReadOnlyList<FesterStandort>> ZumAbgleichAsync(int max, DateTimeOffset geprueftVor, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<FesterStandort>>([.. Standorte.Where(s => s.QuelleStatus is not null && (s.QuelleGeprueft is null || s.QuelleGeprueft < geprueftVor)).Take(max)]);

    public void Hinzufuegen(Einsatzlage lage) => Lagen.Add(lage);

    public void Hinzufuegen(Markierung markierung) => Markierungen.Add(markierung);

    public void Hinzufuegen(Absuche absuche) => Absuche.Add(absuche);

    public void Hinzufuegen(Standortkategorie kategorie) => Kategorien.Add(kategorie);

    public void Hinzufuegen(Standorteigenschaft eigenschaft) => Eigenschaften.Add(eigenschaft);

    public void Hinzufuegen(FesterStandort standort) => Standorte.Add(standort);

    public void Entfernen(Standortkategorie kategorie) => Kategorien.Remove(kategorie);

    public void Entfernen(Standorteigenschaft eigenschaft) => Eigenschaften.Remove(eigenschaft);

    public void Entfernen(FesterStandort standort) => Standorte.Remove(standort);

    public Task AnonymisierenAsync(Guid kontoId, CancellationToken ct)
    {
        Markierungen.Where(m => m.ErstelltVon == kontoId).ToList().ForEach(m => m.Anonymisieren());
        Absuche.Where(a => a.KontoId == kontoId).ToList().ForEach(a => a.Anonymisieren());
        return Task.CompletedTask;
    }

    public Task<bool> SpeichernAsync(CancellationToken ct)
    {
        Gespeichert++;
        return Task.FromResult(true);
    }
}

internal sealed class EinsatzFake : IEinsatzZugriff
{
    public EinsatzZugriffDto? Einsatz { get; set; }

    public List<(string Art, IReadOnlyDictionary<string, string>? Daten)> Log { get; } = [];

    public int Geaendert { get; private set; }

    public static EinsatzZugriffDto Neu(bool leitung = true, bool teilnehmend = true, params string[] aus)
    {
        string[] alle = ["area", "res", "poi", "swept"];
        return new EinsatzZugriffDto(Guid.CreateVersion7(), Guid.CreateVersion7(), new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero), true, leitung, teilnehmend,
            [.. alle.Except(aus)], [new RettlingKurzDto(Guid.CreateVersion7(), 1, "vermisst")]);
    }

    public Task<Result<EinsatzZugriffDto>> LadenAsync(Guid akteur, Guid einsatzId, CancellationToken ct) =>
        Task.FromResult(Einsatz?.Id == einsatzId ? Result.Erfolg(Einsatz) : (Result<EinsatzZugriffDto>)Fehler.NichtGefunden("einsatz.nicht_gefunden", "x"));

    /// <summary>Gültiges Token der öffentlichen Ansicht.</summary>
    public string? Token { get; set; }

    public Task<Result<EinsatzZugriffDto>> OeffentlichAsync(string token, CancellationToken ct) =>
        Task.FromResult(Einsatz is not null && token == Token ? Result.Erfolg(Einsatz) : (Result<EinsatzZugriffDto>)Fehler.NichtGefunden("oeffentlich.ungueltig", "x"));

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
        Task.FromResult(Result.Erfolg<IReadOnlyList<EinsatzkraftStandDto>>([]));

    public Task MeldenAsync(IReadOnlyCollection<Guid> konten, Guid einsatzId, string art, string stufe, string titel, string text, CancellationToken ct) =>
        Task.CompletedTask;
}

internal sealed class KarteFake(string? url = null) : IEigeneKarte
{
    public string? Url { get; } = url;
}

internal sealed class GeodatenFake : IGeodaten
{
    public Dictionary<(int, int), Result<ObjektkachelDto>> Kacheln { get; } = [];

    public IReadOnlyList<ObjektartDto> Arten { get; } = [new("weir", "Wehr", "W", "w"), new("bridge", "Brücke", "B", "b")];

    public Task<Result<ObjektkachelDto>> KachelAsync(int x, int y, CancellationToken ct) =>
        Task.FromResult(Kacheln.TryGetValue((x, y), out var k) ? k : Fehler.Konflikt("geodaten.keine_quelle", "x"));

    public (int X, int Y) KachelVon(double breite, double laenge) => ((int)Math.Floor(laenge * 10), (int)Math.Floor(breite * 10));

    public List<AusschnittAnfrage> Netzabfragen { get; } = [];

    public Task<Result<GewaessernetzDto>> GewaessernetzAsync(AusschnittAnfrage ausschnitt, CancellationToken ct)
    {
        Netzabfragen.Add(ausschnitt);
        return Task.FromResult(Result.Erfolg(new GewaessernetzDto([], NetzStand.Zwischenspeicher, "test", null, [])));
    }
}
