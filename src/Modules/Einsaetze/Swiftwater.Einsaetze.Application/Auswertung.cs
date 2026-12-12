using System.Globalization;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

/// <summary>Filter der Statistik (LO-02, LO-05, LO-06): Zeitraum der Alarmzeit, Typen, Art und ein einzelner Einsatz.</summary>
/// <param name="Von">Frühester Alarm (eingeschlossen).</param>
/// <param name="Bis">Spätester Alarm (eingeschlossen).</param>
/// <param name="Typen">Nur diese Einsatztypen; leer = alle.</param>
/// <param name="Art">alle, einsatz oder uebung.</param>
/// <param name="EinsatzId">Nur dieser Einsatz.</param>
public sealed record StatistikFilter(DateTimeOffset? Von, DateTimeOffset? Bis, IReadOnlyList<Guid>? Typen, string? Art, Guid? EinsatzId)
{
    public static readonly StatistikFilter Alle = new(null, null, null, null, null);

    public static IReadOnlyList<string> Arten { get; } = ["alle", "einsatz", "uebung"];

    public Result Pruefen() =>
        Art is not null && !Arten.Contains(Art)
            ? Fehler.Validierung("statistik.art_ungueltig", "Unbekannte Art.")
            : Von is { } v && Bis is { } b && v > b
                ? Fehler.Validierung("statistik.zeitraum_ungueltig", "Der Beginn liegt nach dem Ende.")
                : Result.Erfolg();

    public bool Passt(Einsatz e) =>
        (Typen is not { Count: > 0 } || Typen.Contains(e.EinsatztypId))
        && (EinsatzId is null || e.Id == EinsatzId)
        && Art switch
        {
            "einsatz" => !Statistik.IstUebung(e),
            "uebung" => Statistik.IstUebung(e),
            _ => true,
        };
}

/// <summary>Reine Berechnung der Kennzahlen (LO-02, LO-05, LO-06); ohne Datenbank, damit testbar.</summary>
public static class Statistik
{
    /// <summary>Sprünge darüber gelten als Messfehler und zählen nicht zum Weg (m/s, rund 200 km/h).</summary>
    public const double MaxGeschwindigkeit = 55;

    public static bool IstUebung(Einsatz e) => e.PlanungId is not null;

    /// <summary>Alarm bis erste Annahme; nur bei Einsätzen, nicht bei Übungen, und nie negativ.</summary>
    public static double? Reaktion(Einsatz e, Teilnahme t)
    {
        if (IstUebung(e))
        {
            return null;
        }

        var s = ((t.ErstAngenommen ?? t.Angenommen) - e.Alarmzeit).TotalSeconds;
        return s >= 0 ? s : null;
    }

    /// <summary>Weg in Metern je (Einsatz, Konto) aus den Spurpunkten von Personen, ohne unplausible Sprünge.</summary>
    public static IReadOnlyDictionary<(Guid Einsatz, Guid Konto), double> Wege(IEnumerable<Spurpunkt> punkte)
    {
        var wege = new Dictionary<(Guid, Guid), double>();
        foreach (var g in punkte.Where(p => p.Art == Spurart.Person).GroupBy(p => (p.EinsatzId, p.Bezug)))
        {
            if (!Guid.TryParse(g.Key.Bezug, out var konto))
            {
                continue;
            }

            double summe = 0;
            Spurpunkt? vorher = null;
            foreach (var p in g.OrderBy(p => p.Zeit))
            {
                if (vorher is not null)
                {
                    var m = Geo.Distanz(vorher.Breite, vorher.Laenge, p.Breite, p.Laenge);
                    var s = (p.Zeit - vorher.Zeit).TotalSeconds;
                    if (m / Math.Max(s, 1) <= MaxGeschwindigkeit)
                    {
                        summe += m;
                    }
                }

                vorher = p;
            }

            wege[(g.Key.EinsatzId, konto)] = Math.Round(summe);
        }

        return wege;
    }

