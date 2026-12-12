using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Mittel.Contracts;
using Swiftwater.Mittel.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Mittel.Application;

/// <summary>Speicher der Fahrzeuge im Mandanten der Anfrage.</summary>
public interface IFahrzeugSpeicher
{
    /// <summary>Einstellungen; beim ersten Zugriff mit Standardwerten und den drei Standardarten angelegt (FZ-02).</summary>
    Task<Fahrzeugeinstellungen> FahrzeugeinstellungenAsync(CancellationToken ct);

    Task<IReadOnlyList<Fahrzeugart>> ArtenAsync(CancellationToken ct);

    /// <summary>Alle Fahrzeuge, gelöschte nur auf Wunsch.</summary>
    Task<IReadOnlyList<Fahrzeug>> FahrzeugeAsync(bool geloeschte, CancellationToken ct);

    /// <summary>Offene Mängel und solche, die seit <paramref name="behobenSeit"/> behoben wurden.</summary>
    Task<IReadOnlyList<Mangel>> MaengelAsync(DateTimeOffset behobenSeit, CancellationToken ct);

    Task<Mangel?> MangelAsync(Guid id, CancellationToken ct);

    Task<bool> ArtBenutztAsync(Guid artId, CancellationToken ct);

    Task<bool> GesichtetAsync(Guid einsatzId, Guid fahrzeugId, CancellationToken ct);

    Task<DateTimeOffset?> LetzteSichtungAsync(Guid einsatzId, Guid fahrzeugId, CancellationToken ct);

    Task<IReadOnlyList<Insasse>> InsassenAsync(Guid einsatzId, CancellationToken ct);

    void Hinzufuegen(Fahrzeugart art);

    void Hinzufuegen(Fahrzeug fahrzeug);

    void Hinzufuegen(Mangel mangel);

    void Hinzufuegen(Fahrzeugsichtung sichtung);

    void Hinzufuegen(Insasse insasse);

    void Entfernen(Fahrzeugart art);

    void Entfernen(Fahrzeug fahrzeug);

    void Entfernen(Mangel mangel);

    void Entfernen(Insasse insasse);

    Task SpeichernAsync(CancellationToken ct);
}

public sealed record FahrzeugverwaltungAbfrage;

/// <summary>Fahrzeugarten zur Auswahl (CL-03).</summary>
public sealed record FahrzeugartenAuswahlAbfrage;

public sealed record FahrzeugeinstellungenAendernBefehl(FahrzeugeinstellungenDto Daten);

public sealed record FahrzeugartSpeichernBefehl(Guid? Id, FahrzeugartAnfrage Daten);

/// <summary>Löscht eine Fahrzeugart; mit «Endgültig löschen» auch samt ihren Fahrzeugen (BE-13).</summary>
public sealed record FahrzeugartLoeschenBefehl(Guid Akteur, Guid Id);

public sealed record FahrzeugSpeichernBefehl(Guid? Id, FahrzeugAnfrage Daten);

public sealed record FahrzeugLoeschenBefehl(Guid Id);

public sealed record FahrzeugBeaconBefehl(Guid Id, FahrzeugBeaconAnfrage Daten);

public sealed record FahrzeugStandortBefehl(Guid Id, FahrzeugStandortAnfrage Daten);

public sealed record FahrzeugVerbundBefehl(Guid Akteur, Guid? EinsatzId, Guid Id, Guid? TraegerId);

public sealed record MaengellisteAbfrage;

public sealed record MangelSpeichernBefehl(Guid Akteur, Guid? Id, FahrzeugmangelAnfrage Daten);

public sealed record MangelLoeschenBefehl(Guid Id);

public sealed record MangelBehebenBefehl(Guid Akteur, Guid Id, string? Bemerkung);

public sealed record MangelOeffnenBefehl(Guid Id);

public sealed record FahrzeugBereitschaftBefehl(Guid Id, string? Grund);

public sealed record FahrzeugeImEinsatzAbfrage(Guid Akteur, Guid EinsatzId);

public sealed record FahrzeugeOhneEinsatzAbfrage(Guid Akteur);

public sealed record FahrzeugsichtungBefehl(Guid Akteur, FahrzeugsichtungAnfrage Daten);

public sealed record BeaconkonfigurationAbfrage;

