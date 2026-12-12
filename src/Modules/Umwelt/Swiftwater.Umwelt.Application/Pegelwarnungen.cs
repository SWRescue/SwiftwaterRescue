using System.Globalization;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Umwelt.Contracts;
using Swiftwater.Umwelt.Domain;

namespace Swiftwater.Umwelt.Application;

/// <summary>
/// Warnung bei steigendem Pegel oder Abfluss im Einsatz (PA-18 bis PA-20). Geprüft wird beim Abruf der Messstationen
/// eines laufenden Einsatzes, höchstens alle 5 Minuten; überwacht werden die Stationen zu Beginn und bis zu zwei
/// Stationen flussaufwärts. Bewusst ohne Empfehlung zur Fliessgeschwindigkeit.
/// </summary>
public sealed partial class Messstationen
{
    private async Task<PegelueberwachungDto?> UeberwachenAsync(
        Guid akteur,
        EinsatzZugriffDto einsatz,
        Umwelteinstellungen e,
        Messdaten daten,
        IReadOnlyList<(double Breite, double Laenge)> punkte,
        IReadOnlyList<Einsatzmessung> protokoll,
        CancellationToken ct)
    {
        var beginn = protokoll.Where(m => m.Phase == Einsatzmessung.Beginn).ToList();
        if (beginn.Count == 0)
        {
            return null; // überwacht wird erst, wenn die Werte zu Beginn festgehalten sind
        }

        var jetzt = zeit.GetUtcNow();
        var schwall = await SchwallbetriebeAsync(e, punkte, ct);
        var u = await speicher.PegelueberwachungAsync(einsatz.Id, ct);
        if (e.WarnungAn && einsatz.Laeuft && (u is null || u.Faellig(jetzt)))
        {
            if (u is null)
            {
                u = Pegelueberwachung.Neu(einsatz.Id);
                speicher.Hinzufuegen(u);
            }

            var z = u.Zustand;
            foreach (var m in beginn)
            {
                z.Aufnehmen(m.StationId, m.Name, false, new Messpunkt(m.Messzeit ?? m.Zeit, m.Abfluss, m.PegelMeereshoehe ?? m.Pegel, m.Gefahrenstufe));
            }

            foreach (var s in Pegelzustand.Flussaufwaerts(daten, [.. beginn.Select(m => m.StationId)], punkte, e.FlussaufwaertsKm))
            {
                z.Aufnehmen(s.Id, Einsatzmessung.Anzeigename(s), true, Messpunkt.Aus(daten.WerteVon(s.Id), jetzt));
            }

            var neu = z.Pruefen(daten.Werte, Warnschwellen.Aus(e), jetzt);
            var schwallLoggen = !z.SchwallGeloggt && schwall.Count > 0;
            z.SchwallGeloggt |= schwallLoggen;
            u.Pruefung(jetzt);
            await speicher.SpeichernAsync(ct);

            if (schwallLoggen)
            {
                await einsaetze.LoggenAsync(einsatz.Id, null, "pa_schwall", new Dictionary<string, string>
                {
                    ["standorte"] = SchwallText(schwall),
                }, ct);
            }

            if (neu.Count > 0)
            {
                await WarnenAsync(akteur, einsatz.Id, neu, schwall, ct);
            }
        }

        return new PegelueberwachungDto(
            e.WarnungAn,
            [.. (u?.Zustand.Warnungen ?? []).OrderByDescending(w => w.Zeit).Select(w =>
                new PegelwarnungDto(w.StationId, w.Name, w.Art, w.Von, w.Bis, w.Seit, w.Flussaufwaerts, w.Zeit))],
            [.. (u?.Zustand.Stationen ?? []).Select(s => new UeberwachteStationDto(s.Id, s.Name, s.Flussaufwaerts))],
            schwall,
            u?.Geprueft);
    }