    public static EinsatzstatistikDto Einsaetze(
        IReadOnlyList<Einsatz> einsaetze,
        IReadOnlyList<Teilnahme> teilnahmen,
        IReadOnlyDictionary<Guid, int> rettlinge)
    {
        var jeEinsatz = teilnahmen.ToLookup(t => t.EinsatzId);
        var liste = einsaetze.OrderByDescending(e => e.Alarmzeit).Select(e =>
        {
            var reaktionen = jeEinsatz[e.Id].Select(t => Reaktion(e, t)).OfType<double>().ToList();
            return new StatistikEinsatzDto(
                e.Id,
                e.EinsatztypId,
                e.Typname,
                e.Typfarbe,
                e.Meldung,
                e.Alarmzeit,
                e.Beendet ?? e.Alarmzeit,
                IstUebung(e),
                jeEinsatz[e.Id].Select(t => t.KontoId).Distinct().Count(),
                reaktionen.Count > 0 ? Math.Round(reaktionen.Average()) : null,
                rettlinge.GetValueOrDefault(e.Id),
                e.Aufgezeichnet);
        }).ToList();

        var typen = liste.GroupBy(e => e.EinsatztypId).Select(g =>
        {
            var dauer = g.Select(e => Math.Max(0, (e.Beendet - e.Alarmzeit).TotalSeconds)).ToList();
            var reaktionen = g.SelectMany(e => jeEinsatz[e.Id].Select(t => Reaktion(einsaetze.First(x => x.Id == e.Id), t))).OfType<double>().ToList();
            var neuster = g.First();
            return new TypKennzahlenDto(
                g.Key,
                neuster.Typname,
                neuster.Typfarbe,
                g.Count(),
                g.Count(e => e.Uebung),
                dauer.Sum(),
                Math.Round(dauer.Average()),
                Math.Round(g.Average(e => (double)e.Teilnehmende), 1),
                reaktionen.Count > 0 ? Math.Round(reaktionen.Average()) : null,
                g.Sum(e => e.Rettlinge));
        }).OrderByDescending(t => t.Anzahl).ThenBy(t => t.Typname, StringComparer.CurrentCultureIgnoreCase).ToList();

        return new EinsatzstatistikDto(typen, liste);
    }

    public static PersonenstatistikDto Personen(
        IReadOnlyList<Einsatz> einsaetze,
        IReadOnlyList<Teilnahme> teilnahmen,
        IReadOnlyDictionary<(Guid Einsatz, Guid Konto), double> wege,
        IReadOnlyDictionary<(Guid Einsatz, Guid Konto), double> wasser,
        Func<Guid, string> name,
        Func<Guid, string> option,
        DateTimeOffset jetzt)
    {
        var nachId = einsaetze.ToDictionary(e => e.Id);
        var gueltig = teilnahmen.Where(t => nachId.ContainsKey(t.EinsatzId)).ToList();
        var personen = gueltig.GroupBy(t => t.KontoId).Select(g =>
        {
            var reaktionen = g.Select(t => Reaktion(nachId[t.EinsatzId], t)).OfType<double>().ToList();
            var eintreffen = g.Select(t => t.Eintreffzeit?.TotalSeconds).OfType<double>().ToList();
            return new PersonKennzahlenDto(
                g.Key,
                name(g.Key),
                g.Count(t => !IstUebung(nachId[t.EinsatzId])),
                g.Count(t => IstUebung(nachId[t.EinsatzId])),
                Math.Round(g.Sum(t => t.Einsatzzeit(nachId[t.EinsatzId].Beendet ?? jetzt).TotalSeconds)),
                reaktionen.Count > 0 ? Math.Round(reaktionen.Average()) : null,
                g.Sum(t => wege.GetValueOrDefault((t.EinsatzId, t.KontoId))),
                [.. g.GroupBy(t => option(t.EinrueckoptionId)).Select(o => new AnzahlDto(o.Key, o.Count()))
                    .OrderByDescending(o => o.Anzahl).ThenBy(o => o.Name, StringComparer.CurrentCultureIgnoreCase)],
                g.Count(t => t.SuchgebietErreicht is not null),
                g.Sum(t => t.Fahrten),
                Math.Round(g.Sum(t => t.FahrtMeter)),
                eintreffen.Count > 0 ? Math.Round(eintreffen.Average()) : null,
                Math.Round(g.Sum(t => t.VorOrt(nachId[t.EinsatzId].Beendet ?? jetzt).TotalSeconds)),
                g.Sum(t => wasser.GetValueOrDefault((t.EinsatzId, t.KontoId))));
        }).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        return new PersonenstatistikDto(personen, Monate(gueltig.Select(t => nachId[t.EinsatzId])));
    }

