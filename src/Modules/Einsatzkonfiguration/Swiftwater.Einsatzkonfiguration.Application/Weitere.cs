using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Einsatzkonfiguration.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsatzkonfiguration.Application;

/// <summary>Einrückoption anlegen (<see cref="Id"/> leer) oder ändern (EI-05); je Kategorie bleibt eine aktiv.</summary>
public sealed record EinrueckoptionSpeichernBefehl(Guid Akteur, Guid? Id, EinrueckoptionSpeichernAnfrage Daten);

public sealed class EinrueckoptionSpeichernHandler(IKonfigurationSpeicher speicher, IApplikationslog log) : IHandler<EinrueckoptionSpeichernBefehl, EinrueckoptionDto>
{
    public async Task<Result<EinrueckoptionDto>> Handle(EinrueckoptionSpeichernBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        var kategorie = Abbildung.Lesen<Kategorie>(d.Kategorie, "Kategorie");
        if (!kategorie.IstErfolg)
        {
            return kategorie.Fehler;
        }

        await speicher.EinstellungenAsync(ct);
        var alle = await speicher.EinrueckoptionenAsync(ct);
        Einrueckoption option;
        if (anfrage.Id is { } id)
        {
            if (alle.FirstOrDefault(o => o.Id == id && !o.Geloescht) is not { } vorhanden)
            {
                return Fehler.NichtGefunden("einrueckoption.nicht_gefunden", "Die Einrückoption gibt es nicht.");
            }

            // Verliert die bisherige Kategorie ihre letzte aktive Option?
            if (vorhanden.Aktiv && (!d.Aktiv || kategorie.Wert != vorhanden.Kategorie)
                && !alle.Any(o => o.Id != id && o.Aktiv && o.Kategorie == vorhanden.Kategorie))
            {
                return Fehler.Validierung("einrueckoption.letzte_aktive", "Je Kategorie muss mindestens eine Einrückoption aktiv bleiben.");
            }

            var geaendert = vorhanden.Aendern(d.Name, kategorie.Wert, d.StandortTeilen, d.Leitungsrechte, d.Zaehlt, d.Aktiv);
            if (!geaendert.IstErfolg)
            {
                return geaendert.Fehler!;
            }

            option = vorhanden;
        }
        else
        {
            var neu = Einrueckoption.Anlegen(null, d.Name, kategorie.Wert, d.StandortTeilen, d.Leitungsrechte, d.Zaehlt, alle.Select(o => o.Reihenfolge).DefaultIfEmpty(0).Max() + 1);
            if (!neu.IstErfolg)
            {
                return neu.Fehler;
            }

            option = neu.Wert;
            speicher.Hinzufuegen(option);
        }

        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "einrueckoptionen", $"Einrückoption «{option.Name}» {(anfrage.Id is null ? "angelegt" : "geändert")}", anfrage.Akteur, ct);
        return option.AlsDto();
    }
}

/// <summary>Spezialrolle anlegen (<see cref="Id"/> leer) oder ändern (EI-09, KO-11).</summary>
public sealed record SpezialrolleSpeichernBefehl(Guid Akteur, Guid? Id, SpezialrolleSpeichernAnfrage Daten);