    private async Task WarnenAsync(Guid akteur, Guid einsatzId, IReadOnlyList<Pegelwarnung> neu, IReadOnlyList<SchwallbetriebDto> schwall, CancellationToken ct)
    {
        var kraefte = await einsaetze.EinsatzkraefteAsync(akteur, einsatzId, ct);
        var konten = kraefte.IstErfolg ? kraefte.Wert.Select(k => k.KontoId).ToList() : [];
        foreach (var w in neu)
        {
            var c = CultureInfo.InvariantCulture;
            await einsaetze.LoggenAsync(einsatzId, null, "pa_warnung", new Dictionary<string, string>
            {
                ["station"] = w.Name,
                ["art"] = w.Art,
                ["von"] = LogWert(w.Art, w.Von),
                ["bis"] = LogWert(w.Art, w.Bis),
                ["minuten"] = Math.Max(0, (int)Math.Round((w.Zeit - w.Seit).TotalMinutes)).ToString(c),
                ["flussaufwaerts"] = w.Flussaufwaerts ? "1" : "0",
                ["schwall"] = SchwallText(schwall),
            }, ct);
            if (konten.Count > 0)
            {
                await einsaetze.MeldenAsync(konten, einsatzId, "pa_warnung", "Hoch", Titel(w), Text(w, schwall), ct);
            }
        }
    }

    internal static string Titel(Pegelwarnung w) => w.Art switch
    {
        "gefahrenstufe" => "Höhere Gefahrenstufe",
        "pegel" => "Pegel steigt",
        _ => "Abfluss steigt",
    };

    /// <summary>Text der Meldung mit Station, Werten, Zeitraum und Quelle (PA-18), Deutsch wie die anderen Systemmeldungen.</summary>
    internal static string Text(Pegelwarnung w, IReadOnlyList<SchwallbetriebDto> schwall)
    {
        var minuten = Math.Max(0, (int)Math.Round((w.Zeit - w.Seit).TotalMinutes));
        var ort = w.Flussaufwaerts ? $"{w.Name} (flussaufwärts)" : w.Name;
        var text = w.Art == "gefahrenstufe"
            ? $"{ort}: Gefahrenstufe {Wert(w.Art, w.Von)} → {Wert(w.Art, w.Bis)}"
            : $"{ort}: {Wert(w.Art, w.Von)} → {Wert(w.Art, w.Bis)} in {minuten} min";
        if (schwall.Count > 0)
        {
            text += $". Schwallbetrieb im Umkreis: {SchwallText(schwall)}";
        }

        return text + ". Quelle: BAFU.";
    }

    /// <summary>Wert fürs Einsatzlog, sprachneutral; die Gefahrenstufe wie bei den festgehaltenen Werten als «GS n».</summary>
    private static string LogWert(string art, double wert) => art == "gefahrenstufe" ? "GS " + Wert(art, wert) : Wert(art, wert);

    internal static string Wert(string art, double wert)
    {
        var c = CultureInfo.InvariantCulture;
        return art switch
        {
            "gefahrenstufe" => wert.ToString("0", c),
            "pegel" => wert.ToString("0.00", c) + " m",
            _ => wert.ToString(wert < 10 ? "0.00" : "0.0", c) + " m³/s",
        };
    }

    private static string SchwallText(IReadOnlyList<SchwallbetriebDto> schwall) =>
        string.Join(", ", schwall.Select(s => string.Create(CultureInfo.InvariantCulture, $"{s.Name} ({s.DistanzM / 1000:0.0} km)")));

    /// <summary>Schwallbetriebe im Umkreis um einen PLS (PA-20): Umkreis flussaufwärts, bei 0 der Umkreis der Stationen.</summary>
    private async Task<IReadOnlyList<SchwallbetriebDto>> SchwallbetriebeAsync(Umwelteinstellungen e, IReadOnlyList<(double Breite, double Laenge)> punkte, CancellationToken ct)
    {
        if (punkte.Count == 0)
        {
            return [];
        }

        var km = e.FlussaufwaertsKm > 0 ? e.FlussaufwaertsKm : e.UmkreisKm;
        return [.. (await orte.SchwallbetriebeAsync(ct))
            .Select(s => (Ort: s, Distanz: punkte.Min(p => Distanz.Meter(p.Breite, p.Laenge, s.Breite, s.Laenge))))
            .Where(x => x.Distanz <= km * 1000)
            .OrderBy(x => x.Distanz)
            .Select(x => new SchwallbetriebDto(x.Ort.Id, x.Ort.Name, Math.Round(x.Distanz), x.Ort.Breite, x.Ort.Laenge))];
    }
}
