using Swiftwater.Checklisten.Contracts;
using Swiftwater.Checklisten.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Checklisten.Application;

public sealed record ChecklistenAbfrage;

public sealed record ChecklisteNeuBefehl(ChecklisteAnfrage Daten);

public sealed record ChecklisteAendernBefehl(Guid Id, ChecklisteAnfrage Daten);

public sealed record ChecklistenEinordnenBefehl(IReadOnlyList<Guid> Ids);

public sealed record ChecklisteLoeschenBefehl(Guid Id);

/// <summary>Vorlagen der Checklisten in der Verwaltung (CL-01 bis CL-03, Recht «Checklisten und Mängel verwalten»).</summary>
public sealed class ChecklistenVerwaltung(IChecklistenSpeicher speicher) :
    IHandler<ChecklistenAbfrage, IReadOnlyList<ChecklisteDto>>,
    IHandler<ChecklisteNeuBefehl, ChecklisteDto>,
    IHandler<ChecklisteAendernBefehl, ChecklisteDto>,
    IHandler<ChecklistenEinordnenBefehl, Erledigt>,
    IHandler<ChecklisteLoeschenBefehl, Erledigt>
{
    public const int VorlagenMax = 200;

    private static readonly Fehler Fehlt = Fehler.NichtGefunden("checklisten.nicht_gefunden", "Diese Checkliste gibt es nicht.");

    public async Task<Result<IReadOnlyList<ChecklisteDto>>> Handle(ChecklistenAbfrage anfrage, CancellationToken ct)
    {
        var n = await speicher.AusgefuelltAsync(ct);
        IReadOnlyList<ChecklisteDto> liste = [.. (await speicher.ChecklistenAsync(ct)).OrderBy(c => c.Reihenfolge).Select(c => Dto(c, n.GetValueOrDefault(c.Id)))];
        return Result<IReadOnlyList<ChecklisteDto>>.Erfolg(liste);
    }

    public async Task<Result<ChecklisteDto>> Handle(ChecklisteNeuBefehl anfrage, CancellationToken ct)
    {
        var alle = await speicher.ChecklistenAsync(ct);
        if (alle.Count >= VorlagenMax)
        {
            return Fehler.Konflikt("checklisten.zu_viele", $"Höchstens {VorlagenMax} Checklisten.");
        }

        var d = anfrage.Daten;
        var c = Checkliste.Neu(alle.Count == 0 ? 0 : alle.Max(x => x.Reihenfolge) + 1, d.Name, d.Beschreibung, Punkte(d), d.Einsatztypen ?? [], d.Ziel, d.Rollen ?? [], d.Zeitpunkt, Vorgaben(d));
        if (!c.IstErfolg)
        {
            return c.Fehler;
        }

        if (d.Aktiv == false)
        {
            c.Wert.Deaktivieren();
        }

        speicher.Hinzufuegen(c.Wert);
        await speicher.SpeichernAsync(ct);
        return Dto(c.Wert, 0);
    }

    public async Task<Result<ChecklisteDto>> Handle(ChecklisteAendernBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.ChecklisteAsync(anfrage.Id, ct) is not { } c)
        {
            return Fehlt;
        }

        var d = anfrage.Daten;
        var r = c.Aendern(d.Name, d.Beschreibung, Punkte(d), d.Einsatztypen ?? [], d.Ziel, d.Rollen ?? [], d.Zeitpunkt, d.Aktiv ?? true, Vorgaben(d));
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        return Dto(c, (await speicher.AusgefuelltAsync(ct)).GetValueOrDefault(c.Id));
    }

    public async Task<Result<Erledigt>> Handle(ChecklistenEinordnenBefehl anfrage, CancellationToken ct)
    {
        var alle = await speicher.ChecklistenAsync(ct);
        if (anfrage.Ids.Count != alle.Count || anfrage.Ids.Distinct().Count() != alle.Count || anfrage.Ids.Any(id => alle.All(c => c.Id != id)))
        {
            return Fehler.Validierung("checklisten.reihenfolge", "Die Reihenfolge muss alle Checklisten genau einmal enthalten.");
        }

        for (var i = 0; i < anfrage.Ids.Count; i++)
        {
            alle.First(c => c.Id == anfrage.Ids[i]).Einordnen(i);
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(ChecklisteLoeschenBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.ChecklisteAsync(anfrage.Id, ct) is not { } c)
        {
            return Fehlt;
        }

        // Ausgefüllte Listen bleiben für Log und Auswertung; die Vorlage wird dann nur deaktiviert.
        if ((await speicher.AusgefuelltAsync(ct)).GetValueOrDefault(c.Id) > 0)
        {
            c.Deaktivieren();
        }
        else
        {
            speicher.Entfernen(c);
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    internal static ChecklisteDto Dto(Checkliste c, int ausgefuellt) =>
        new(
            c.Id,
            c.Name,
            c.Beschreibung,
            [.. c.Punkte.Select(p => new ChecklistenpunktDto(p.Id, p.Text, p.Art))],
            c.Einsatztypen,
            c.Ziel,
            c.Rollen,
            c.Zeitpunkt,
            c.Reihenfolge,
            c.Aktiv,
            ausgefuellt,
            c.Fahrzeugarten,
            c.IntervallTage,
            c.Gruppen);

    private static Fahrzeugvorgaben Vorgaben(ChecklisteAnfrage d) => new(d.Fahrzeugarten ?? [], d.IntervallTage, d.Gruppen ?? []);

    private static List<Punkt> Punkte(ChecklisteAnfrage d) =>
        [.. (d.Punkte ?? []).Select(p => new Punkt(p.Id ?? string.Empty, p.Text, p.Art))];
}
