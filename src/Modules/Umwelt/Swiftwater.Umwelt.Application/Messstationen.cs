using System.Globalization;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.SharedKernel;
using Swiftwater.Umwelt.Contracts;
using Swiftwater.Umwelt.Domain;

namespace Swiftwater.Umwelt.Application;

public sealed record MessstationenAbfrage(Guid Akteur);

public sealed record EinsatzMessstationenAbfrage(Guid Akteur, Guid EinsatzId);

public sealed record MeineStationenBefehl(Guid Akteur, MeineStationenAnfrage Daten);

public sealed record UmwelteinstellungenAbfrage;

public sealed record UmwelteinstellungenAendernBefehl(UmwelteinstellungenDto Daten);

public sealed record QuellenstandAbfrage;

/// <summary>
/// Pegel und Abfluss: Messstationen des BAFU mit aktuellen Werten (PA-01 bis PA-08). Die Werte holt der Server
/// für alle Mandanten gemeinsam und hält sie zwischen (<see cref="IMessdatenQuelle"/>); Funktion «hydro» je Einsatztyp.
/// </summary>
public sealed partial class Messstationen(
    IUmweltSpeicher speicher,
    IMessdatenQuelle quelle,
    IEinsatzZugriff einsaetze,
    IEinsatzorte orte,
    TimeProvider zeit) :
    IHandler<MessstationenAbfrage, MessstationenDto>,
    IHandler<EinsatzMessstationenAbfrage, EinsatzMessstationenDto>,
    IHandler<MeineStationenBefehl, Erledigt>,
    IHandler<UmwelteinstellungenAbfrage, UmwelteinstellungenDto>,
    IHandler<UmwelteinstellungenAendernBefehl, Erledigt>,
    IHandler<QuellenstandAbfrage, IReadOnlyList<QuellenstandDto>>
{
    public const string Funktion = "hydro";

    private static readonly Fehler FunktionAus = Fehler.Verboten("funktion.aus", "Diese Funktion ist beim Einsatztyp ausgeschaltet.");

    public async Task<Result<MessstationenDto>> Handle(MessstationenAbfrage anfrage, CancellationToken ct)
    {
        var daten = await quelle.AktuellAsync(ct);
        var meine = await speicher.MeineAsync(anfrage.Akteur, false, ct);
        return new MessstationenDto(
            [.. daten.Stationen.Values.OrderBy(s => s.Gewaesser, StringComparer.Ordinal).ThenBy(s => s.Name, StringComparer.Ordinal).Select(s => Dto(s, daten.WerteVon(s.Id), null))],
            daten.Abgerufen,
            daten.Erreichbar,
            meine?.Stationen ?? []);
    }

    public async Task<Result<EinsatzMessstationenDto>> Handle(EinsatzMessstationenAbfrage anfrage, CancellationToken ct)
    {
        var z = await einsaetze.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler!;
        }

        if (!z.Wert.FunktionAn(Funktion))
        {
            return FunktionAus;
        }

        var e = await speicher.EinstellungenAsync(ct);
        var daten = await quelle.AktuellAsync(ct);
        var punkte = (await orte.PlsAsync(z.Wert.Id, ct)).Select(o => (o.Breite, o.Laenge)).ToList();
        var naechste = daten.Naechste(punkte, e.UmkreisKm, e.Anzahl, e.Seen);
        var protokoll = await speicher.MessungenAsync(z.Wert.Id, ct);

        // PA-06: Werte zu Beginn festhalten, sobald ein PLS bekannt ist und die Quellen Werte liefern
        if (z.Wert.Laeuft && naechste.Count > 0 && !protokoll.Any(m => m.Phase == Einsatzmessung.Beginn))
        {
            protokoll = [.. protokoll, .. await Festhalten.AsyncFuer(speicher, einsaetze, z.Wert.Id, Einsatzmessung.Beginn, naechste, daten, zeit.GetUtcNow(), ct)];
        }

        var ueberwachung = await UeberwachenAsync(anfrage.Akteur, z.Wert, e, daten, punkte, protokoll, ct);
        return new EinsatzMessstationenDto(
            [.. naechste.Select(x => Dto(x.Station, daten.WerteVon(x.Station.Id), Math.Round(x.DistanzM)))],
            [.. protokoll.Select(m => new EinsatzmessungDto(m.Phase, m.Zeit, m.StationId, m.Name, m.DistanzM, m.Abfluss, m.PegelMeereshoehe, m.Pegel, m.Temperatur, m.Gefahrenstufe, m.Messzeit))],
            daten.Abgerufen,
            daten.Erreichbar,
            ueberwachung);
    }

    public async Task<Result<Erledigt>> Handle(MeineStationenBefehl befehl, CancellationToken ct)
    {
        var meine = (await speicher.MeineAsync(befehl.Akteur, true, ct))!;
        var r = meine.Setzen(befehl.Daten.Stationen ?? []);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<UmwelteinstellungenDto>> Handle(UmwelteinstellungenAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        return new UmwelteinstellungenDto(e.UmkreisKm, e.Anzahl, e.Seen, e.WarnungAn, e.AnstiegProzent, e.AnstiegCm, e.ZeitfensterMin, e.FlussaufwaertsKm, e.GefahrenstufeWarnen);
    }

    public async Task<Result<Erledigt>> Handle(UmwelteinstellungenAendernBefehl befehl, CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        var d = befehl.Daten;
        var r = e.Aendern(d.UmkreisKm, d.Anzahl, d.Seen);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        r = e.WarnungAendern(d.WarnungAn, d.AnstiegProzent, d.AnstiegCm, d.ZeitfensterMin, d.FlussaufwaertsKm, d.GefahrenstufeWarnen);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public Task<Result<IReadOnlyList<QuellenstandDto>>> Handle(QuellenstandAbfrage anfrage, CancellationToken ct) =>
        Task.FromResult<Result<IReadOnlyList<QuellenstandDto>>>(Result.Erfolg(quelle.Stand()));

    internal static MessstationDto Dto(Station s, Messwerte w, double? distanz) => new(
        s.Id, s.Name, s.Gewaesser, s.See, s.Breite, s.Laenge, w.Abfluss, w.PegelMeereshoehe, w.Pegel, w.Temperatur, w.Gefahrenstufe, w.Einordnung, w.Messzeit, distanz);
}

/// <summary>Werte der nächsten Stationen festhalten und ins Einsatzlog schreiben (PA-06).</summary>
internal static class Festhalten
{
    public static async Task<IReadOnlyList<Einsatzmessung>> AsyncFuer(
        IUmweltSpeicher speicher,
        IEinsatzZugriff einsaetze,
        Guid einsatzId,
        string phase,
        IReadOnlyList<(Station Station, double DistanzM)> stationen,
        Messdaten daten,
        DateTimeOffset jetzt,
        CancellationToken ct)
    {
        var neu = stationen.Select(x => Einsatzmessung.Neu(einsatzId, phase, jetzt, x.Station, x.DistanzM, daten.WerteVon(x.Station.Id))).ToList();
        foreach (var m in neu)
        {
            speicher.Hinzufuegen(m);
        }

        await speicher.SpeichernAsync(ct);
        foreach (var m in neu)
        {
            await einsaetze.LoggenAsync(einsatzId, null, phase == Einsatzmessung.Beginn ? "pa_beginn" : "pa_ende", new Dictionary<string, string>
            {
                ["station"] = m.Name,
                ["werte"] = Werte(m.Werte),
                ["distanz"] = (m.DistanzM / 1000).ToString("0.0", CultureInfo.InvariantCulture),
            }, ct);
        }

        return neu;
    }

    /// <summary>Messwerte mit Einheiten, sprachneutral (Zahlen mit Punkt).</summary>
    internal static string Werte(Messwerte w)
    {
        var c = CultureInfo.InvariantCulture;
        var teile = new List<string>();
        if (w.Abfluss is { } q)
        {
            teile.Add(string.Create(c, $"{q.ToString(q < 1 ? "0.000" : q < 10 ? "0.00" : "0.0", c)} m³/s"));
        }

        if (w.PegelMeereshoehe is { } h)
        {
            teile.Add(string.Create(c, $"{h:0.00} m ü. M."));
        }

        if (w.Pegel is { } p)
        {
            teile.Add(string.Create(c, $"{p:0.00} m"));
        }

        if (w.Temperatur is { } t)
        {
            teile.Add(string.Create(c, $"{t:0.0} °C"));
        }

        if (w.Gefahrenstufe is { } g)
        {
            teile.Add(string.Create(c, $"GS {g}"));
        }

        return teile.Count > 0 ? string.Join(" · ", teile) : "–";
    }
}

/// <summary>Am Ende des Einsatzes die Werte der nächsten Stationen festhalten (PA-06).</summary>
internal sealed class UmweltEinsatzEnde(IUmweltSpeicher speicher, IMessdatenQuelle quelle, IEinsatzZugriff einsaetze, IEinsatzorte orte, TimeProvider zeit)
    : ITeilnahmeBeendet
{
    public async Task BeendetAsync(Guid einsatzId, Guid? kontoId, CancellationToken ct)
    {
        if (kontoId is not null)
        {
            return;
        }

        var protokoll = await speicher.MessungenAsync(einsatzId, ct);
        if (protokoll.Count == 0 || protokoll.Any(m => m.Phase == Einsatzmessung.Ende))
        {
            return; // nur wenn die Funktion im Einsatz genutzt wurde (Werte zu Beginn vorhanden)
        }

        var e = await speicher.EinstellungenAsync(ct);
        var daten = await quelle.AktuellAsync(ct);
        var punkte = (await orte.PlsAsync(einsatzId, ct)).Select(o => (o.Breite, o.Laenge)).ToList();
        var naechste = daten.Naechste(punkte, e.UmkreisKm, e.Anzahl, e.Seen);
        if (naechste.Count > 0)
        {
            await Festhalten.AsyncFuer(speicher, einsaetze, einsatzId, Einsatzmessung.Ende, naechste, daten, zeit.GetUtcNow(), ct);
        }
    }
}

/// <summary>Wassertemperatur der nächsten Flussstation für die Wasserzeit (WZT-04).</summary>
internal sealed class Wassertemperatur(IMessdatenQuelle quelle) : IWassertemperatur
{
    public async Task<WassertemperaturErgebnis> NaechsteAsync(IReadOnlyList<(double Breite, double Laenge)> punkte, double umkreisKm, CancellationToken ct)
    {
        var daten = await quelle.AktuellAsync(ct);
        if (!daten.Erreichbar && daten.Abgerufen is null)
        {
            return new WassertemperaturErgebnis(false, null, null, null);
        }

        var beste = punkte
            .SelectMany(p => daten.Stationen.Values
                .Where(s => !s.See && daten.WerteVon(s.Id).Temperatur is not null)
                .Select(s => (Station: s, Distanz: Distanz.Meter(p.Breite, p.Laenge, s.Breite, s.Laenge))))
            .Where(x => x.Distanz <= umkreisKm * 1000)
            .OrderBy(x => x.Distanz)
            .Select(x => x.Station)
            .FirstOrDefault();
        if (beste is null)
        {
            return new WassertemperaturErgebnis(true, null, null, null);
        }

        var w = daten.WerteVon(beste.Id);
        return new WassertemperaturErgebnis(true, w.Temperatur, Einsatzmessung.Anzeigename(beste), w.Messzeit);
    }
}

internal sealed class UmweltPersonEntfernt(IUmweltSpeicher speicher) : IPersonEntfernt
{
    public Task EntferntAsync(Guid kontoId, bool kontoGeloescht, CancellationToken ct) => speicher.PersonLoeschenAsync(kontoId, ct);
}