public sealed class SpezialrolleSpeichernHandler(IKonfigurationSpeicher speicher, IApplikationslog log) : IHandler<SpezialrolleSpeichernBefehl, SpezialrolleDto>
{
    public async Task<Result<SpezialrolleDto>> Handle(SpezialrolleSpeichernBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        var kategorie = Abbildung.Lesen<Kategorie>(d.Kategorie, "Kategorie");
        if (!kategorie.IstErfolg)
        {
            return kategorie.Fehler;
        }

        await speicher.EinstellungenAsync(ct);
        var alle = await speicher.SpezialrollenAsync(ct);
        if (alle.Any(r => !r.Geloescht && r.Id != anfrage.Id && r.Kategorie == kategorie.Wert && string.Equals(r.Name, d.Name?.Trim(), StringComparison.OrdinalIgnoreCase)))
        {
            return Fehler.Konflikt("spezialrolle.name_vergeben", "Es gibt in dieser Kategorie bereits eine Spezialrolle mit diesem Namen.");
        }

        Spezialrolle rolle;
        if (anfrage.Id is { } id)
        {
            if (alle.FirstOrDefault(r => r.Id == id && !r.Geloescht) is not { } vorhanden)
            {
                return Fehler.NichtGefunden("spezialrolle.nicht_gefunden", "Die Spezialrolle gibt es nicht.");
            }

            var geaendert = vorhanden.Aendern(d.Name, d.Farbe, kategorie.Wert, d.Leitung, d.Posten, d.NachrichtenSenden, d.FunkSenden, d.Aktiv);
            if (!geaendert.IstErfolg)
            {
                return geaendert.Fehler!;
            }

            rolle = vorhanden;
        }
        else
        {
            var neu = Spezialrolle.Anlegen(d.Name, d.Farbe, kategorie.Wert, d.Leitung, d.Posten, d.NachrichtenSenden, d.FunkSenden, alle.Select(r => r.Reihenfolge).DefaultIfEmpty(0).Max() + 1);
            if (!neu.IstErfolg)
            {
                return neu.Fehler;
            }

            rolle = neu.Wert;
            speicher.Hinzufuegen(rolle);
        }

        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "spezialrollen", $"Spezialrolle «{rolle.Name}» {(anfrage.Id is null ? "angelegt" : "geändert")}", anfrage.Akteur, ct);
        return rolle.AlsDto();
    }
}

/// <summary>Deaktivierte Einrückoption endgültig löschen (BE-13); bisherige Einsätze behalten den Namen.</summary>
public sealed record EinrueckoptionLoeschenBefehl(Guid Akteur, Guid Id);

public sealed class EinrueckoptionLoeschenHandler(IKonfigurationSpeicher speicher, IApplikationslog log) : IHandler<EinrueckoptionLoeschenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(EinrueckoptionLoeschenBefehl anfrage, CancellationToken ct)
    {
        if ((await speicher.EinrueckoptionenAsync(ct)).FirstOrDefault(o => o.Id == anfrage.Id && !o.Geloescht) is not { } option)
        {
            return Fehler.NichtGefunden("einrueckoption.nicht_gefunden", "Die Einrückoption gibt es nicht.");
        }

        if (option.Aktiv)
        {
            return Fehler.Validierung("einrueckoption.erst_deaktivieren", "Nur deaktivierte Einrückoptionen lassen sich löschen.");
        }

        option.Loeschen();
        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Warnung, "einrueckoptionen", $"Einrückoption «{option.Name}» endgültig gelöscht", anfrage.Akteur, ct);
        return Erledigt.Wert;
    }
}

/// <summary>Deaktivierte Spezialrolle endgültig löschen (BE-13); bisherige Einsätze behalten den Namen.</summary>
public sealed record SpezialrolleLoeschenBefehl(Guid Akteur, Guid Id);

public sealed class SpezialrolleLoeschenHandler(IKonfigurationSpeicher speicher, IApplikationslog log) : IHandler<SpezialrolleLoeschenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(SpezialrolleLoeschenBefehl anfrage, CancellationToken ct)
    {
        if ((await speicher.SpezialrollenAsync(ct)).FirstOrDefault(r => r.Id == anfrage.Id && !r.Geloescht) is not { } rolle)
        {
            return Fehler.NichtGefunden("spezialrolle.nicht_gefunden", "Die Spezialrolle gibt es nicht.");
        }

        if (rolle.Aktiv)
        {
            return Fehler.Validierung("spezialrolle.erst_deaktivieren", "Nur deaktivierte Spezialrollen lassen sich löschen.");
        }

        rolle.Loeschen();
        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Warnung, "spezialrollen", $"Spezialrolle «{rolle.Name}» endgültig gelöscht", anfrage.Akteur, ct);
        return Erledigt.Wert;
    }
}

/// <summary>Vorlagen für externe Einsatzkräfte, auch deaktivierte (EX-02).</summary>
public sealed record VorlagenAbfrage;

public sealed class VorlagenAbfrageHandler(IKonfigurationSpeicher speicher) : IHandler<VorlagenAbfrage, IReadOnlyList<VorlageExterneDto>>
{
    public async Task<Result<IReadOnlyList<VorlageExterneDto>>> Handle(VorlagenAbfrage anfrage, CancellationToken ct) =>
        Result.Erfolg<IReadOnlyList<VorlageExterneDto>>([.. (await speicher.VorlagenAsync(ct)).OrderByDescending(v => v.Aktiv).ThenBy(v => v.Name, StringComparer.CurrentCulture).Select(v => v.AlsDto())]);
}

