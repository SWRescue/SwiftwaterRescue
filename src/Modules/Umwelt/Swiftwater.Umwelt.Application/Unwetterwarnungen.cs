using System.Collections.Concurrent;
using System.Globalization;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.SharedKernel;
using Swiftwater.Umwelt.Contracts;
using Swiftwater.Umwelt.Domain;

namespace Swiftwater.Umwelt.Application;

/// <summary>Warnungen für die Karte; mit Einsatz gilt die Funktion des Einsatztyps, ohne die Einstellung «Auch ohne Einsatz».</summary>
public sealed record UnwetterAbfrage(Guid Akteur, Guid? EinsatzId);

public sealed record EinsatzUnwetterAbfrage(Guid Akteur, Guid EinsatzId);

public sealed record UnwettereinstellungenAbfrage;

public sealed record UnwettereinstellungenAendernBefehl(UnwettereinstellungenDto Daten);

/// <summary>Stand der Quelle; mit <paramref name="Frisch"/> wird sofort abgerufen («Jetzt abrufen», «Testen»).</summary>
public sealed record UnwetterstandAbfrage(bool Frisch);

/// <summary>
/// Unwetterwarnungen von MeteoSchweiz über MeteoAlarm (UW-01 bis UW-08). Der Server ruft die Warnungen für alle Mandanten
/// gemeinsam ab (<see cref="IUnwetterQuelle"/>); im Einsatz meldet er neue oder höhere Warnungen ins Log und an die Teilnehmenden.
/// </summary>
public sealed class Unwetterwarnungen(
    IUmweltSpeicher speicher,
    IUnwetterQuelle quelle,
    IEinsatzZugriff einsaetze,
    IEinsatzorte orte,
    TimeProvider zeit) :
    IHandler<UnwetterAbfrage, UnwetterDto>,
    IHandler<EinsatzUnwetterAbfrage, EinsatzUnwetterDto>,
    IHandler<UnwettereinstellungenAbfrage, UnwettereinstellungenDto>,
    IHandler<UnwettereinstellungenAendernBefehl, Erledigt>,
    IHandler<UnwetterstandAbfrage, UnwetterstandDto>
{
    public const string Funktion = "meteo";

    /// <summary>Prüfung auf neue Warnungen höchstens so oft je Einsatz.</summary>
    private static readonly TimeSpan Pruefabstand = TimeSpan.FromMinutes(1);

    private static readonly ConcurrentDictionary<Guid, DateTimeOffset> LetztePruefung = new();

    private static readonly Fehler FunktionAus = Fehler.Verboten("funktion.aus", "Diese Funktion ist beim Einsatztyp ausgeschaltet.");

    private static readonly Fehler OhneEinsatzAus = Fehler.Verboten("unwetter.ohne_einsatz", "Unwetterwarnungen ohne Einsatz sind ausgeschaltet.");

    private static readonly IReadOnlyDictionary<int, string> Stufen = new Dictionary<int, string>
    {
        [2] = "mässige Gefahr",
        [3] = "erhebliche Gefahr",
        [4] = "grosse Gefahr",
        [5] = "sehr grosse Gefahr",
    };

    public async Task<Result<UnwetterDto>> Handle(UnwetterAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.UnwettereinstellungenAsync(ct);
        if (anfrage.EinsatzId is { } id)
        {
            var z = await einsaetze.LadenAsync(anfrage.Akteur, id, ct);
            if (!z.IstErfolg)
            {
                return z.Fehler!;
            }

            if (!z.Wert.FunktionAn(Funktion))
            {
                return FunktionAus;
            }
        }
        else if (!e.OhneEinsatz)
        {
            return OhneEinsatzAus;
        }

        var daten = await quelle.AktuellAsync(false, ct);
        var warnungen = daten.Gefiltert(e, zeit.GetUtcNow());
        var gebiete = warnungen.SelectMany(w => w.Gebiete).Distinct(StringComparer.Ordinal)
            .Where(daten.Gebiete.ContainsKey)
            .Select(k => daten.Gebiete[k])
            .Select(g => new WarngebietDto(g.Schluessel, g.Name, [.. g.Ringe.Select(r => (IReadOnlyList<double[]>)[.. r.Select(p => new[] { p.Breite, p.Laenge })])]));
        return new UnwetterDto([.. warnungen.Select(w => Dto(w, false, false))], [.. gebiete], e.Typen, daten.Abgerufen, daten.Erreichbar);
    }

    public async Task<Result<EinsatzUnwetterDto>> Handle(EinsatzUnwetterAbfrage anfrage, CancellationToken ct)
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

        var e = await speicher.UnwettereinstellungenAsync(ct);
        var daten = await quelle.AktuellAsync(false, ct);
        var jetzt = zeit.GetUtcNow();
        var pls = (await orte.PlsAsync(z.Wert.Id, ct)).Select(o => new Punkt(o.Breite, o.Laenge)).ToList();
        var kraefte = await einsaetze.EinsatzkraefteAsync(anfrage.Akteur, z.Wert.Id, ct);
        var standorte = kraefte.IstErfolg
            ? kraefte.Wert.Where(k => k.Breite is not null && k.Laenge is not null && k.StandortZeit is { } t && jetzt - t <= Unwetter.StandortAlter)
                .Select(k => new Punkt(k.Breite!.Value, k.Laenge!.Value)).ToList()
            : [];
        var betroffen = daten.Betroffen(daten.Gefiltert(e, jetzt), pls, standorte, e.UmkreisKm);

        if (z.Wert.Laeuft && betroffen.Count > 0 && Pruefen(z.Wert.Id, jetzt))
        {
            var konten = kraefte.IstErfolg ? kraefte.Wert.Select(k => k.KontoId).ToList() : [];
            await MeldenAsync(z.Wert.Id, e, betroffen, konten, jetzt, ct);
        }

        return new EinsatzUnwetterDto([.. betroffen.Select(x => Dto(x.Warnung, x.Pls, x.Kraefte))], daten.Abgerufen, daten.Erreichbar);
    }

    public async Task<Result<UnwettereinstellungenDto>> Handle(UnwettereinstellungenAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.UnwettereinstellungenAsync(ct);
        return new UnwettereinstellungenDto(e.Typen, e.Mindeststufe, e.OhneEinsatz, e.Melden, e.UmkreisKm);
    }

    public async Task<Result<Erledigt>> Handle(UnwettereinstellungenAendernBefehl befehl, CancellationToken ct)
    {
        var e = await speicher.UnwettereinstellungenAsync(ct);
        var d = befehl.Daten;
        var r = e.Aendern(d.Typen ?? [], d.Mindeststufe, d.OhneEinsatz, d.Melden, d.UmkreisKm);
        if (!r.IstErfolg)
        {
            return r.Fehler!;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    public async Task<Result<UnwetterstandDto>> Handle(UnwetterstandAbfrage anfrage, CancellationToken ct)
    {
        var e = await speicher.UnwettereinstellungenAsync(ct);
        var daten = await quelle.AktuellAsync(anfrage.Frisch, ct);
        var angezeigt = daten.Gefiltert(e, zeit.GetUtcNow());
        var (versucht, ms, fehler) = quelle.Versuch();
        return new UnwetterstandDto(daten.Warnungen.Count, angezeigt.Count, daten.Abgerufen, versucht, daten.Erreichbar, ms, fehler,
            anfrage.Frisch && angezeigt.Count > 0 ? Text(angezeigt[0]) : null);
    }

    /// <summary>Zeile fürs Log und den Push (Deutsch wie das Log): «Gewitter, Stufe 3 (erhebliche Gefahr), Gebiet Luzern».</summary>
    internal static string Text(Unwetterwarnung w)
    {
        var t = w.Texte.TryGetValue("de", out var de) ? de : w.Texte.Values.FirstOrDefault();
        var ereignis = t is { Ereignis.Length: > 0 } ? t.Ereignis : w.Typ;
        return string.Create(CultureInfo.InvariantCulture, $"{ereignis}, Stufe {w.Stufe} ({Stufen.GetValueOrDefault(w.Stufe, string.Empty)})")
            + (w.Gebiet.Length > 0 ? $", Gebiet {w.Gebiet}" : string.Empty);
    }

    internal static UnwetterwarnungDto Dto(Unwetterwarnung w, bool pls, bool kraefte) => new(
        w.Id, w.Typ, w.Stufe, w.Beginn, w.Ende, w.Gebiet, w.Gebiete,
        [.. w.Texte.Select(t => new UnwettertextDto(t.Key, t.Value.Ereignis, t.Value.Titel, t.Value.Beschreibung, t.Value.Anweisung))],
        pls, kraefte);

    /// <summary>Höchstens einmal je <see cref="Pruefabstand"/> und Einsatz prüfen (auch bei gleichzeitigen Abfragen).</summary>
    private static bool Pruefen(Guid einsatzId, DateTimeOffset jetzt)
    {
        while (true)
        {
            if (!LetztePruefung.TryGetValue(einsatzId, out var letzte))
            {
                if (LetztePruefung.TryAdd(einsatzId, jetzt))
                {
                    return true;
                }

                continue;
            }

            if (jetzt - letzte < Pruefabstand)
            {
                return false;
            }

            if (LetztePruefung.TryUpdate(einsatzId, jetzt, letzte))
            {
                return true;
            }
        }
    }

    /// <summary>Neue oder höhere Warnungen je Gefahrentyp und Gebiet: Log ohne Person, Meldung an die Teilnehmenden (UW-05).</summary>
    private async Task MeldenAsync(
        Guid einsatzId,
        Unwettereinstellungen e,
        IReadOnlyList<(Unwetterwarnung Warnung, bool Pls, bool Kraefte)> betroffen,
        IReadOnlyList<Guid> konten,
        DateTimeOffset jetzt,
        CancellationToken ct)
    {
        var bisher = (await speicher.UnwettermeldungenAsync(einsatzId, ct)).ToDictionary(m => m.Schluessel, StringComparer.Ordinal);
        var neu = new List<(Unwetterwarnung Warnung, int Vorher, bool Pls)>();
        foreach (var (w, pls, _) in betroffen)
        {
            var schluessel = Unwettermeldung.Kuerzen(w.Meldeschluessel);
            if (!bisher.TryGetValue(schluessel, out var m))
            {
                m = Unwettermeldung.Neu(einsatzId, w);
                speicher.Hinzufuegen(m);
                bisher[schluessel] = m;
                neu.Add((w, 0, pls));
                continue;
            }

            var abgelaufen = m.Abgelaufen(jetzt);
            var vorher = m.Stufe;
            m.Nachfuehren(w, abgelaufen);
            if (abgelaufen || w.Stufe > vorher)
            {
                neu.Add((w, abgelaufen ? 0 : vorher, pls));
            }
        }

        await speicher.SpeichernAsync(ct);
        foreach (var (w, vorher, pls) in neu)
        {
            var text = Text(w);
            await einsaetze.LoggenAsync(einsatzId, null, vorher > 0 ? "unwetter_erhoeht" : "unwetter", new Dictionary<string, string>
            {
                ["warnung"] = text,
                ["vorher"] = vorher.ToString(CultureInfo.InvariantCulture),
                ["kraefte"] = pls ? "0" : "1",
            }, ct);
            if (e.Melden)
            {
                await einsaetze.MeldenAsync(konten, einsatzId, "unwetter", "Normal",
                    vorher > 0 ? "Unwetterwarnung erhöht" : "Unwetterwarnung", text + ". Quelle: MeteoSchweiz.", ct);
            }
        }
    }
}