    /// <summary>Teilnahmen je Monat (Ortszeit der Schweiz), lückenlos vom ersten bis zum letzten Monat.</summary>
    public static IReadOnlyList<MonatDto> Monate(IEnumerable<Einsatz> einsaetze)
    {
        var zone = Zeitzone.Schweiz;
        var zaehler = einsaetze
            .Select(e => (Monat: Monat(TimeZoneInfo.ConvertTime(e.Alarmzeit, zone)), Uebung: IstUebung(e)))
            .GroupBy(x => x.Monat)
            .ToDictionary(g => g.Key, g => (Einsaetze: g.Count(x => !x.Uebung), Uebungen: g.Count(x => x.Uebung)));
        if (zaehler.Count == 0)
        {
            return [];
        }

        var monate = new List<MonatDto>();
        var erster = zaehler.Keys.Min();
        var letzter = zaehler.Keys.Max();
        for (var m = erster; m <= letzter; m = m.AddMonths(1))
        {
            var z = zaehler.GetValueOrDefault(m);
            monate.Add(new MonatDto(m.ToString("yyyy-MM", CultureInfo.InvariantCulture), z.Einsaetze, z.Uebungen));
        }

        return monate;
    }

    private static DateOnly Monat(DateTimeOffset zeit) => new(zeit.Year, zeit.Month, 1);
}

/// <summary>Schweizer Zeitzone für Monatsgrenzen; fällt auf UTC zurück, wenn das System sie nicht kennt.</summary>
internal static class Zeitzone
{
    public static readonly TimeZoneInfo Schweiz = Laden();

    private static TimeZoneInfo Laden()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Zurich");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}

/// <summary>Grosskreisdistanz in Metern.</summary>
internal static class Geo
{
    private const double Erdradius = 6_371_008.8;

    public static double Distanz(double b1, double l1, double b2, double l2)
    {
        static double Rad(double g) => g * Math.PI / 180;
        var db = Rad(b2 - b1);
        var dl = Rad(l2 - l1);
        var a = (Math.Sin(db / 2) * Math.Sin(db / 2)) + (Math.Cos(Rad(b1)) * Math.Cos(Rad(b2)) * Math.Sin(dl / 2) * Math.Sin(dl / 2));
        return 2 * Erdradius * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }
}

/// <summary>
/// Anonyme Ansicht unter «Meine Einsätze» (LO-04): Andere Personen heissen «Einsatzkraft n», Rettlinge «Rettling n»;
/// die eigene Person bleibt erkennbar. Namen in Texten und Logdaten werden ersetzt, Konto-Kennungen anderer entfernt.
/// </summary>
public sealed class Pseudonyme
{
    private readonly Guid _ich;
    private readonly Dictionary<Guid, string> _personen = [];
    private readonly List<(string Name, string Ersatz)> _ersetzen = [];
    private int _nummer;