/// <summary>Vorlage anlegen (<see cref="Id"/> leer) oder ändern.</summary>
public sealed record VorlageSpeichernBefehl(Guid Akteur, Guid? Id, VorlageExterneSpeichernAnfrage Daten);

public sealed class VorlageSpeichernHandler(IKonfigurationSpeicher speicher, IApplikationslog log) : IHandler<VorlageSpeichernBefehl, VorlageExterneDto>
{
    public async Task<Result<VorlageExterneDto>> Handle(VorlageSpeichernBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        if (d.SpezialrolleId is { } rid && (await speicher.SpezialrollenAsync(ct)).All(r => r.Id != rid))
        {
            return Fehler.Validierung("vorlage.rolle_unbekannt", "Die Spezialrolle gibt es nicht.");
        }

        VorlageExterne vorlage;
        if (anfrage.Id is { } id)
        {
            if ((await speicher.VorlagenAsync(ct)).FirstOrDefault(v => v.Id == id) is not { } vorhanden)
            {
                return Fehler.NichtGefunden("vorlage.nicht_gefunden", "Die Vorlage gibt es nicht.");
            }

            var geaendert = vorhanden.Aendern(d.Name, d.Beschreibung, d.SpezialrolleId, d.Kuerzel, d.Farbe, d.Breite, d.Laenge, d.Aktiv);
            if (!geaendert.IstErfolg)
            {
                return geaendert.Fehler!;
            }

            vorlage = vorhanden;
        }
        else
        {
            var neu = VorlageExterne.Anlegen(d.Name, d.Beschreibung, d.SpezialrolleId, d.Kuerzel, d.Farbe, d.Breite, d.Laenge, d.Aktiv);
            if (!neu.IstErfolg)
            {
                return neu.Fehler;
            }

            vorlage = neu.Wert;
            speicher.Hinzufuegen(vorlage);
        }

        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "vorlagen", $"Vorlage «{vorlage.Name}» {(anfrage.Id is null ? "angelegt" : "geändert")}", anfrage.Akteur, ct);
        return vorlage.AlsDto();
    }
}

/// <summary>Vorlage löschen; bisherige Einsätze haben eine Kopie.</summary>
public sealed record VorlageEntfernenBefehl(Guid Akteur, Guid Id);

public sealed class VorlageEntfernenHandler(IKonfigurationSpeicher speicher, IApplikationslog log) : IHandler<VorlageEntfernenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(VorlageEntfernenBefehl anfrage, CancellationToken ct)
    {
        if ((await speicher.VorlagenAsync(ct)).FirstOrDefault(v => v.Id == anfrage.Id) is not { } vorlage)
        {
            return Fehler.NichtGefunden("vorlage.nicht_gefunden", "Die Vorlage gibt es nicht.");
        }

        speicher.Entfernen(vorlage);
        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "vorlagen", $"Vorlage «{vorlage.Name}» gelöscht", anfrage.Akteur, ct);
        return Erledigt.Wert;
    }
}

/// <summary>Einstellungen für alle Einsätze speichern.</summary>
public sealed record EinsatzeinstellungenSpeichernBefehl(Guid Akteur, EinsatzeinstellungenDto Daten);

public sealed class EinsatzeinstellungenSpeichernHandler(IKonfigurationSpeicher speicher, IApplikationslog log) : IHandler<EinsatzeinstellungenSpeichernBefehl, EinsatzeinstellungenDto>
{
    public async Task<Result<EinsatzeinstellungenDto>> Handle(EinsatzeinstellungenSpeichernBefehl anfrage, CancellationToken ct)
    {
        var einstellungen = await speicher.EinstellungenAsync(ct);
        var d = anfrage.Daten;
        var geaendert = einstellungen.Aendern(d.StandardTon, d.NachrichtenOhneRolle, d.AlleNachrichtenLesen);
        if (!geaendert.IstErfolg)
        {
            return geaendert.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        await log.SchreibenAsync(Logstufe.Info, "einsatzeinstellungen", "Einstellungen für Einsätze geändert", anfrage.Akteur, ct);
        return einstellungen.AlsDto();
    }
}
