using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.SharedKernel;
using Swiftwater.Umwelt.Contracts;
using Swiftwater.Umwelt.Domain;

namespace Swiftwater.Umwelt.Application;

public sealed record EinsatzFliessAbfrage(Guid Akteur, Guid EinsatzId);

public sealed record KennlinieAbfrage(string StationId);

public sealed record KennlinienAbfrage;

public sealed record KennlinieBerechnenBefehl(string StationId);

public sealed record KennlinieUebersteuernBefehl(string StationId, KennlinieAnfrage Daten);

public sealed record StationsgeschwindigkeitenAbfrage;

public sealed record FliesseinstellungenAbfrage;

public sealed record FliesseinstellungenAendernBefehl(FliesseinstellungenDto Daten);

/// <summary>Kennlinien nachts nachführen: höchstens <paramref name="Hoechstens"/> veraltete je Lauf.</summary>
public sealed record KennlinienNachfuehrenBefehl(int Hoechstens = 3);

/// <summary>
/// Kennlinie und Vorhersage der Fliessgeschwindigkeit (PA-09, PA-10, PA-12): Kennlinie v(Q) je Station, Driftspanne,
/// Vorhersage an der Bezugsstation des Einsatzes und Meldungen relevanter Veränderungen. Funktionen «hydro» und «flow» des
/// Einsatztyps; die Meldungen zusätzlich mit «flownote».
/// </summary>
public sealed class Fliessgeschwindigkeit(
    IUmweltSpeicher speicher,
    IMessdatenQuelle quelle,
    IKennlinienrechner rechner,
    IAbflussvorhersage vorhersage,
    IEinsatzZugriff einsaetze,
    IEinsatzorte orte,
    ILagestand lage,
    TimeProvider zeit) :
    IHandler<EinsatzFliessAbfrage, FliessvorhersageDto>,
    IHandler<KennlinieAbfrage, KennlinieDto>,
    IHandler<KennlinienAbfrage, IReadOnlyList<KennlinieKurzDto>>,
    IHandler<KennlinieBerechnenBefehl, KennlinieDto>,
    IHandler<KennlinieUebersteuernBefehl, KennlinieDto>,
    IHandler<StationsgeschwindigkeitenAbfrage, IReadOnlyList<StationsgeschwindigkeitDto>>,
    IHandler<FliesseinstellungenAbfrage, FliesseinstellungenDto>,
    IHandler<FliesseinstellungenAendernBefehl, Erledigt>,
    IHandler<KennlinienNachfuehrenBefehl, int>
{
    public const string Funktion = "flow";
    public const string FunktionMeldungen = "flownote";

    private static readonly int[] Stunden = [0, 3, 12, 24, 48];
    private static readonly Fehler FunktionAus = Fehler.Verboten("funktion.aus", "Diese Funktion ist beim Einsatztyp ausgeschaltet.");
    private static readonly Fehler StationFehlt = Fehler.NichtGefunden("station.unbekannt", "Diese Messstation ist nicht bekannt.");

    public async Task<Result<FliessvorhersageDto>> Handle(EinsatzFliessAbfrage anfrage, CancellationToken ct)
    {
        var z = await einsaetze.LadenAsync(anfrage.Akteur, anfrage.EinsatzId, ct);
        if (!z.IstErfolg)
        {
            return z.Fehler!;
        }

        if (!z.Wert.FunktionAn(Messstationen.Funktion) || !z.Wert.FunktionAn(Funktion))
        {
            return FunktionAus;
        }

        var e = await speicher.EinstellungenAsync(ct);
        var pls = await orte.PlsAsync(z.Wert.Id, ct);
        if (pls.Count == 0)
        {
            return Leer("kein_pls", e);
        }

        var daten = await quelle.AktuellAsync(ct);
        var bezug = await BezugsstationAsync(daten, e, pls[0].Breite, pls[0].Laenge, ct);
        if (bezug is null)
        {
            return Leer("keine_station", e);
        }

        var (station, distanz, lagebezug) = bezug.Value;
        var k = await KennlinieFuerAsync(station, ct);
        if (k is null)
        {
            return Leer("berechnung", e) with { StationId = station.Id, Name = station.Name, Gewaesser = station.Gewaesser };
        }

        var basis = Leer(k.Daten.Vorhanden ? "keine_werte" : "keine_kennlinie", e) with
        {
            StationId = station.Id,
            Name = station.Name,
            Gewaesser = station.Gewaesser,
            Breite = station.Breite,
            Laenge = station.Laenge,
            DistanzM = Math.Round(distanz),
            Lage = lagebezug,
            Quelle = k.Daten.Quelle,
            Meldung = k.Daten.Meldung,
        };
        var w = daten.WerteVon(station.Id);
        if (!k.Daten.Vorhanden || w.Abfluss is not { } q0 || w.Messzeit is not { } t0)
        {
            await speicher.SpeichernAsync(ct);
            return basis;
        }

        var (stunden, bafu) = await vorhersage.AbrufenAsync(station.Id, ct);
        var verlauf = Abflussverlauf.Bilden(q0, t0, stunden, bafu);
        var stand = await lage.StandAsync(z.Wert.Id, ct);
        var eingestellt = stand.Fliessgeschwindigkeit;
        var faktoren = e.Drift;
        var (a, m) = (k.Daten.A, k.Daten.M);

        var u = await speicher.FliessueberwachungAsync(z.Wert.Id, ct);
        if (z.Wert.Laeuft && z.Wert.FunktionAn(FunktionMeldungen) && (u is null || u.Faellig(zeit.GetUtcNow())))
        {
            u = await MeldenAsync(anfrage.Akteur, z.Wert.Id, u, station, distanz, k, verlauf, eingestellt, w, e, ct);
        }

        await speicher.SpeichernAsync(ct);
        var abweichung = eingestellt is { } ein ? Fliessmeldungen.Groesste(a, m, verlauf, ein, e.Meldeschwellen) : null;
        return basis with
        {
            Zustand = "bereit",
            Abfluss = verlauf.Abfluss,
            Messzeit = verlauf.Zeit,
            VorhersageAusgabe = verlauf.VorhersageAusgabe,
            Reihe = [.. verlauf.Reihe.Select(p => new VorhersagepunktDto(
                p.Zeit, p.Abfluss, p.Tief is null, Dto(Fliessrechnung.Drift(a, m, p.Abfluss, faktoren, p.Tief, p.Hoch))!))],
            Kennzahlen = [.. Stunden.Select(h => (h, x: verlauf.Nach(h)))
                .Where(x => x.x is not null)
                .Select(x => new KennzahlDto(x.h, x.x!.Value.Abfluss, Dto(Fliessrechnung.Drift(a, m, x.x.Value.Abfluss, faktoren, x.x.Value.Tief, x.x.Value.Hoch))!))],
            Eingestellt = eingestellt,
            Vorschlag = Dto(Fliessrechnung.Drift(a, m, q0, faktoren)),
            Abweichung = abweichung is { } g ? new FliessabweichungDto(g.Stunden, g.Abfluss, Dto(g.Drift)!) : null,
            Letzte = u?.Zustand.Neueste is { } n ? new FliessmeldungDto(n.Art, n.Zeit, n.Titel, n.Text) : null,
        };
    }

    public async Task<Result<KennlinieDto>> Handle(KennlinieAbfrage anfrage, CancellationToken ct)
    {
        var daten = await quelle.AktuellAsync(ct);
        if (!daten.Stationen.TryGetValue(anfrage.StationId, out var station))
        {
            return StationFehlt;
        }

        var k = await KennlinieFuerAsync(station, ct);
        await speicher.SpeichernAsync(ct);
        return k is null
            ? Dto(Kennlinie.Neu(station.Id, station.Name, station.Gewaesser, Kennliniendaten.Ohne("berechnung"), zeit.GetUtcNow()), daten, await speicher.EinstellungenAsync(ct))
            : Dto(k, daten, await speicher.EinstellungenAsync(ct));
    }

    public async Task<Result<IReadOnlyList<KennlinieKurzDto>>> Handle(KennlinienAbfrage anfrage, CancellationToken ct) =>
        Result<IReadOnlyList<KennlinieKurzDto>>.Erfolg([.. (await speicher.KennlinienAsync(ct)).Select(k =>
            new KennlinieKurzDto(k.StationId, k.Name, k.Gewaesser, k.Daten.Quelle, k.Daten.A, k.Daten.M, k.Manuell, k.Aktualisiert, k.Daten.Meldung))]);

    public async Task<Result<KennlinieDto>> Handle(KennlinieBerechnenBefehl anfrage, CancellationToken ct)
    {
        var daten = await quelle.AktuellAsync(ct);
        if (!daten.Stationen.TryGetValue(anfrage.StationId, out var station))
        {
            return StationFehlt;
        }

        var neu = await rechner.BerechnenAsync(station, ct);
        var k = await SpeichernAsync(station, neu, ct);
        return Dto(k, daten, await speicher.EinstellungenAsync(ct));
    }

    public async Task<Result<KennlinieDto>> Handle(KennlinieUebersteuernBefehl anfrage, CancellationToken ct)
    {
        var daten = await quelle.AktuellAsync(ct);
        if (!daten.Stationen.TryGetValue(anfrage.StationId, out var station))
        {
            return StationFehlt;
        }

        var jetzt = zeit.GetUtcNow();
        var k = await speicher.KennlinieAsync(station.Id, ct);
        if (anfrage.Daten.A is { } a && anfrage.Daten.M is { } m)
        {
            if (k is null)
            {
                k = Kennlinie.Neu(station.Id, station.Name, station.Gewaesser, rechner.Ergebnis(station.Id) ?? Kennliniendaten.Ohne("berechnung"), jetzt);
                speicher.Hinzufuegen(k);
            }

            var r = k.Uebersteuern(a, m, jetzt);
            if (!r.IstErfolg)
            {
                return r.Fehler!;
            }
        }
        else
        {
            var neu = rechner.Ergebnis(station.Id) ?? await rechner.BerechnenAsync(station, ct);
            if (k is null)
            {
                k = Kennlinie.Neu(station.Id, station.Name, station.Gewaesser, neu, jetzt);
                speicher.Hinzufuegen(k);
            }
            else
            {
                k.Zuruecksetzen(neu, jetzt);
            }
        }

        await speicher.SpeichernAsync(ct);
        return Dto(k, daten, await speicher.EinstellungenAsync(ct));
    }

    public async Task<Result<IReadOnlyList<StationsgeschwindigkeitDto>>> Handle(StationsgeschwindigkeitenAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        var daten = await quelle.AktuellAsync(ct);
        var liste = new List<StationsgeschwindigkeitDto>();
        foreach (var k in (await speicher.KennlinienAsync(ct)).Where(k => k.Daten.Vorhanden))
        {
            if (daten.WerteVon(k.StationId).Abfluss is not { } q || k.Geschwindigkeit(q) is not { } v
                || Fliessrechnung.Drift(k.Daten.A, k.Daten.M, q, e.Drift) is not { } d)
            {
                continue;
            }

            liste.Add(new StationsgeschwindigkeitDto(k.StationId, Math.Round(v, 2), Dto(d)!, null, k.Daten.Quelle));
        }

        // Vorhersage in 12 h nur für wenige Stationen (je Station ein Abruf beim BAFU)
        for (var i = 0; i < liste.Count && i < 30; i++)
        {
            var s = liste[i];
            var k = await speicher.KennlinieAsync(s.StationId, ct);
            var w = daten.WerteVon(s.StationId);
            var (stunden, bafu) = await vorhersage.AbrufenAsync(s.StationId, ct);
            if (bafu is null || k is null || w.Abfluss is not { } q0 || w.Messzeit is not { } t0)
            {
                continue;
            }

            if (Abflussverlauf.Bilden(q0, t0, stunden, bafu).Nach(12) is { } x)
            {
                liste[i] = s with { In12h = Dto(Fliessrechnung.Drift(k.Daten.A, k.Daten.M, x.Abfluss, e.Drift, x.Tief, x.Hoch)) };
            }
        }

        return liste;
    }

    public async Task<Result<FliesseinstellungenDto>> Handle(FliesseinstellungenAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        await speicher.SpeichernAsync(ct);
        return new FliesseinstellungenDto(
            e.DriftTief, e.DriftHoch, e.MargeProzent, e.AbweichungProzent, e.MindestKmh, e.HorizontH, e.AbflussProzent, e.VorhersageGefahrenstufe, e.NeueVorhersage, e.FliessAlle);
    }

    public async Task<Result<Erledigt>> Handle(FliesseinstellungenAendernBefehl anfrage, CancellationToken ct)
    {
        var d = anfrage.Daten;
        var e = await speicher.EinstellungenAsync(ct);
        var r = e.FliessAendern(d.DriftTief, d.DriftHoch, d.MargeProzent, d.AbweichungProzent, d.MindestKmh, d.HorizontH, d.AbflussProzent, d.Gefahrenstufe, d.NeueVorhersage, d.Alle);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<int>> Handle(KennlinienNachfuehrenBefehl anfrage, CancellationToken ct)
    {
        var jetzt = zeit.GetUtcNow();
        var daten = await quelle.AktuellAsync(ct);
        var faellig = (await speicher.KennlinienAsync(ct)).Where(k => !k.Manuell && k.Veraltet(jetzt)).OrderBy(k => k.Aktualisiert).Take(anfrage.Hoechstens).ToList();
        foreach (var k in faellig)
        {
            var neu = rechner.Ergebnis(k.StationId)
                ?? (daten.Stationen.TryGetValue(k.StationId, out var s) ? await rechner.BerechnenAsync(s, ct) : Kennliniendaten.Ohne("station_fehlt"));
            k.Nachfuehren(neu, jetzt);
        }

        await speicher.SpeichernAsync(ct);
        return faellig.Count;
    }

    /// <summary>
    /// Bezugsstation des PLS: nächste Station mit Kennlinie flussabwärts am selben Gewässer, sonst oberhalb, sonst nach Luftlinie;
    /// Stationen ohne Kennlinie nur, wenn keine mit Kennlinie in der Nähe ist. Gesucht wird im doppelten Umkreis der Einstellungen.
    /// </summary>
    private async Task<(Station Station, double Distanz, string Lage)?> BezugsstationAsync(Messdaten daten, Umwelteinstellungen e, double breite, double laenge, CancellationToken ct)
    {
        var kennlinien = (await speicher.KennlinienAsync(ct)).ToDictionary(k => k.StationId, StringComparer.Ordinal);
        (Station Station, double Distanz, string Lage, double Wert)? beste = null;
        var kandidaten = daten.Stationen.Values
            .Where(s => !s.See && daten.WerteVon(s.Id).Abfluss is not null)
            .Select(s => (Station: s, Luft: Distanz.Meter(breite, laenge, s.Breite, s.Laenge)))
            .Where(x => x.Luft <= e.UmkreisKm * 2000)
            .OrderBy(x => x.Luft)
            .Take(8);
        foreach (var (s, luft) in kandidaten)
        {
            var k = kennlinien.GetValueOrDefault(s.Id);
            var (lagebezug, distanz) = ("luft", luft);
            if (k?.Daten is { Gwl: { } gwl, Gewiss: { } gs, A: not null }
                && await rechner.LagepunktAsync(s.Id, breite, laenge, 1500, ct) is { } p && p.Gwl == gwl)
            {
                (lagebezug, distanz) = (gs <= p.Gewiss ? "unterhalb" : "oberhalb", Math.Abs(p.Gewiss - gs));
            }

            var wert = (k is null ? 1.5 : k.Daten.Vorhanden ? 0 : 3) + lagebezug switch { "unterhalb" => 0, "oberhalb" => 1, _ => 2 } + (distanz / 1e6);
            if (beste is null || wert < beste.Value.Wert)
            {
                beste = (s, distanz, lagebezug, wert);
            }
        }

        return beste is { } b ? (b.Station, b.Distanz, b.Lage) : null;
    }

    /// <summary>Kennlinie im Mandanten: übernimmt ein neueres Ergebnis des Rechners, stösst sonst die Berechnung an (leer = läuft).</summary>
    private async Task<Kennlinie?> KennlinieFuerAsync(Station station, CancellationToken ct)
    {
        var k = await speicher.KennlinieAsync(station.Id, ct);
        var ergebnis = rechner.Ergebnis(station.Id);
        if (k is null)
        {
            if (ergebnis is null)
            {
                rechner.Einreihen(station);
                return null;
            }

            k = Kennlinie.Neu(station.Id, station.Name, station.Gewaesser, ergebnis, zeit.GetUtcNow());
            speicher.Hinzufuegen(k);
        }
        else if (!k.Manuell && k.Veraltet(zeit.GetUtcNow()))
        {
            if (ergebnis is not null)
            {
                k.Nachfuehren(ergebnis, zeit.GetUtcNow());
            }
            else
            {
                rechner.Einreihen(station);
            }
        }

        return k;
    }

    private async Task<Kennlinie> SpeichernAsync(Station station, Kennliniendaten neu, CancellationToken ct)
    {
        var k = await speicher.KennlinieAsync(station.Id, ct);
        if (k is null)
        {
            k = Kennlinie.Neu(station.Id, station.Name, station.Gewaesser, neu, zeit.GetUtcNow());
            speicher.Hinzufuegen(k);
        }
        else
        {
            k.Nachfuehren(neu, zeit.GetUtcNow());
        }

        await speicher.SpeichernAsync(ct);
        return k;
    }

    private async Task<Fliessueberwachung> MeldenAsync(
        Guid akteur,
        Guid einsatzId,
        Fliessueberwachung? u,
        Station station,
        double distanz,
        Kennlinie k,
        Abflussverlauf verlauf,
        double? eingestellt,
        Messwerte w,
        Umwelteinstellungen e,
        CancellationToken ct)
    {
        var jetzt = zeit.GetUtcNow();
        if (u is null)
        {
            u = Fliessueberwachung.Neu(einsatzId);
            speicher.Hinzufuegen(u);
        }

        var ort = (station.Gewaesser.Length > 0 ? station.Gewaesser + " – " : string.Empty) + station.Name;
        var neu = Fliessmeldungen.Pruefen(ort, k.Daten.A, k.Daten.M, verlauf, eingestellt, w.Gefahrenstufe, w.AbflussSchwellen, e.Meldeschwellen, u.Zustand, jetzt)
            .Where(u.Zustand.Annehmen)
            .ToList();
        u.Pruefung(jetzt);
        if (neu.Count == 0)
        {
            return u;
        }

        var kraefte = await einsaetze.EinsatzkraefteAsync(akteur, einsatzId, ct);
        var konten = kraefte.IstErfolg ? kraefte.Wert.Where(x => e.FliessAlle || x.Leitung).Select(x => x.KontoId).ToList() : [];
        foreach (var m in neu)
        {
            await einsaetze.LoggenAsync(einsatzId, null, "fliess_meldung", new Dictionary<string, string>
            {
                ["art"] = m.Art,
                ["text"] = m.Text,
                ["distanz"] = Math.Round(distanz / 1000, 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["empfaenger"] = e.FliessAlle ? "alle" : "leitung",
            }, ct);
            if (konten.Count > 0)
            {
                await einsaetze.MeldenAsync(konten, einsatzId, "fliess_meldung", "Hoch", m.Titel, m.Text, ct);
            }
        }

        return u;
    }

    private static FliessvorhersageDto Leer(string zustand, Umwelteinstellungen e) =>
        new(zustand, null, null, null, null, null, null, null, null, null, null, null, null, [], [], null, null, null, null, e.HorizontH);

    private static DriftspanneDto? Dto(Driftspanne? d) => d is null ? null : new DriftspanneDto(d.Tief, d.Hoch, d.Mitte);

    private static KennlinieDto Dto(Kennlinie k, Messdaten daten, Umwelteinstellungen e)
    {
        var w = daten.WerteVon(k.StationId);
        var d = k.Daten;
        return new KennlinieDto(
            k.StationId,
            k.Name,
            k.Gewaesser,
            d.Quelle,
            d.A,
            d.M,
            d.R2,
            d.Anzahl,
            d.AbflussTief,
            d.AbflussHoch,
            [.. d.Kennwerte.Select(x => new KennpunktDto(x.Abfluss, x.Pegel, x.Flaeche, x.Geschwindigkeit))],
            d.Anpassung,
            [.. d.Profile.Select(p => new QuerprofilDto(p.Gewiss, p.Abstand, p.Datum, p.Abschnitt, p.Punkte))],
            d.Meldung,
            d.Sohlenbreite,
            d.Gefaelle,
            k.Manuell,
            k.Aktualisiert,
            w.Abfluss,
            w.Abfluss is { } q ? k.Geschwindigkeit(q) is { } v ? Math.Round(v, 2) : null : null,
            w.Abfluss is { } q2 ? Dto(Fliessrechnung.Drift(d.A, d.M, q2, e.Drift)) : null,
            w.AbflussSchwellen ?? []);
    }
}
