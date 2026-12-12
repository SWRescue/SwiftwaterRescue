using Swiftwater.SharedKernel;

namespace Swiftwater.Umwelt.Domain;

/// <summary>Ein Messwert einer überwachten Station (PA-18).</summary>
/// <param name="Zeit">Messzeit.</param>
/// <param name="Abfluss">m³/s.</param>
/// <param name="Pegel">m (über Meer, sonst über dem Nullpunkt der Station).</param>
/// <param name="Gefahrenstufe">Gefahrenstufe des BAFU.</param>
public sealed record Messpunkt(DateTimeOffset Zeit, double? Abfluss, double? Pegel, int? Gefahrenstufe)
{
    public static Messpunkt Aus(Messwerte w, DateTimeOffset jetzt) =>
        new(w.Messzeit ?? jetzt, w.Abfluss, w.PegelMeereshoehe ?? w.Pegel, w.Gefahrenstufe);
}

/// <summary>Eine überwachte Station mit Wert zu Beginn und Messreihe (PA-18).</summary>
/// <param name="Id">Stationsnummer.</param>
/// <param name="Name">Gewässer und Ort.</param>
/// <param name="Flussaufwaerts">Station flussaufwärts statt einer der Stationen zu Beginn.</param>
/// <param name="Beginn">Wert bei Beginn der Überwachung.</param>
/// <param name="Reihe">Messreihe der letzten Stunden.</param>
public sealed record UeberwachteStation(string Id, string Name, bool Flussaufwaerts, Messpunkt Beginn, List<Messpunkt> Reihe);

/// <summary>Zuletzt gemeldeter Wert je Station und Art; eine Wiederholung braucht einen erneuten Anstieg um die Schwelle.</summary>
public sealed record GemeldeterWert(string StationId, string Art, double Wert, DateTimeOffset Zeit);

/// <summary>Eine ausgelöste Warnung (PA-18).</summary>
/// <param name="StationId">Station.</param>
/// <param name="Name">Gewässer und Ort.</param>
/// <param name="Art"><c>abfluss</c>, <c>pegel</c> oder <c>gefahrenstufe</c>.</param>
/// <param name="Von">Vergleichswert.</param>
/// <param name="Bis">Aktueller Wert.</param>
/// <param name="Seit">Zeit des Vergleichswerts.</param>
/// <param name="Flussaufwaerts">Station flussaufwärts.</param>
/// <param name="Zeit">Messzeit des aktuellen Werts.</param>
public sealed record Pegelwarnung(string StationId, string Name, string Art, double Von, double Bis, DateTimeOffset Seit, bool Flussaufwaerts, DateTimeOffset Zeit);

/// <summary>Schwellen der Warnung (PA-19).</summary>
public sealed record Warnschwellen(int AnstiegProzent, int AnstiegCm, int ZeitfensterMin, bool Gefahrenstufe)
{
    /// <summary>Kleinster Anstieg des Abflusses, der zählt (m³/s), damit kleine Bäche nicht dauernd warnen.</summary>
    public const double MindestAbfluss = 0.5;

    public static Warnschwellen Aus(Umwelteinstellungen e) => new(e.AnstiegProzent, e.AnstiegCm, e.ZeitfensterMin, e.GefahrenstufeWarnen);
}

/// <summary>Zustand der Überwachung eines Einsatzes, als JSON gespeichert.</summary>
public sealed class Pegelzustand
{
    /// <summary>Gemeldete Werte bleiben so lange massgebend.</summary>
    public static readonly TimeSpan Merken = TimeSpan.FromHours(3);

    /// <summary>Warnungen bleiben so lange in der Liste.</summary>
    public static readonly TimeSpan WarnungenBehalten = TimeSpan.FromHours(24);

    public List<UeberwachteStation> Stationen { get; set; } = [];

    public List<GemeldeterWert> Gemeldet { get; set; } = [];

    public List<Pegelwarnung> Warnungen { get; set; } = [];

    /// <summary>Die Schwallbetriebe im Umkreis stehen im Einsatzlog (PA-20).</summary>
    public bool SchwallGeloggt { get; set; }

    public bool Aufnehmen(string id, string name, bool flussaufwaerts, Messpunkt beginn)
    {
        if (Stationen.Any(s => s.Id == id))
        {
            return false;
        }

        Stationen.Add(new UeberwachteStation(id, name, flussaufwaerts, beginn, [beginn]));
        return true;
    }