    /// <param name="ich">Die eigene Person; <see cref="Guid.Empty"/> für die Verwaltung (Stufe «Anzeige»).</param>
    /// <param name="reihenfolge">Teilnehmende nach erstem Eintritt; die Nummern stimmen mit den Pseudonymen der Anonymisierung überein.</param>
    /// <param name="namen">Namen der Mitglieder und Bezeichnungen der Pseudonyme.</param>
    /// <param name="rettlinge">Rettlinge.</param>
    /// <param name="fest">Feste Bezeichnungen (Pseudonyme bereits anonymisierter Einsätze).</param>
    public Pseudonyme(
        Guid ich,
        IEnumerable<Guid> reihenfolge,
        IReadOnlyDictionary<Guid, string> namen,
        IEnumerable<(int Nummer, string? Name)> rettlinge,
        IEnumerable<KeyValuePair<Guid, string>>? fest = null)
    {
        _ich = ich;
        foreach (var (id, bezeichnung) in fest ?? [])
        {
            _personen[id] = bezeichnung;
        }

        foreach (var id in reihenfolge.Distinct())
        {
            _nummer++;
            if (id != ich)
            {
                _personen.TryAdd(id, $"Einsatzkraft {_nummer}");
            }
        }

        foreach (var (id, name) in namen)
        {
            if (id != ich && !string.IsNullOrWhiteSpace(name))
            {
                _ersetzen.Add((name, Person(id)));
            }
        }

        foreach (var (nummer, name) in rettlinge)
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                _ersetzen.Add((name, $"Rettling {nummer}"));
            }
        }

        // Längere Namen zuerst, damit «Anna Muster» vor «Anna» ersetzt wird
        _ersetzen.Sort((a, b) => b.Name.Length.CompareTo(a.Name.Length));
    }

    public string Person(Guid id)
    {
        if (!_personen.TryGetValue(id, out var p))
        {
            p = $"Einsatzkraft {++_nummer}";
            _personen[id] = p;
        }

        return p;
    }

    /// <summary>Bisher vergebene Bezeichnungen je Konto (Einsatzarchiv, LO-22).</summary>
    public IReadOnlyDictionary<Guid, string> Personen => _personen;

    /// <summary>Ersetzungen in Texten, längere Namen zuerst (Einsatzarchiv, LO-22).</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Ersetzungen => [.. _ersetzen.Select(x => KeyValuePair.Create(x.Name, x.Ersatz))];

    /// <summary>Kennung für die Anzeige: die eigene bleibt, andere werden leer.</summary>
    public Guid Konto(Guid id) => id == _ich ? id : Guid.Empty;

    /// <summary>Pseudonyme eines Einsatzes mit den Namen der Organisation, für die eigene Person oder die Verwaltung.</summary>
    internal static async Task<Pseudonyme> FuerAsync(EinsatzDienst dienst, Guid ich, Guid einsatzId, CancellationToken ct)
    {
        var teilnahmen = await dienst.Speicher.TeilnahmenAsync([einsatzId], ct);
        var namen = await dienst.NamenAsync(einsatzId, teilnahmen, ct);
        var rettlinge = await dienst.Speicher.RettlingeAsync(einsatzId, ct);
        return new Pseudonyme(
            ich,
            Anonymisierungskontext.Reihenfolge(teilnahmen),
            namen,
            rettlinge.Select(r => (r.Nummer, r.Name)),
            Anonymisierungskontext.Bezeichnungen(einsatzId, teilnahmen));
    }

    public string Text(string text)
    {
        foreach (var (name, ersatz) in _ersetzen)
        {
            if (name.Length >= 2)
            {
                text = text.Replace(name, ersatz, StringComparison.CurrentCultureIgnoreCase);
            }
        }

        return text;
    }

    public EinsatzlogDto Log(EinsatzlogDto l) => l with
    {
        KontoId = l.KontoId is { } k ? Konto(k) : null,
        Person = l.KontoId is { } id && id != _ich ? Person(id) : l.Person,
        Daten = l.Daten.ToDictionary(d => d.Key, d => Text(d.Value)),
    };

    public ReplayDto Replay(ReplayDto r) => r with
    {
        Einsatz = r.Einsatz with
        {
            GestartetVon = Konto(r.Einsatz.GestartetVon),
            GestartetVonName = r.Einsatz.GestartetVon == _ich ? r.Einsatz.GestartetVonName : Person(r.Einsatz.GestartetVon),
            Gruppen = [],
            Personen = [],
        },
        Spuren = [.. r.Spuren.Select(s => s.Art switch
        {
            Spurart.Person when Guid.TryParse(s.Bezug, out var id) && id != _ich => s with { Bezug = Person(id), Name = Person(id) },
            Spurart.Rettling => s with { Name = Text(s.Name) },
            _ => s,
        })],
        Rettlinge = [.. r.Rettlinge.Select(x => x with { Name = $"Rettling {x.Nummer}", Beschreibung = null })],
        Nachrichten = [.. r.Nachrichten.Select(n => n with
        {
            KontoId = Konto(n.KontoId),
            Name = n.KontoId == _ich ? n.Name : Person(n.KontoId),
            Text = Text(n.Text),
            Empfaenger = [],
        })],
        Markierungen = [.. r.Markierungen.Select(m => m with { Name = Text(m.Name) })],
        Log = [.. r.Log.Select(Log)],
    };
}