/// <summary>
/// Fahrzeuge mit BLE-Beacon (FZ-01 bis FZ-15, CL-08, CL-09, BE-12): Verwaltung von Arten, Fahrzeugen, Mängeln und
/// Einstellungen, Sichtungen der nativen App, Verbund und Anzeige im Einsatz und ohne Einsatz.
/// </summary>
public sealed class Fahrzeuge(
    IFahrzeugSpeicher speicher,
    IEinsatzZugriff einsaetze,
    IAufzeichnungsspur aufzeichnung,
    IBerechtigungen berechtigungen,
    IMitgliederVerzeichnis mitglieder,
    IApplikationslog log,
    TimeProvider zeit) :
    IHandler<FahrzeugverwaltungAbfrage, FahrzeugverwaltungDto>,
    IHandler<FahrzeugartenAuswahlAbfrage, IReadOnlyList<FahrzeugartwahlDto>>,
    IHandler<FahrzeugeinstellungenAendernBefehl, Erledigt>,
    IHandler<FahrzeugartSpeichernBefehl, FahrzeugartDto>,
    IHandler<FahrzeugartLoeschenBefehl, Erledigt>,
    IHandler<FahrzeugSpeichernBefehl, FahrzeugDto>,
    IHandler<FahrzeugLoeschenBefehl, Erledigt>,
    IHandler<FahrzeugBeaconBefehl, Erledigt>,
    IHandler<FahrzeugStandortBefehl, Erledigt>,
    IHandler<FahrzeugVerbundBefehl, Erledigt>,
    IHandler<MaengellisteAbfrage, MaengellisteDto>,
    IHandler<MangelSpeichernBefehl, MangelDto>,
    IHandler<MangelLoeschenBefehl, Erledigt>,
    IHandler<MangelBehebenBefehl, Erledigt>,
    IHandler<MangelOeffnenBefehl, Erledigt>,
    IHandler<FahrzeugBereitschaftBefehl, Erledigt>,
    IHandler<FahrzeugeImEinsatzAbfrage, FahrzeugeDto>,
    IHandler<FahrzeugeOhneEinsatzAbfrage, FahrzeugeDto>,
    IHandler<FahrzeugsichtungBefehl, FahrzeugsichtungErgebnisDto>,
    IHandler<BeaconkonfigurationAbfrage, BeaconkonfigurationDto>
{
    /// <summary>Funktion «Fahrzeuge» des Einsatztyps (FU-02).</summary>
    public const string FunktionFahrzeuge = "veh";

    /// <summary>Funktion «Personen im Fahrzeug» des Einsatztyps (FZ-09).</summary>
    public const string FunktionInsassen = "vehp";

    /// <summary>Behobene Mängel bleiben so lange in der Liste (CL-08).</summary>
    public static readonly TimeSpan BehobenSichtbar = TimeSpan.FromDays(90);

    private DateTimeOffset Jetzt => zeit.GetUtcNow();

    public async Task<Result<FahrzeugverwaltungDto>> Handle(FahrzeugverwaltungAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.FahrzeugeinstellungenAsync(ct);
        var arten = await speicher.ArtenAsync(ct);
        var fahrzeuge = await speicher.FahrzeugeAsync(false, ct);
        var maengel = await speicher.MaengelAsync(Jetzt, ct);
        return new FahrzeugverwaltungDto(
            [.. arten.OrderBy(a => a.Reihenfolge).ThenBy(a => a.Name, StringComparer.CurrentCulture).Select(ArtDto)],
            [.. Sortiert(fahrzeuge).Select(f => FahrzeugDto(f, maengel.Count(m => m.FahrzeugId == f.Id && m.Behoben is null)))],
            EinstellungenDto(e));
    }

    public async Task<Result<IReadOnlyList<FahrzeugartwahlDto>>> Handle(FahrzeugartenAuswahlAbfrage anfrage, CancellationToken ct) =>
        (await speicher.ArtenAsync(ct))
            .OrderBy(a => a.Reihenfolge).ThenBy(a => a.Name, StringComparer.CurrentCulture)
            .Select(a => new FahrzeugartwahlDto(a.Id, a.Name, a.Aktiv)).ToList();

    public async Task<Result<Erledigt>> Handle(FahrzeugeinstellungenAendernBefehl befehl, CancellationToken ct)
    {
        var d = befehl.Daten;
        var e = await speicher.FahrzeugeinstellungenAsync(ct);
        var r = e.Aendern(new Fahrzeugeinstellungswerte(
            d.StandardUuid, d.WeitereUuids, d.SichtEinsatz ?? string.Empty, d.SichtOhneEinsatz ?? string.Empty, d.Oeffentlich, d.BlassMin,
            d.AbstandEinsatzS, d.AusserhalbErlaubt, d.AbstandAusserhalbMin, d.Automatik, d.PersonenImFahrzeug, d.InsassenRssi));
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<FahrzeugartDto>> Handle(FahrzeugartSpeichernBefehl befehl, CancellationToken ct)
    {
        await speicher.FahrzeugeinstellungenAsync(ct);
        var arten = await speicher.ArtenAsync(ct);
        var d = befehl.Daten;
        var aufnahmen = (d.Aufnahmen ?? []).Select(a => new Aufnahme(a.ArtId, a.Max)).ToList();
        if (aufnahmen.Any(a => arten.All(x => x.Id != a.ArtId) && a.ArtId != befehl.Id))
        {
            return Fehler.Validierung("fz.art_unbekannt", "Unbekannte Fahrzeugart in den Aufnahmen.");
        }

        var werte = new Fahrzeugartwerte(d.Name, d.Symbol, d.Reihenfolge, d.Aktiv, d.NimmtPersonen, d.Wasserfahrzeug, aufnahmen, d.GesamtMax);
        Fahrzeugart art;
        if (befehl.Id is { } id)
        {
            art = arten.FirstOrDefault(a => a.Id == id)!;
            if (art is null)
            {
                return Fehler.NichtGefunden("fz.art", "Fahrzeugart nicht gefunden.");
            }

            var r = art.Aendern(werte);
            if (!r.IstErfolg)
            {
                return r.Fehler!;
            }
        }
        else
        {
            var r = Fahrzeugart.Neu(werte);
            if (!r.IstErfolg)
            {
                return r.Fehler!;
            }

            art = r.Wert;
            speicher.Hinzufuegen(art);
        }

        await speicher.SpeichernAsync(ct);
        return ArtDto(art);
    }

    public async Task<Result<Erledigt>> Handle(FahrzeugartLoeschenBefehl befehl, CancellationToken ct)
    {
        var arten = await speicher.ArtenAsync(ct);
        if (arten.FirstOrDefault(a => a.Id == befehl.Id) is not { } art)
        {
            return Fehler.NichtGefunden("fz.art", "Fahrzeugart nicht gefunden.");
        }

        var fahrzeuge = new List<Fahrzeug>();
        if (await speicher.ArtBenutztAsync(art.Id, ct))
        {
            // BE-13: nur mit «Endgültig löschen» samt Fahrzeugen (auch gelöschten) und deren Mängeln
            if (!(await berechtigungen.ImMandantAsync(befehl.Akteur, ct)).Hat(Rechte.EndgueltigLoeschen))
            {
                return Fehler.Konflikt("fz.art_benutzt", "Die Art hat Fahrzeuge; stattdessen deaktivieren.");
            }

            fahrzeuge = [.. (await speicher.FahrzeugeAsync(true, ct)).Where(f => f.ArtId == art.Id)];
            var ids = fahrzeuge.Select(f => f.Id).ToHashSet();
            foreach (var mangel in (await speicher.MaengelAsync(DateTimeOffset.MinValue, ct)).Where(m => ids.Contains(m.FahrzeugId)))
            {
                speicher.Entfernen(mangel);
            }

            foreach (var geladen in (await speicher.FahrzeugeAsync(true, ct)).Where(f => f.TraegerId is { } t && ids.Contains(t) && !ids.Contains(f.Id)))
            {
                geladen.Verbinden(null, false);
            }

            foreach (var fahrzeug in fahrzeuge)
            {
                speicher.Entfernen(fahrzeug);
            }
        }

        foreach (var andere in arten.Where(a => a.Aufnahmen.Any(x => x.ArtId == art.Id)))
        {
            andere.Aendern(new Fahrzeugartwerte(
                andere.Name, andere.Symbol, andere.Reihenfolge, andere.Aktiv, andere.NimmtPersonen, andere.Wasserfahrzeug,
                [.. andere.Aufnahmen.Where(x => x.ArtId != art.Id)], andere.GesamtMax));
        }

        speicher.Entfernen(art);
        await speicher.SpeichernAsync(ct);
        if (fahrzeuge.Count > 0)
        {
            await log.SchreibenAsync(Logstufe.Warnung, "fahrzeuge", $"Fahrzeugart «{art.Name}» mit {fahrzeuge.Count} Fahrzeugen endgültig gelöscht", befehl.Akteur, ct);
        }

        return Erledigt.Wert;
    }

    public async Task<Result<FahrzeugDto>> Handle(FahrzeugSpeichernBefehl befehl, CancellationToken ct)
    {
        await speicher.FahrzeugeinstellungenAsync(ct);
        var d = befehl.Daten;
        if ((await speicher.ArtenAsync(ct)).All(a => a.Id != d.ArtId))
        {
            return Fehler.Validierung("fz.art_unbekannt", "Unbekannte Fahrzeugart.");
        }

        var alle = await speicher.FahrzeugeAsync(false, ct);
        var werte = new Fahrzeugwerte(d.Name, d.Beschreibung, d.ArtId, d.Kuerzel, d.Farbe, d.Uuid, d.Major, d.Minor, d.Mac, d.Reihenfolge, d.GesamtMax);
        Fahrzeug f;
        if (befehl.Id is { } id)
        {
            f = alle.FirstOrDefault(x => x.Id == id)!;
            if (f is null)
            {
                return Fehler.NichtGefunden("fz.fahrzeug", "Fahrzeug nicht gefunden.");
            }

            var r = f.Aendern(werte);
            if (!r.IstErfolg)
            {
                return r.Fehler!;
            }
        }
        else
        {
            var r = Fahrzeug.Neu(werte);
            if (!r.IstErfolg)
            {
                return r.Fehler!;
            }

            f = r.Wert;
            speicher.Hinzufuegen(f);
        }

        if (await BeaconDoppeltAsync(f, alle, ct) is { } fehler)
        {
            return fehler;
        }

        await speicher.SpeichernAsync(ct);
        return FahrzeugDto(f, 0);
    }

    public async Task<Result<Erledigt>> Handle(FahrzeugLoeschenBefehl befehl, CancellationToken ct)
    {
        var alle = await speicher.FahrzeugeAsync(false, ct);
        if (alle.FirstOrDefault(x => x.Id == befehl.Id) is not { } f)
        {
            return Fehler.NichtGefunden("fz.fahrzeug", "Fahrzeug nicht gefunden.");
        }

        // Aufgenommene Fahrzeuge abladen; das Fahrzeug bleibt für Replay und Einsatzlog erhalten (FZ-03)
        foreach (var geladen in alle.Where(x => x.TraegerId == f.Id))
        {
            geladen.Verbinden(null, true);
        }

        f.Loeschen();
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(FahrzeugBeaconBefehl befehl, CancellationToken ct)
    {
        var e = await speicher.FahrzeugeinstellungenAsync(ct);
        var alle = await speicher.FahrzeugeAsync(false, ct);
        if (alle.FirstOrDefault(x => x.Id == befehl.Id) is not { } f)
        {
            return Fehler.NichtGefunden("fz.fahrzeug", "Fahrzeug nicht gefunden.");
        }

        var d = befehl.Daten;
        var uuid = Beacon.Uuid(d.Uuid);
        var r = f.Aendern(new Fahrzeugwerte(
            f.Name, f.Beschreibung, f.ArtId, f.Kuerzel, f.Farbe, uuid == e.StandardUuid ? null : uuid ?? d.Uuid, d.Major, d.Minor, d.Mac ?? f.Mac, f.Reihenfolge, f.GesamtMax));
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        if (await BeaconDoppeltAsync(f, alle, ct) is { } fehler)
        {
            return fehler;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(FahrzeugStandortBefehl befehl, CancellationToken ct)
    {
        if (befehl.Daten is not { Breite: >= -90 and <= 90, Laenge: >= -180 and <= 180 })
        {
            return Fehler.Validierung("fz.standort", "Ungültiger Standort.");
        }

        var alle = await speicher.FahrzeugeAsync(false, ct);
        if (alle.FirstOrDefault(x => x.Id == befehl.Id) is not { } f)
        {
            return Fehler.NichtGefunden("fz.fahrzeug", "Fahrzeug nicht gefunden.");
        }

        foreach (var k in Mitgefuehrt(f, alle).Prepend(f))
        {
            k.StandortSetzen(befehl.Daten.Breite, befehl.Daten.Laenge, Jetzt);
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(FahrzeugVerbundBefehl befehl, CancellationToken ct)
    {
        EinsatzZugriffDto? einsatz = null;
        if (befehl.EinsatzId is { } eid)
        {
            var z = await einsaetze.LadenAsync(befehl.Akteur, eid, ct);
            if (!z.IstErfolg)
            {
                return z.Fehler!;
            }

            // FZ-08: von Hand verladen dürfen alle Teilnehmenden und die Einsatzleitung im laufenden Einsatz
            if (!z.Wert.Laeuft || !(z.Wert.Teilnehmend || z.Wert.Leitung) || !z.Wert.FunktionAn(FunktionFahrzeuge))
            {
                return Fehler.Verboten("fz.verbund", "Nur Teilnehmende und die Einsatzleitung verladen im laufenden Einsatz.");
            }

            einsatz = z.Wert;
        }
        else if (!(await berechtigungen.ImMandantAsync(befehl.Akteur, ct)).Hat(Rechte.KarteEinstellen))
        {
            return Fehler.Verboten("fz.verbund", "Ausserhalb von Einsätzen verlädt nur die Verwaltung.");
        }

        var arten = (await speicher.ArtenAsync(ct)).ToDictionary(a => a.Id);
        var alle = await speicher.FahrzeugeAsync(false, ct);
        if (alle.FirstOrDefault(x => x.Id == befehl.Id) is not { } f)
        {
            return Fehler.NichtGefunden("fz.fahrzeug", "Fahrzeug nicht gefunden.");
        }

        var bisher = f.TraegerId;
        Fahrzeug? traeger = null;
        if (befehl.TraegerId is { } tid)
        {
            traeger = alle.FirstOrDefault(x => x.Id == tid);
            if (traeger is null)
            {
                return Fehler.NichtGefunden("fz.fahrzeug", "Fahrzeug nicht gefunden.");
            }

            if (bisher != tid && !Verbund.KannAufnehmen(traeger, f, arten, alle))
            {
                return Fehler.Konflikt("fz.voll", "Dieses Fahrzeug kann es nicht aufnehmen (Art oder Höchstzahl).");
            }
        }

        f.Verbinden(befehl.TraegerId, true);
        if (traeger is { Breite: { } b, Laenge: { } l })
        {
            foreach (var k in Mitgefuehrt(f, alle).Prepend(f))
            {
                k.Sichten(b, l, traeger.GenauigkeitM, k.Rssi, traeger.Gesehen ?? Jetzt);
            }
        }

        await speicher.SpeichernAsync(ct);
        if (einsatz is not null && bisher != befehl.TraegerId)
        {
            await VerbundLoggenAsync(einsatz.Id, befehl.Akteur, f, bisher, befehl.TraegerId, alle, arten, ct);
            await einsaetze.GeaendertAsync(einsatz.Id, ct);
        }

        return Erledigt.Wert;
    }

    public async Task<Result<MaengellisteDto>> Handle(MaengellisteAbfrage anfrage, CancellationToken ct)
    {
        var fahrzeuge = await speicher.FahrzeugeAsync(false, ct);
        var maengel = await speicher.MaengelAsync(Jetzt - BehobenSichtbar, ct);
        var namen = (await mitglieder.ImMandantAsync(ct)).ToDictionary(m => m.KontoId, m => m.Name);
        return new MaengellisteDto(
            [.. Sortiert(fahrzeuge).Select(f => new MangelfahrzeugDto(f.Id, f.Name, f.Kuerzel, f.Farbe, f.NichtEinsatzbereit))],
            [.. maengel.Where(m => fahrzeuge.Any(f => f.Id == m.FahrzeugId)).OrderBy(m => m.Behoben is not null).ThenByDescending(m => m.Erfasst).Select(m => MangelDto(m, namen))]);
    }

    public async Task<Result<MangelDto>> Handle(MangelSpeichernBefehl befehl, CancellationToken ct)
    {
        var d = befehl.Daten;
        if ((await speicher.FahrzeugeAsync(false, ct)).All(f => f.Id != d.FahrzeugId))
        {
            return Fehler.NichtGefunden("fz.fahrzeug", "Fahrzeug nicht gefunden.");
        }

        Mangel m;
        if (befehl.Id is { } id)
        {
            m = (await speicher.MangelAsync(id, ct))!;
            if (m is null)
            {
                return Fehler.NichtGefunden("fz.mangel_fehlt", "Mangel nicht gefunden.");
            }

            var r = m.Aendern(d.Text, d.Einsatzrelevant);
            if (!r.IstErfolg)
            {
                return r.Fehler!;
            }
        }
        else
        {
            var r = Mangel.Neu(d.FahrzeugId, d.Text, d.Einsatzrelevant, befehl.Akteur, Jetzt);
            if (!r.IstErfolg)
            {
                return r.Fehler!;
            }

            m = r.Wert;
            speicher.Hinzufuegen(m);
        }

        await speicher.SpeichernAsync(ct);
        var namen = (await mitglieder.ImMandantAsync(ct)).ToDictionary(x => x.KontoId, x => x.Name);
        return MangelDto(m, namen);
    }

    public async Task<Result<Erledigt>> Handle(MangelLoeschenBefehl befehl, CancellationToken ct)
    {
        if (await speicher.MangelAsync(befehl.Id, ct) is not { } m)
        {
            return Fehler.NichtGefunden("fz.mangel_fehlt", "Mangel nicht gefunden.");
        }

        speicher.Entfernen(m);
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(MangelBehebenBefehl befehl, CancellationToken ct)
    {
        if (await speicher.MangelAsync(befehl.Id, ct) is not { } m)
        {
            return Fehler.NichtGefunden("fz.mangel_fehlt", "Mangel nicht gefunden.");
        }

        var r = m.Beheben(befehl.Bemerkung, befehl.Akteur, Jetzt);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(MangelOeffnenBefehl befehl, CancellationToken ct)
    {
        if (await speicher.MangelAsync(befehl.Id, ct) is not { } m)
        {
            return Fehler.NichtGefunden("fz.mangel_fehlt", "Mangel nicht gefunden.");
        }

        m.Oeffnen();
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<Erledigt>> Handle(FahrzeugBereitschaftBefehl befehl, CancellationToken ct)
    {
        if ((await speicher.FahrzeugeAsync(false, ct)).FirstOrDefault(f => f.Id == befehl.Id) is not { } f)
        {
            return Fehler.NichtGefunden("fz.fahrzeug", "Fahrzeug nicht gefunden.");
        }

        var r = f.Bereitschaft(befehl.Grund);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<FahrzeugeDto>> Handle(FahrzeugeImEinsatzAbfrage anfrage, CancellationToken ct)
    {
        var z = await einsaetze.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler!;
        }

        var e = await speicher.FahrzeugeinstellungenAsync(ct);
        var sichtbar = z.Wert.FunktionAn(FunktionFahrzeuge) && e.SichtbarImEinsatz(z.Wert.Teilnehmend, z.Wert.Leitung);
        if (!sichtbar)
        {
            return new FahrzeugeDto(false, false, e.BlassMin, []);
        }

        var verbindbar = z.Wert.Laeuft && (z.Wert.Teilnehmend || z.Wert.Leitung);
        var insassen = e.PersonenImFahrzeug && z.Wert.FunktionAn(FunktionInsassen) ? await speicher.InsassenAsync(z.Wert.Id, ct) : [];
        return new FahrzeugeDto(true, verbindbar, e.BlassMin, await LageAsync(insassen, verbindbar, ct));
    }

    public async Task<Result<FahrzeugeDto>> Handle(FahrzeugeOhneEinsatzAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.FahrzeugeinstellungenAsync(ct);
        var b = await berechtigungen.ImMandantAsync(anfrage.Akteur, ct);
        if (!e.SichtbarOhneEinsatz(b.Hat(Rechte.FahrzeugeSehen)))
        {
            return new FahrzeugeDto(false, false, e.BlassMin, []);
        }

        var verbindbar = b.Hat(Rechte.KarteEinstellen);
        return new FahrzeugeDto(true, verbindbar, e.BlassMin, await LageAsync([], verbindbar, ct));
    }

    public async Task<Result<FahrzeugsichtungErgebnisDto>> Handle(FahrzeugsichtungBefehl befehl, CancellationToken ct)
    {
        var d = befehl.Daten;
        if (d is not { Breite: >= -90 and <= 90, Laenge: >= -180 and <= 180 } || d.Beacons is null || d.Beacons.Count > 100)
        {
            return Fehler.Validierung("fz.sichtung", "Ungültige Meldung.");
        }

        var e = await speicher.FahrzeugeinstellungenAsync(ct);
        EinsatzZugriffDto? einsatz = null;
        if (d.EinsatzId is { } eid)
        {
            var z = await einsaetze.LadenAsync(befehl.Akteur, eid, ct);
            if (!z.IstErfolg)
            {
                return z.Fehler!;
            }

            // FZ-04: nur Teilnehmende im laufenden Einsatz mit der Funktion «Fahrzeuge»
            if (!z.Wert.Laeuft || !z.Wert.Teilnehmend || !z.Wert.FunktionAn(FunktionFahrzeuge))
            {
                return Fehler.Verboten("fz.teilnahme", "Fahrzeuge melden nur Teilnehmende im laufenden Einsatz.");
            }

            einsatz = z.Wert;
        }
        else if (!e.AusserhalbErlaubt)
        {
            return Fehler.Verboten("fz.ausserhalb", "Meldungen ausserhalb von Einsätzen sind nicht erlaubt.");
        }

        var arten = (await speicher.ArtenAsync(ct)).ToDictionary(a => a.Id);
        var alle = await speicher.FahrzeugeAsync(false, ct);
        var jetzt = Jetzt;
        var abstand = einsatz is null ? TimeSpan.FromMinutes(e.AbstandAusserhalbMin) : TimeSpan.FromSeconds(e.AbstandEinsatzS);

        var gesehen = new List<(Fahrzeug F, BeaconsichtungDto B)>();
        foreach (var b in d.Beacons)
        {
            var uuid = Beacon.Uuid(b.Uuid);
            if (uuid is not null && alle.FirstOrDefault(f => f.Trifft(e.StandardUuid, uuid, b.Major, b.Minor)) is { } f && gesehen.All(x => x.F.Id != f.Id))
            {
                gesehen.Add((f, b));
            }
        }

        var uebernommen = new List<Fahrzeug>();
        foreach (var (f, b) in gesehen)
        {
            if (b.BatterieProzent is { } akku)
            {
                f.Batterie(akku, jetzt);
            }

            // FZ-04/FZ-05: je Fahrzeug höchstens im eingestellten Abstand; innerhalb nur stärkere Meldungen
            var frisch = f.Gesehen is { } g && jetzt - g < abstand && (einsatz is null || await speicher.GesichtetAsync(einsatz.Id, f.Id, ct));
            if (frisch && (einsatz is null || (b.Rssi ?? int.MinValue) <= (f.Rssi ?? int.MinValue)))
            {
                continue;
            }

            f.Sichten(d.Breite, d.Laenge, d.GenauigkeitM, b.Rssi, jetzt);
            uebernommen.Add(f);
        }

        // FZ-08: Automatik des Verbunds
        var aenderungen = new List<Verbund.Aenderung>();
        IReadOnlyList<Guid> voll = [];
        if (e.Automatik && gesehen.Count > 0)
        {
            aenderungen.AddRange(Verbund.Automatik([.. gesehen.Select(x => x.F)], alle, arten, d.Breite, d.Laenge, out voll));
        }

        // Aufgenommene Fahrzeuge stehen beim Träger
        foreach (var f in uebernommen.ToList())
        {
            foreach (var k in Mitgefuehrt(f, alle).Where(k => gesehen.All(x => x.F.Id != k.Id)))
            {
                k.Sichten(d.Breite, d.Laenge, d.GenauigkeitM, k.Rssi, jetzt);
            }
        }

        Guid? imFahrzeug = null;
        if (einsatz is not null)
        {
            foreach (var f in uebernommen)
            {
                var letzte = await speicher.LetzteSichtungAsync(einsatz.Id, f.Id, ct);
                if (letzte is null || jetzt - letzte.Value >= abstand)
                {
                    if (letzte is null)
                    {
                        await einsaetze.LoggenAsync(einsatz.Id, befehl.Akteur, "fz_gesehen", new Dictionary<string, string> { ["fahrzeug"] = f.Name }, ct);
                    }

                    speicher.Hinzufuegen(Fahrzeugsichtung.Neu(einsatz.Id, f.Id, befehl.Akteur, d.Breite, d.Laenge, gesehen.First(x => x.F.Id == f.Id).B.Rssi, jetzt));
                }
            }

            foreach (var a in aenderungen)
            {
                var f = alle.First(x => x.Id == a.FahrzeugId);
                await VerbundLoggenAsync(einsatz.Id, null, f, a.BisherigerTraegerId, a.TraegerId, alle, arten, ct);
            }

            imFahrzeug = await InsassenAsync(einsatz, befehl.Akteur, e, gesehen, arten, jetzt, ct);
        }

        await speicher.SpeichernAsync(ct);
        if (einsatz is not null)
        {
            var positionen = uebernommen.SelectMany(f => Mitgefuehrt(f, alle).Prepend(f)).DistinctBy(f => f.Id)
                .Select(f => new FahrzeugPosition(f.Id, f.Name, d.Breite, d.Laenge, jetzt)).ToList();
            await aufzeichnung.FahrzeugeAsync(einsatz.Id, positionen, ct);
            if (uebernommen.Count > 0 || aenderungen.Count > 0)
            {
                await einsaetze.GeaendertAsync(einsatz.Id, ct);
            }
        }

        return new FahrzeugsichtungErgebnisDto([.. gesehen.Select(x => x.F.Id)], [.. uebernommen.Select(f => f.Id)], imFahrzeug, voll);
    }

    public async Task<Result<BeaconkonfigurationDto>> Handle(BeaconkonfigurationAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.FahrzeugeinstellungenAsync(ct);
        var fahrzeuge = (await speicher.FahrzeugeAsync(false, ct)).Where(f => f is { Major: not null, Minor: not null }).ToList();
        var uuids = new[] { e.StandardUuid }.Concat(e.WeitereUuids).Concat(fahrzeuge.Select(f => f.Uuid).OfType<string>()).Distinct().ToList();
        return new BeaconkonfigurationDto(
            uuids,
            e.AbstandEinsatzS,
            e.AusserhalbErlaubt,
            e.AbstandAusserhalbMin,
            e.InsassenRssi,
            [.. Sortiert(fahrzeuge).Select(f => new FahrzeugbeaconDto(f.Id, f.Name, f.Uuid ?? e.StandardUuid, f.Major!.Value, f.Minor!.Value, f.Mac))]);
    }

    /// <summary>Alle Fahrzeuge, die (auch über mehrere Stufen) auf <paramref name="f"/> verladen sind.</summary>
    private static IEnumerable<Fahrzeug> Mitgefuehrt(Fahrzeug f, IReadOnlyCollection<Fahrzeug> alle)
    {
        var offen = new Queue<Guid>([f.Id]);
        var gesehen = new HashSet<Guid> { f.Id };
        while (offen.TryDequeue(out var id))
        {
            foreach (var k in alle.Where(x => x.TraegerId == id && gesehen.Add(x.Id)))
            {
                offen.Enqueue(k.Id);
                yield return k;
            }
        }
    }

    private static IEnumerable<Fahrzeug> Sortiert(IEnumerable<Fahrzeug> f) => f.OrderBy(x => x.Reihenfolge).ThenBy(x => x.Name, StringComparer.CurrentCulture);

    private static FahrzeugartDto ArtDto(Fahrzeugart a) =>
        new(a.Id, a.Name, a.Symbol, a.Reihenfolge, a.Aktiv, a.NimmtPersonen, a.Wasserfahrzeug, [.. a.Aufnahmen.Select(x => new AufnahmeDto(x.ArtId, x.Max))], a.GesamtMax);

    private static FahrzeugDto FahrzeugDto(Fahrzeug f, int offen) =>
        new(f.Id, f.Name, f.Beschreibung, f.ArtId, f.Kuerzel, f.Farbe, f.Uuid, f.Major, f.Minor, f.Mac, f.Reihenfolge, f.GesamtMax, f.Breite, f.Laenge,
            f.Gesehen, f.BatterieProzent, f.TraegerId, f.NichtEinsatzbereit, offen);

    private static FahrzeugeinstellungenDto EinstellungenDto(Fahrzeugeinstellungen e) =>
        new(e.StandardUuid, e.WeitereUuids, e.SichtEinsatz, e.SichtOhneEinsatz, e.Oeffentlich, e.BlassMin, e.AbstandEinsatzS, e.AusserhalbErlaubt,
            e.AbstandAusserhalbMin, e.Automatik, e.PersonenImFahrzeug, e.InsassenRssi);

    private static MangelDto MangelDto(Mangel m, IReadOnlyDictionary<Guid, string> namen) =>
        new(m.Id, m.FahrzeugId, m.Text, m.Einsatzrelevant, m.Erfasst, m.ErfasstVon is { } v ? namen.GetValueOrDefault(v) : null, m.Behoben,
            m.BehobenVon is { } b ? namen.GetValueOrDefault(b) : null, m.Bemerkung);

    private async Task<Fehler?> BeaconDoppeltAsync(Fahrzeug f, IReadOnlyList<Fahrzeug> alle, CancellationToken ct)
    {
        if (f.Major is not { } major || f.Minor is not { } minor)
        {
            return null;
        }

        var e = await speicher.FahrzeugeinstellungenAsync(ct);
        return alle.Any(x => x.Id != f.Id && x.Trifft(e.StandardUuid, f.Uuid ?? e.StandardUuid, major, minor))
            ? Fehler.Konflikt("fz.beacon_doppelt", "Dieses Beacon gehört schon zu einem anderen Fahrzeug.")
            : null;
    }

    private async Task<IReadOnlyList<FahrzeugLageDto>> LageAsync(IReadOnlyList<Insasse> insassen, bool verbindbar, CancellationToken ct)
    {
        var arten = (await speicher.ArtenAsync(ct)).ToDictionary(a => a.Id);
        var alle = await speicher.FahrzeugeAsync(false, ct);
        var maengel = (await speicher.MaengelAsync(Jetzt, ct)).Where(m => m.Behoben is null && m.Einsatzrelevant).ToList();
        return [.. Sortiert(alle).Select(f =>
        {
            var art = arten.GetValueOrDefault(f.ArtId);
            var spitze = Verbund.Spitze(f, alle);
            return new FahrzeugLageDto(
                f.Id,
                f.Name,
                f.Kuerzel,
                f.Farbe,
                f.ArtId,
                art?.Name ?? string.Empty,
                art?.Symbol,
                art?.Wasserfahrzeug ?? false,
                art?.NimmtPersonen ?? false,
                spitze.Breite ?? f.Breite,
                spitze.Laenge ?? f.Laenge,
                f.GenauigkeitM,
                f.Gesehen,
                f.BatterieProzent,
                f.TraegerId,
                f.VonHand,
                f.NichtEinsatzbereit,
                [.. maengel.Where(m => m.FahrzeugId == f.Id).Select(m => m.Text)],
                [.. insassen.Where(i => i.FahrzeugId == f.Id).Select(i => i.KontoId)],
                verbindbar ? [.. alle.Where(t => t.Id == f.TraegerId || Verbund.KannAufnehmen(t, f, arten, alle)).Select(t => t.Id)] : []);
        })];
    }

    private async Task VerbundLoggenAsync(
        Guid einsatzId,
        Guid? akteur,
        Fahrzeug f,
        Guid? bisher,
        Guid? neu,
        IReadOnlyCollection<Fahrzeug> alle,
        IReadOnlyDictionary<Guid, Fahrzeugart> arten,
        CancellationToken ct)
    {
        string Name(Guid? id) => alle.FirstOrDefault(x => x.Id == id)?.Name ?? "?";
        bool Zieht(Guid? id) => alle.FirstOrDefault(x => x.Id == id) is { } t && arten.GetValueOrDefault(t.ArtId)?.NimmtPersonen == true;
        if (bisher is not null)
        {
            // Zugfahrzeuge (nehmen Personen) ziehen: anhängen/abhängen; sonst verladen/abladen
            await einsaetze.LoggenAsync(einsatzId, akteur, Zieht(bisher) ? "fz_abgehaengt" : "fz_abgeladen", new Dictionary<string, string> { ["fahrzeug"] = f.Name, ["traeger"] = Name(bisher) }, ct);
        }

        if (neu is not null)
        {
            await einsaetze.LoggenAsync(einsatzId, akteur, Zieht(neu) ? "fz_angehaengt" : "fz_verladen", new Dictionary<string, string> { ["fahrzeug"] = f.Name, ["traeger"] = Name(neu) }, ct);
        }
    }

    /// <summary>FZ-09: Die Person gilt im Fahrzeug mit dem stärksten Beacon ab der eingestellten Signalstärke.</summary>
    private async Task<Guid?> InsassenAsync(
        EinsatzZugriffDto einsatz,
        Guid konto,
        Fahrzeugeinstellungen e,
        IReadOnlyList<(Fahrzeug F, BeaconsichtungDto B)> gesehen,
        IReadOnlyDictionary<Guid, Fahrzeugart> arten,
        DateTimeOffset jetzt,
        CancellationToken ct)
    {
        if (!e.PersonenImFahrzeug || !einsatz.FunktionAn(FunktionInsassen))
        {
            return null;
        }

        var fahrzeug = gesehen
            .Where(x => x.B.Rssi is { } r && r >= e.InsassenRssi && x.F.TraegerId is null && arten.GetValueOrDefault(x.F.ArtId)?.NimmtPersonen == true)
            .OrderByDescending(x => x.B.Rssi)
            .Select(x => x.F)
            .FirstOrDefault();
        var bisher = (await speicher.InsassenAsync(einsatz.Id, ct)).FirstOrDefault(i => i.KontoId == konto);
        if (fahrzeug is null)
        {
            if (bisher is not null)
            {
                speicher.Entfernen(bisher);
            }

            return null;
        }

        if (bisher is null)
        {
            speicher.Hinzufuegen(Insasse.Neu(einsatz.Id, konto, fahrzeug.Id, jetzt));
        }
        else if (bisher.FahrzeugId != fahrzeug.Id)
        {
            bisher.FahrzeugId = fahrzeug.Id;
            bisher.Seit = jetzt;
        }

        return fahrzeug.Id;
    }
}
