using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Application.Abstraktionen;
using Swiftwater.Organisation.Application.Gemeinsam;
using Swiftwater.Organisation.Contracts;
using Swiftwater.Organisation.Domain;
using Swiftwater.Organisation.Domain.Gruppen;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Application.Gruppen;

/// <summary>Alle Einsatzgruppen; lesen darf jedes Mitglied (Farbpunkte, eigene Gruppen im Profil).</summary>
public sealed record GruppenAbfrage;

public sealed class GruppenAbfrageHandler(IOrganisationSpeicher speicher) : IHandler<GruppenAbfrage, IReadOnlyList<GruppeDto>>
{
    public async Task<Result<IReadOnlyList<GruppeDto>>> Handle(GruppenAbfrage anfrage, CancellationToken ct) =>
        Result.Erfolg<IReadOnlyList<GruppeDto>>([.. (await speicher.GruppenAsync(ct)).Select(g => g.AlsDto())]);
}

/// <summary>Einsatzgruppe anlegen (<see cref="Id"/> leer) oder ändern (EI-13).</summary>
public sealed record GruppeSpeichernBefehl(Guid Akteur, Guid? Id, GruppeSpeichernAnfrage Daten);

public sealed class GruppeSpeichernHandler(IOrganisationSpeicher speicher, IMitgliederVerzeichnis verzeichnis, IApplikationslog log)
    : IHandler<GruppeSpeichernBefehl, GruppeDto>
{
    public async Task<Result<GruppeDto>> Handle(GruppeSpeichernBefehl anfrage, CancellationToken ct)
    {
        var daten = anfrage.Daten;
        var personen = (await verzeichnis.ImMandantAsync(ct)).Select(m => m.KontoId).ToHashSet();
        var mitglieder = daten.Mitglieder ?? [];
        if (mitglieder.Any(m => !personen.Contains(m)))
        {
            return Fehler.Validierung("gruppe.mitglied_unbekannt", "Mitglieder müssen zur Organisation gehören.");
        }

        var alle = await speicher.GruppenAsync(ct);
        var farbe = string.IsNullOrWhiteSpace(daten.Farbe)
            ? Farbe.NaechsteFreie(alle.Where(g => g.Id != anfrage.Id).Select(g => g.Farbe))
            : daten.Farbe.Trim();
        if (alle.Any(g => g.Id != anfrage.Id && string.Equals(g.Name, daten.Name?.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            return Fehler.Konflikt("gruppe.name_vergeben", "Es gibt bereits eine Gruppe mit diesem Namen.");
        }

        Einsatzgruppe gruppe;
        if (anfrage.Id is { } id)
        {
            if (alle.FirstOrDefault(g => g.Id == id) is not { } vorhanden)
            {
                return Fehler.NichtGefunden("gruppe.nicht_gefunden", "Die Gruppe gibt es nicht.");
            }

            var geaendert = vorhanden.Aendern(daten.Name, farbe, daten.FarbeBeimNamen, daten.Aktiv, mitglieder);
            if (!geaendert.IstErfolg)
            {
                return geaendert.Fehler;
            }

            gruppe = vorhanden;
        }
        else
        {
            var neu = Einsatzgruppe.Anlegen(daten.Name, farbe, daten.FarbeBeimNamen, mitglieder);
            if (!neu.IstErfolg)
            {
                return neu.Fehler;
            }

            gruppe = neu.Wert;
            speicher.Hinzufuegen(gruppe);
        }

        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "gruppen", $"Einsatzgruppe «{gruppe.Name}» {(anfrage.Id is null ? "angelegt" : "geändert")}", anfrage.Akteur, ct);
        return gruppe.AlsDto();
    }
}

/// <summary>Einsatzgruppe löschen (EI-13); bisherige Einsätze behalten den Namen (ab Etappe 4 als Kopie im Einsatz).</summary>
public sealed record GruppeEntfernenBefehl(Guid Akteur, Guid Id);

public sealed class GruppeEntfernenHandler(IOrganisationSpeicher speicher, IApplikationslog log) : IHandler<GruppeEntfernenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(GruppeEntfernenBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.GruppeAsync(anfrage.Id, ct) is not { } gruppe)
        {
            return Fehler.NichtGefunden("gruppe.nicht_gefunden", "Die Gruppe gibt es nicht.");
        }

        speicher.Entfernen(gruppe);
        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "gruppen", $"Einsatzgruppe «{gruppe.Name}» gelöscht", anfrage.Akteur, ct);
        return Erledigt.Wert;
    }
}

/// <summary>Einsatzgruppen für andere Module.</summary>
public sealed class GruppenVerzeichnis(IOrganisationSpeicher speicher) : IGruppenVerzeichnis
{
    public async Task<IReadOnlyList<GruppeDto>> GruppenAsync(CancellationToken ct) =>
        [.. (await speicher.GruppenAsync(ct)).Select(g => g.AlsDto())];
}