// ---------- Einsatzstatistik und Statistik pro Person (LO-02, LO-05) ----------

/// <summary>Einsatzstatistik (LO-02); Recht «Alle Einsätze auswerten».</summary>
public sealed record EinsatzstatistikAbfrage(StatistikFilter Filter);

public sealed class EinsatzstatistikAbfrageHandler(EinsatzDienst dienst) : IHandler<EinsatzstatistikAbfrage, EinsatzstatistikDto>
{
    public async Task<Result<EinsatzstatistikDto>> Handle(EinsatzstatistikAbfrage anfrage, CancellationToken ct)
    {
        var pruefung = anfrage.Filter.Pruefen();
        if (!pruefung.IstErfolg)
        {
            return pruefung.Fehler;
        }

        var einsaetze = (await dienst.Speicher.BeendeteAsync(anfrage.Filter.Von, anfrage.Filter.Bis, ct)).Where(anfrage.Filter.Passt).ToList();
        var ids = einsaetze.Select(e => e.Id).ToList();
        var teilnahmen = await dienst.Speicher.TeilnahmenAsync(ids, ct);
        var rettlinge = await dienst.Speicher.RettlingeZahlAsync(ids, ct);
        var dto = Statistik.Einsaetze(einsaetze, teilnahmen, rettlinge);
        var reviews = (await dienst.Speicher.ReviewsAsync(ids, ct)).ToDictionary(r => r.EinsatzId);
        var gesichert = await dienst.Speicher.ReviewGesichertAsync(ids, ct);
        var jeId = einsaetze.ToDictionary(e => e.Id);
        return dto with
        {
            Einsaetze = [.. dto.Einsaetze.Select(x => x with { Review = Reviewzustand.Von(jeId[x.Id], reviews.GetValueOrDefault(x.Id), gesichert.Contains(x.Id)) })],
        };
    }
}

/// <summary>Statistik pro Person (LO-05); Recht «Alle Einsätze auswerten».</summary>
public sealed record PersonenstatistikAbfrage(StatistikFilter Filter);

public sealed class PersonenstatistikAbfrageHandler(EinsatzDienst dienst, IEnumerable<IWasserzeitsummen> wasserzeiten) : IHandler<PersonenstatistikAbfrage, PersonenstatistikDto>
{
    public async Task<Result<PersonenstatistikDto>> Handle(PersonenstatistikAbfrage anfrage, CancellationToken ct)
    {
        var pruefung = anfrage.Filter.Pruefen();
        if (!pruefung.IstErfolg)
        {
            return pruefung.Fehler;
        }

        var einsaetze = (await dienst.Speicher.BeendeteAsync(anfrage.Filter.Von, anfrage.Filter.Bis, ct)).Where(anfrage.Filter.Passt).ToList();
        var ids = einsaetze.Select(e => e.Id).ToList();
        // LO-07: Teilnahmen, die vom Konto gelöst sind, zählen nicht mehr für eine Person
        var geloest = einsaetze.Where(e => e.IstAnonymisiert(Anonymisierungsstufen.Teilnahmen)).Select(e => e.Id).ToHashSet();
        var teilnahmen = (await dienst.Speicher.TeilnahmenAsync(ids, ct)).Where(t => !geloest.Contains(t.EinsatzId)).ToList();
        var wege = Statistik.Wege(await dienst.Speicher.PersonenspurenAsync(ids, null, ct));
        var wasser = await Auswertungshilfe.WasserAsync(wasserzeiten, ids, null, ct);
        var namen = await dienst.AlleNamenAsync(ct);
        var optionen = Auswertungshilfe.Optionen(await dienst.KonfigurationAsync(ct));
        return Statistik.Personen(einsaetze, teilnahmen, wege, wasser, id => namen.GetValueOrDefault(id, "?"), optionen, dienst.Jetzt);
    }
}

