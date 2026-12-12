using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Einsatzkonfiguration.Domain;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsatzkonfiguration.Application;

/// <summary>Alles für die Verwaltung: Einsatztypen, Einrückoptionen, Spezialrollen, Einstellungen und Kataloge.</summary>
public sealed record KonfigurationAbfrage;

public sealed class KonfigurationAbfrageHandler(IKonfigurationSpeicher speicher, IRollenVerzeichnis rollen) : IHandler<KonfigurationAbfrage, EinsatzkonfigurationDto>
{
    public async Task<Result<EinsatzkonfigurationDto>> Handle(KonfigurationAbfrage anfrage, CancellationToken ct)
    {
        var einstellungen = await speicher.EinstellungenAsync(ct);
        await speicher.SpeichernAsync(ct); // Startwerte beim ersten Aufruf
        var alleRollen = await rollen.ImMandantAsync(ct);
        var vorhanden = alleRollen.Select(r => r.Id).ToHashSet();
        return new EinsatzkonfigurationDto(
            [.. (await speicher.EinsatztypenAsync(ct)).Where(t => !t.Geloescht).Select(t => t.AlsDto(einstellungen.StandardTon, vorhanden))],
            [.. (await speicher.EinrueckoptionenAsync(ct)).Where(o => !o.Geloescht).Select(o => o.AlsDto())],
            [.. (await speicher.SpezialrollenAsync(ct)).Where(r => !r.Geloescht).Select(r => r.AlsDto())],
            einstellungen.AlsDto(),
            Funktionen.Alle,
            [.. Toene.Alle.Select(t => new TonDto(t.Schluessel, t.Gruppe))],
            [.. alleRollen.Where(r => !r.IstSystemadministrator).OrderBy(r => r.Name, StringComparer.CurrentCulture).Select(r => new BenutzerrolleKurzDto(r.Id, r.Name))]);
    }
}

/// <summary>Einsatztyp anlegen (<see cref="Id"/> leer) oder ändern (EI-03).</summary>
public sealed record EinsatztypSpeichernBefehl(Guid Akteur, Guid? Id, EinsatztypSpeichernAnfrage Daten);