    /// <summary>
    /// Aktuelle Werte in die Messreihen übernehmen und neue Warnungen bestimmen (PA-18): Anstieg des Abflusses, an Stationen
    /// ohne Abfluss des Pegels, gegenüber dem tiefsten Wert im Zeitfenster bzw. dem Wert zu Beginn, oder eine höhere Gefahrenstufe.
    /// </summary>
    public IReadOnlyList<Pegelwarnung> Pruefen(IReadOnlyDictionary<string, Messwerte> aktuell, Warnschwellen schwellen, DateTimeOffset jetzt)
    {
        Gemeldet.RemoveAll(g => g.Zeit < jetzt - Merken);
        Warnungen.RemoveAll(w => w.Zeit < jetzt - WarnungenBehalten);
        var neu = new List<Pegelwarnung>();
        foreach (var s in Stationen)
        {
            if (!aktuell.TryGetValue(s.Id, out var w) || !w.Vorhanden)
            {
                continue;
            }

            var p = Messpunkt.Aus(w, jetzt);
            if (s.Reihe.Count == 0 || s.Reihe[^1].Zeit < p.Zeit)
            {
                s.Reihe.Add(p);
            }

            s.Reihe.RemoveAll(x => x.Zeit < jetzt - Merken);
            var fenster = s.Reihe.Where(x => x.Zeit >= p.Zeit - TimeSpan.FromMinutes(schwellen.ZeitfensterMin)).ToList();

            if (p.Abfluss is { } q)
            {
                var schwelle = (double basis) => Math.Max(basis * schwellen.AnstiegProzent / 100.0, Warnschwellen.MindestAbfluss);
                Anstieg(s, "abfluss", q, fenster.Where(x => x.Abfluss is not null).Select(x => (x.Zeit, x.Abfluss!.Value)), s.Beginn.Abfluss, schwelle, p.Zeit, neu);
            }
            else if (p.Pegel is { } l)
            {
                Anstieg(s, "pegel", l, fenster.Where(x => x.Pegel is not null).Select(x => (x.Zeit, x.Pegel!.Value)), s.Beginn.Pegel, _ => schwellen.AnstiegCm / 100.0, p.Zeit, neu);
            }

            if (schwellen.Gefahrenstufe && p.Gefahrenstufe is { } g)
            {
                var basis = Gemeldet.FirstOrDefault(x => x.StationId == s.Id && x.Art == "gefahrenstufe")?.Wert ?? s.Beginn.Gefahrenstufe ?? g;
                if (g > basis)
                {
                    Melden(new Pegelwarnung(s.Id, s.Name, "gefahrenstufe", basis, g, s.Beginn.Zeit, s.Flussaufwaerts, p.Zeit), neu);
                }
            }
        }

        return neu;
    }

    private void Anstieg(
        UeberwachteStation s,
        string art,
        double wert,
        IEnumerable<(DateTimeOffset Zeit, double Wert)> fenster,
        double? beginn,
        Func<double, double> schwelle,
        DateTimeOffset zeit,
        List<Pegelwarnung> neu)
    {
        (DateTimeOffset Zeit, double Wert)? basis;
        if (Gemeldet.FirstOrDefault(x => x.StationId == s.Id && x.Art == art) is { } g)
        {
            basis = (g.Zeit, g.Wert);
        }
        else
        {
            var liste = fenster.ToList();
            basis = liste.Count > 0 ? liste.MinBy(x => x.Wert) : beginn is { } b ? (s.Beginn.Zeit, b) : null;
        }

        if (basis is { } v && wert - v.Wert >= schwelle(v.Wert))
        {
            Melden(new Pegelwarnung(s.Id, s.Name, art, v.Wert, wert, v.Zeit, s.Flussaufwaerts, zeit), neu);
        }
    }

    private void Melden(Pegelwarnung w, List<Pegelwarnung> neu)
    {
        Gemeldet.RemoveAll(x => x.StationId == w.StationId && x.Art == w.Art);
        Gemeldet.Add(new GemeldeterWert(w.StationId, w.Art, w.Bis, w.Zeit));
        Warnungen.Add(w);
        neu.Add(w);
    }

    /// <summary>
    /// Bis zu <paramref name="anzahl"/> Stationen flussaufwärts (PA-18): am selben Gewässer wie eine Station zu Beginn, im Umkreis
    /// um einen PLS und mit kleinerem aktuellem Abfluss (Näherung ohne Gewässernetz).
    /// </summary>
    public static IReadOnlyList<Station> Flussaufwaerts(
        Messdaten daten,
        IReadOnlyCollection<string> beginn,
        IReadOnlyList<(double Breite, double Laenge)> punkte,
        double umkreisKm,
        int anzahl = 2)
    {
        if (umkreisKm <= 0 || punkte.Count == 0)
        {
            return [];
        }

        var gewaesser = beginn
            .Select(id => daten.Stationen.GetValueOrDefault(id))
            .Where(s => s is { See: false, Gewaesser.Length: > 0 } && daten.WerteVon(s.Id).Abfluss is not null)
            .GroupBy(s => s!.Gewaesser, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Min(s => daten.WerteVon(s!.Id).Abfluss!.Value), StringComparer.OrdinalIgnoreCase);
        return [.. daten.Stationen.Values
            .Where(s => !s.See && !beginn.Contains(s.Id) && gewaesser.TryGetValue(s.Gewaesser, out var q)
                && daten.WerteVon(s.Id).Abfluss is { } eigen && eigen < q)
            .Select(s => (Station: s, Distanz: punkte.Min(p => Distanz.Meter(p.Breite, p.Laenge, s.Breite, s.Laenge))))
            .Where(x => x.Distanz <= umkreisKm * 1000)
            .OrderBy(x => x.Distanz)
            .Take(anzahl)
            .Select(x => x.Station)];
    }
}

/// <summary>Überwachung von Pegel und Abfluss eines Einsatzes (PA-18). Eine Zeile je Einsatz.</summary>
public sealed class Pegelueberwachung : Entity<Guid>, IMandantGebunden
{
    /// <summary>Höchstens so oft prüfen; das BAFU misst alle 10 Minuten.</summary>
    public static readonly TimeSpan Abstand = TimeSpan.FromMinutes(5);

    private Pegelueberwachung(Guid id, Guid einsatzId)
        : base(id) => EinsatzId = einsatzId;

    // Für EF Core
    private Pegelueberwachung()
        : this(Guid.Empty, Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public DateTimeOffset? Geprueft { get; private set; }

    public Pegelzustand Zustand { get; private set; } = new();

    public static Pegelueberwachung Neu(Guid einsatzId) => new(Guid.CreateVersion7(), einsatzId);

    public bool Faellig(DateTimeOffset jetzt) => Geprueft is not { } g || jetzt - g >= Abstand;

    /// <summary>Zeit der Prüfung festhalten; den Zustand verändert <see cref="Pegelzustand.Pruefen"/>.</summary>
    public void Pruefung(DateTimeOffset jetzt) => Geprueft = jetzt;
}