internal static class Auswertungshilfe
{
    /// <summary>Wasserzeiten aus dem Modul Sicherheit (WZT-08); ohne Modul leer.</summary>
    public static async Task<IReadOnlyDictionary<(Guid Einsatz, Guid Konto), double>> WasserAsync(
        IEnumerable<IWasserzeitsummen> quellen, IReadOnlyCollection<Guid> ids, Guid? kontoId, CancellationToken ct)
    {
        var r = new Dictionary<(Guid Einsatz, Guid Konto), double>();
        foreach (var q in quellen)
        {
            foreach (var (k, v) in await q.SekundenAsync(ids, kontoId, ct))
            {
                r[k] = r.GetValueOrDefault(k) + v;
            }
        }

        return r;
    }

    public static Func<Guid, string> Optionen(EinsatzkonfigurationDto konfig)
    {
        var namen = konfig.Einrueckoptionen.ToDictionary(o => o.Id, o => o.Name);
        return id => namen.GetValueOrDefault(id, "?");
    }

    public static EinsichtDto AlsDto(Einsichtseinstellung e) => new(e.Art, e.Knoepfe);

    public static async Task<Einsichtseinstellung> EinsichtAsync(EinsatzDienst dienst, CancellationToken ct) =>
        await dienst.Speicher.EinsichtAsync(ct) ?? Einsichtseinstellung.Standard();
}

// ---------- Meine Einsätze (LO-04, LO-06, LO-12) ----------

/// <summary>Eigene Statistik (LO-06); jedes Mitglied, unabhängig von der Einsicht.</summary>
public sealed record MeineStatistikAbfrage(Guid Akteur, StatistikFilter Filter);

public sealed class MeineStatistikAbfrageHandler(EinsatzDienst dienst, IEnumerable<IWasserzeitsummen> wasserzeiten) : IHandler<MeineStatistikAbfrage, PersonenstatistikDto>
{
    public async Task<Result<PersonenstatistikDto>> Handle(MeineStatistikAbfrage anfrage, CancellationToken ct)
    {
        var pruefung = anfrage.Filter.Pruefen();
        if (!pruefung.IstErfolg)
        {
            return pruefung.Fehler;
        }

        var teilnahmen = await dienst.Speicher.TeilnahmenVonAsync(anfrage.Akteur, ct);
        var einsaetze = (await dienst.Speicher.BeendeteAsync(anfrage.Filter.Von, anfrage.Filter.Bis, ct))
            .Where(e => anfrage.Filter.Passt(e) && teilnahmen.Any(t => t.EinsatzId == e.Id)).ToList();
        var ids = einsaetze.Select(e => e.Id).ToList();
        var wege = Statistik.Wege(await dienst.Speicher.PersonenspurenAsync(ids, anfrage.Akteur, ct));
        var wasser = await Auswertungshilfe.WasserAsync(wasserzeiten, ids, anfrage.Akteur, ct);
        var name = await dienst.NameAsync(anfrage.Akteur, ct);
        var optionen = Auswertungshilfe.Optionen(await dienst.KonfigurationAsync(ct));
        return Statistik.Personen(einsaetze, teilnahmen, wege, wasser, _ => name, optionen, dienst.Jetzt);
    }
}

/// <summary>Eigene beendete Einsätze mit der Einstellung der Organisation (LO-04, LO-12).</summary>
public sealed record MeineEinsaetzeAbfrage(Guid Akteur);