public sealed class EinsatztypSpeichernHandler(IKonfigurationSpeicher speicher, IRollenVerzeichnis rollen, IGruppenVerzeichnis gruppen, IApplikationslog log)
    : IHandler<EinsatztypSpeichernBefehl, EinsatztypDto>
{
    public async Task<Result<EinsatztypDto>> Handle(EinsatztypSpeichernBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        var einstellungen = await speicher.EinstellungenAsync(ct);
        var alle = await speicher.EinsatztypenAsync(ct);
        var kategorie = Abbildung.Lesen<Kategorie>(d.Kategorie, "Kategorie");
        var alarm = Abbildung.Lesen<Alarmstufe>(d.Alarmstufe, "Alarmstufe");
        var bezug = Abbildung.Lesen<Bezug>(d.Bezug, "Bezug");
        var nachrichten = Abbildung.LesenOptional<Alarmstufe>(d.StufeNachrichten, "Stufe Nachrichten");
        var ende = Abbildung.LesenOptional<Alarmstufe>(d.StufeEnde, "Stufe Ende");
        foreach (var r in new Result[] { kategorie, alarm, bezug, nachrichten, ende })
        {
            if (!r.IstErfolg)
            {
                return r.Fehler!;
            }
        }

        if (alle.Any(t => !t.Geloescht && t.Id != anfrage.Id && string.Equals(t.Name, d.Name?.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            return Fehler.Konflikt("einsatztyp.name_vergeben", "Es gibt bereits einen Einsatztyp mit diesem Namen.");
        }

        Einsatztyp? vorhanden = null;
        Einsatztyp? vorlage = null;
        if (anfrage.Id is { } id && (vorhanden = alle.FirstOrDefault(t => t.Id == id && !t.Geloescht)) is null)
        {
            return Fehler.NichtGefunden("einsatztyp.nicht_gefunden", "Den Einsatztyp gibt es nicht.");
        }

        if (anfrage.Id is null && d.VorlageId is { } vid && (vorlage = alle.FirstOrDefault(t => t.Id == vid && !t.Geloescht)) is null)
        {
            return Fehler.NichtGefunden("einsatztyp.vorlage_nicht_gefunden", "Die Vorlage gibt es nicht.");
        }

        // Fehlende Listen: bisherige Werte bzw. die der Vorlage (PHP: copy_from).
        var basis = vorhanden?.AlsDaten() ?? vorlage?.AlsDaten();
        var startrollen = d.Startrollen ?? basis?.Startrollen ?? [];
        var gruppenAus = d.GruppenAus ?? basis?.GruppenAus ?? [];
        var vorauswahl = d.GruppenVorauswahl ?? basis?.GruppenVorauswahl ?? [];
        var bekannteRollen = (await rollen.ImMandantAsync(ct)).Select(r => r.Id).ToHashSet();
        if (d.Startrollen?.Any(r => !bekannteRollen.Contains(r)) == true)
        {
            return Fehler.Validierung("einsatztyp.rolle_unbekannt", "Startrollen müssen Benutzerrollen der Organisation sein.");
        }

        var bekannteGruppen = (await gruppen.GruppenAsync(ct)).Select(g => g.Id).ToHashSet();
        if ((d.GruppenAus ?? []).Concat(d.GruppenVorauswahl ?? []).Any(g => !bekannteGruppen.Contains(g)))
        {
            return Fehler.Validierung("einsatztyp.gruppe_unbekannt", "Gruppen müssen Einsatzgruppen der Organisation sein.");
        }

        var daten = new EinsatztypDaten(
            d.Name, d.Farbe, kategorie.Wert, alarm.Wert, nachrichten.Wert, ende.Wert, d.UebungsmodusKritisch, d.Aufzeichnung, d.Helikopter,
            d.Einzelpersonen, d.FuerAlleSichtbar, d.Planungen, bezug.Wert, d.Ton,
            d.FunktionenAus ?? basis?.FunktionenAus ?? [], gruppenAus, vorauswahl, startrollen, vorhanden is null || d.Aktiv);

        if (vorhanden is not null && !daten.Aktiv && vorhanden.Aktiv && !alle.Any(t => t.Id != vorhanden.Id && t.Aktiv))
        {
            return Fehler.Validierung("einsatztyp.letzter_aktiver", "Mindestens ein Einsatztyp muss aktiv bleiben.");
        }

        Einsatztyp typ;
        if (vorhanden is not null)
        {
            var geaendert = vorhanden.Aendern(daten);
            if (!geaendert.IstErfolg)
            {
                return geaendert.Fehler!;
            }

            typ = vorhanden;
        }
        else
        {
            var neu = Einsatztyp.Anlegen(daten, alle.Select(t => t.Reihenfolge).DefaultIfEmpty(0).Max() + 1);
            if (!neu.IstErfolg)
            {
                return neu.Fehler;
            }

            typ = neu.Wert;
            speicher.Hinzufuegen(typ);
        }

        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "einsatztypen", $"Einsatztyp «{typ.Name}» {(vorhanden is null ? "angelegt" : "geändert")}", anfrage.Akteur, ct);
        return typ.AlsDto(einstellungen.StandardTon, bekannteRollen);
    }
}

/// <summary>Nur die Funktionen eines Einsatztyps (Recht «Funktionen einstellen», FU-03).</summary>
public sealed record FunktionenSpeichernBefehl(Guid Akteur, Guid Id, IReadOnlyList<string> FunktionenAus);

public sealed class FunktionenSpeichernHandler(IKonfigurationSpeicher speicher, IApplikationslog log) : IHandler<FunktionenSpeichernBefehl, EinsatztypDto>
{
    public async Task<Result<EinsatztypDto>> Handle(FunktionenSpeichernBefehl anfrage, CancellationToken ct)
    {
        var einstellungen = await speicher.EinstellungenAsync(ct);
        if ((await speicher.EinsatztypenAsync(ct)).FirstOrDefault(t => t.Id == anfrage.Id && !t.Geloescht) is not { } typ)
        {
            return Fehler.NichtGefunden("einsatztyp.nicht_gefunden", "Den Einsatztyp gibt es nicht.");
        }

        var geaendert = typ.Aendern(typ.AlsDaten() with { FunktionenAus = anfrage.FunktionenAus ?? [] });
        if (!geaendert.IstErfolg)
        {
            return geaendert.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "funktionen", $"Funktionen des Einsatztyps «{typ.Name}» geändert", anfrage.Akteur, ct);
        return typ.AlsDto(einstellungen.StandardTon);
    }
}

/// <summary>Einsatztyp löschen: bleibt als gelöscht stehen (bisherige Einsätze); mindestens einer bleibt aktiv.</summary>
public sealed record EinsatztypEntfernenBefehl(Guid Akteur, Guid Id);

public sealed class EinsatztypEntfernenHandler(IKonfigurationSpeicher speicher, IApplikationslog log) : IHandler<EinsatztypEntfernenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(EinsatztypEntfernenBefehl anfrage, CancellationToken ct)
    {
        var alle = await speicher.EinsatztypenAsync(ct);
        if (alle.FirstOrDefault(t => t.Id == anfrage.Id && !t.Geloescht) is not { } typ)
        {
            return Fehler.NichtGefunden("einsatztyp.nicht_gefunden", "Den Einsatztyp gibt es nicht.");
        }

        if (!alle.Any(t => t.Id != typ.Id && t.Aktiv))
        {
            return Fehler.Validierung("einsatztyp.letzter_aktiver", "Mindestens ein Einsatztyp muss aktiv bleiben.");
        }

        // Ab Etappe 4: nicht, solange ein Einsatz dieses Typs läuft.
        typ.Loeschen();
        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "einsatztypen", $"Einsatztyp «{typ.Name}» gelöscht", anfrage.Akteur, ct);
        return Erledigt.Wert;
    }
}