public sealed class MeineEinsaetzeAbfrageHandler(EinsatzDienst dienst) : IHandler<MeineEinsaetzeAbfrage, MeineEinsaetzeDto>
{
    public async Task<Result<MeineEinsaetzeDto>> Handle(MeineEinsaetzeAbfrage anfrage, CancellationToken ct)
    {
        var einsicht = await Auswertungshilfe.EinsichtAsync(dienst, ct);
        if (einsicht.Art == Einsichtsart.Aus)
        {
            return new MeineEinsaetzeDto(Auswertungshilfe.AlsDto(einsicht), []);
        }

        var teilnahmen = (await dienst.Speicher.TeilnahmenVonAsync(anfrage.Akteur, ct)).ToDictionary(t => t.EinsatzId);
        var optionen = Auswertungshilfe.Optionen(await dienst.KonfigurationAsync(ct));
        var eigene = (await dienst.Speicher.BeendeteAsync(null, null, ct)).Where(e => teilnahmen.ContainsKey(e.Id)).ToList();
        var ids = eigene.Select(e => e.Id).ToList();
        var freigegeben = (await dienst.Speicher.ReviewsAsync(ids, ct)).Where(r => r.Status == Reviewstatus.Freigegeben).Select(r => r.EinsatzId).ToHashSet();
        // LO-14: das gesicherte PDF nur mit dem eigenen Recht
        var gesichert = (await dienst.RechteAsync(anfrage.Akteur, ct)).Hat(Rechte.ReviewsGesichertAbrufen)
            ? await dienst.Speicher.ReviewGesichertAsync(ids, ct)
            : new HashSet<Guid>();
        var liste = eigene
            .Select(e =>
            {
                var t = teilnahmen[e.Id];
                return new MeinEinsatzDto(
                    e.Id,
                    e.Typname,
                    e.Typfarbe,
                    e.Meldung,
                    e.Alarmzeit,
                    e.Beendet ?? e.Alarmzeit,
                    Statistik.IstUebung(e),
                    optionen(t.EinrueckoptionId),
                    Math.Round(t.Einsatzzeit(e.Beendet ?? dienst.Jetzt).TotalSeconds),
                    e.Aufgezeichnet,
                    freigegeben.Contains(e.Id),
                    gesichert.Contains(e.Id));
            }).ToList();
        return new MeineEinsaetzeDto(Auswertungshilfe.AlsDto(einsicht), liste);
    }
}

/// <summary>Prüft Teilnahme, Ende und Knopf für «Meine Einsätze»; liefert Einsatz und Pseudonyme (null = vollständig).</summary>
internal static class MeinZugriff
{
    public static readonly Fehler KeineEinsicht = Fehler.Verboten("einsicht.aus", "Diese Ansicht ist in der Organisation ausgeschaltet.");

    public static async Task<Result<(Einsatz Einsatz, Pseudonyme? Anonym)>> PruefenAsync(EinsatzDienst dienst, Guid akteur, Guid einsatzId, string knopf, CancellationToken ct)
    {
        var einsicht = await Auswertungshilfe.EinsichtAsync(dienst, ct);
        if (!einsicht.Zeigt(knopf))
        {
            return KeineEinsicht;
        }

        var teilnahmen = await dienst.Speicher.TeilnahmenAsync([einsatzId], ct);
        if (await dienst.Speicher.EinsatzAsync(einsatzId, ct) is not { Laeuft: false } e || teilnahmen.All(t => t.KontoId != akteur))
        {
            return EinsatzDienst.NichtGefunden;
        }

        // LO-16: Nach jeder Stufe ausser «Aufzeichnung» ist der Einsatz für Einsatzkräfte anonym
        if (einsicht.Art == Einsichtsart.Vollstaendig && !e.FuerEinsatzkraefteAnonym)
        {
            return (e, null);
        }

        return (e, await Pseudonyme.FuerAsync(dienst, akteur, einsatzId, ct));
    }
}