/// <summary>Reihenfolge der Einsatztypen; nicht genannte folgen in bisheriger Reihenfolge.</summary>
public sealed record ReihenfolgeBefehl(IReadOnlyList<Guid> Ids);

public sealed class ReihenfolgeHandler(IKonfigurationSpeicher speicher) : IHandler<ReihenfolgeBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(ReihenfolgeBefehl anfrage, CancellationToken ct)
    {
        var alle = await speicher.EinsatztypenAsync(ct);
        var ids = (anfrage.Ids ?? []).Distinct().ToList();
        if (ids.Any(id => alle.All(t => t.Id != id)))
        {
            return Fehler.Validierung("einsatztyp.nicht_gefunden", "Unbekannter Einsatztyp.");
        }

        var neu = ids.Select(id => alle.First(t => t.Id == id)).Concat(alle.Where(t => !ids.Contains(t.Id)));
        var position = 1;
        foreach (var typ in neu)
        {
            typ.Einreihen(position++);
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}

/// <summary>Aktive Einsatztypen für die Einsatz-App: Startrecht und Funktionen je Typ (FU-02).</summary>
public sealed record MeineEinsatztypenAbfrage(Guid KontoId);

public sealed class MeineEinsatztypenAbfrageHandler(IKonfigurationSpeicher speicher, IEinsatzkonfiguration konfiguration)
    : IHandler<MeineEinsatztypenAbfrage, IReadOnlyList<EinsatztypKurzDto>>
{
    public async Task<Result<IReadOnlyList<EinsatztypKurzDto>>> Handle(MeineEinsatztypenAbfrage anfrage, CancellationToken ct)
    {
        await speicher.EinstellungenAsync(ct);
        await speicher.SpeichernAsync(ct);
        var liste = new List<EinsatztypKurzDto>();
        foreach (var t in (await speicher.EinsatztypenAsync(ct)).Where(t => t.Aktiv && !t.Geloescht))
        {
            liste.Add(new(t.Id, t.Name, t.Farbe, t.Kategorie.ToString(), await konfiguration.DarfStartenAsync(anfrage.KontoId, t.Id, ct), [.. Funktionen.Alle.Where(t.FunktionAn)], t.Aufzeichnung));
        }

        return liste;
    }
}

/// <summary>Einsatzkonfiguration für andere Module.</summary>
public sealed class Einsatzkonfiguration(IKonfigurationSpeicher speicher, IRollenVerzeichnis rollen) : IEinsatzkonfiguration
{
    private IReadOnlyList<RolleKurz>? _rollen;

    public async Task<EinsatztypDto?> EinsatztypAsync(Guid id, CancellationToken ct)
    {
        var einstellungen = await speicher.EinstellungenAsync(ct);
        return (await speicher.EinsatztypenAsync(ct)).FirstOrDefault(t => t.Id == id)?.AlsDto(einstellungen.StandardTon);
    }

    public async Task<bool> FunktionAnAsync(Guid einsatztypId, string funktion, CancellationToken ct) =>
        Funktionen.IstBekannt(funktion) && (await speicher.EinsatztypenAsync(ct)).FirstOrDefault(t => t.Id == einsatztypId) is { } typ && typ.FunktionAn(funktion);

    public async Task<bool> DarfStartenAsync(Guid kontoId, Guid einsatztypId, CancellationToken ct)
    {
        if ((await speicher.EinsatztypenAsync(ct)).FirstOrDefault(t => t.Id == einsatztypId) is not { Aktiv: true, Geloescht: false } typ)
        {
            return false;
        }

        _rollen ??= await rollen.ImMandantAsync(ct);
        var eigene = await rollen.RollenVonAsync(kontoId, ct);
        return eigene.Any(r => typ.Startrollen.Contains(r) || _rollen.Any(x => x.Id == r && x.IstSystemadministrator));
    }

    public async Task<EinsatzkonfigurationDto> KonfigurationAsync(CancellationToken ct) =>
        (await new KonfigurationAbfrageHandler(speicher, rollen).Handle(new KonfigurationAbfrage(), ct)).Wert;

    public async Task<StatusvorgabenDto> StatusAsync(CancellationToken ct) => (await speicher.EinstellungenAsync(ct)).Status.AlsDto();

    public async Task<VorlageExterneDto?> VorlageAsync(Guid id, CancellationToken ct) =>
        (await speicher.VorlagenAsync(ct)).FirstOrDefault(v => v.Id == id)?.AlsDto();

    public async Task<IReadOnlyList<VorlageExterneDto>> VorlagenAsync(CancellationToken ct) =>
        [.. (await speicher.VorlagenAsync(ct)).Select(v => v.AlsDto())];
}