/// <summary>Einsatzlog eines eigenen beendeten Einsatzes (LO-04).</summary>
public sealed record MeinLogAbfrage(Guid Akteur, Guid EinsatzId);

public sealed class MeinLogAbfrageHandler(EinsatzDienst dienst) : IHandler<MeinLogAbfrage, IReadOnlyList<EinsatzlogDto>>
{
    public async Task<Result<IReadOnlyList<EinsatzlogDto>>> Handle(MeinLogAbfrage anfrage, CancellationToken ct)
    {
        var zugriff = await MeinZugriff.PruefenAsync(dienst, anfrage.Akteur, anfrage.EinsatzId, Einsichtsknopf.Log, ct);
        if (!zugriff.IstErfolg)
        {
            return zugriff.Fehler;
        }

        var namen = await dienst.NamenAsync(anfrage.EinsatzId, await dienst.Speicher.TeilnahmenAsync([anfrage.EinsatzId], ct), ct);
        var log = await dienst.LogMitNachrichtenAsync(anfrage.EinsatzId, namen, "?", ct);
        return zugriff.Wert.Anonym is { } p ? log.Select(p.Log).ToList() : log;
    }
}

/// <summary>Replay eines eigenen beendeten Einsatzes (LO-04).</summary>
public sealed record MeinReplayAbfrage(Guid Akteur, Guid EinsatzId);

public sealed class MeinReplayAbfrageHandler(EinsatzDienst dienst, ILageverlauf lage) : IHandler<MeinReplayAbfrage, ReplayDto>
{
    public async Task<Result<ReplayDto>> Handle(MeinReplayAbfrage anfrage, CancellationToken ct)
    {
        var zugriff = await MeinZugriff.PruefenAsync(dienst, anfrage.Akteur, anfrage.EinsatzId, Einsichtsknopf.Replay, ct);
        if (!zugriff.IstErfolg)
        {
            return zugriff.Fehler;
        }

        var (e, anonym) = zugriff.Wert;
        if (!e.Aufgezeichnet)
        {
            return Fehler.NichtGefunden("einsatz.keine_aufzeichnung", "Zu diesem Einsatz gibt es keine Aufzeichnung.");
        }

        var replay = await Replaybau.ErstellenAsync(dienst, lage, e, ct);
        return anonym is null ? replay : anonym.Replay(replay);
    }
}

// ---------- Einstellung «Meine Einsätze» (LO-04, LO-12) ----------

/// <summary>Einstellung lesen; Recht «Einsicht einstellen».</summary>
public sealed record EinsichtAbfrage;

public sealed class EinsichtAbfrageHandler(EinsatzDienst dienst) : IHandler<EinsichtAbfrage, EinsichtDto>
{
    public async Task<Result<EinsichtDto>> Handle(EinsichtAbfrage anfrage, CancellationToken ct) =>
        Auswertungshilfe.AlsDto(await Auswertungshilfe.EinsichtAsync(dienst, ct));
}

/// <summary>Einstellung speichern; Recht «Einsicht einstellen».</summary>
public sealed record EinsichtSpeichernBefehl(Guid Akteur, EinsichtDto Daten);

public sealed class EinsichtSpeichernHandler(EinsatzDienst dienst) : IHandler<EinsichtSpeichernBefehl, EinsichtDto>
{
    public async Task<Result<EinsichtDto>> Handle(EinsichtSpeichernBefehl anfrage, CancellationToken ct)
    {
        var einstellung = await dienst.Speicher.EinsichtAsync(ct);
        var neu = einstellung is null;
        einstellung ??= Einsichtseinstellung.Standard();
        var ergebnis = einstellung.Setzen(anfrage.Daten.Art, anfrage.Daten.Knoepfe);
        if (!ergebnis.IstErfolg)
        {
            return ergebnis.Fehler;
        }

        if (neu)
        {
            dienst.Speicher.Hinzufuegen(einstellung);
        }

        await dienst.Speicher.SpeichernAsync(ct);
        return Auswertungshilfe.AlsDto(einstellung);
    }
}
