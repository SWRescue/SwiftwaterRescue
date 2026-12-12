using Swiftwater.SharedKernel;

namespace Swiftwater.Umwelt.Domain;

/// <summary>Eine Messstation der Hydrologie des BAFU (PA-01).</summary>
/// <param name="Id">Stationsnummer des BAFU.</param>
/// <param name="Name">Ort der Station.</param>
/// <param name="Gewaesser">Name des Gewässers, leer wenn unbekannt.</param>
/// <param name="See">Station an einem See statt an einem Fluss.</param>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
public sealed record Station(string Id, string Name, string Gewaesser, bool See, double Breite, double Laenge)
{
    /// <summary>Gültige Stationsnummer (wie im BAFU-Datensatz).</summary>
    public static bool IdGueltig(string? id) =>
        !string.IsNullOrEmpty(id) && id.Length <= 12 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');
}

/// <summary>Aktuelle Messwerte einer Station; fehlende Grössen sind leer (PA-02).</summary>
/// <param name="Abfluss">m³/s.</param>
/// <param name="PegelMeereshoehe">Pegel in m ü. M.</param>
/// <param name="Pegel">Pegel in m über dem Nullpunkt der Station.</param>
/// <param name="Temperatur">Wassertemperatur in °C.</param>
/// <param name="Gefahrenstufe">1 bis 5 aus den Schwellen des BAFU.</param>
/// <param name="Einordnung">Einordnung des BAFU (z. B. «hoch»), Deutsch wie geliefert.</param>
/// <param name="Messzeit">Jüngste Messung.</param>
public sealed record Messwerte(
    double? Abfluss,
    double? PegelMeereshoehe,
    double? Pegel,
    double? Temperatur,
    int? Gefahrenstufe,
    string? Einordnung,
    DateTimeOffset? Messzeit)
{
    public static readonly Messwerte Leer = new(null, null, null, null, null, null, null);

    /// <summary>Schwellen der Gefahrenstufen 2 bis 5 für den Abfluss (m³/s), leer wenn die Station keine hat oder sie für den Pegel gelten.</summary>
    public IReadOnlyList<double>? AbflussSchwellen { get; init; }

    public bool Vorhanden => Abfluss is not null || PegelMeereshoehe is not null || Pegel is not null || Temperatur is not null;

    /// <summary>Fehlende Werte aus einer zweiten Quelle ergänzen; die eigenen gehen vor (PA-03).</summary>
    public Messwerte Ergaenzen(Messwerte andere) => new(
        Abfluss ?? andere.Abfluss,
        PegelMeereshoehe ?? andere.PegelMeereshoehe,
        Pegel ?? andere.Pegel,
        Temperatur ?? andere.Temperatur,
        Gefahrenstufe ?? andere.Gefahrenstufe,
        Einordnung ?? andere.Einordnung,
        Messzeit is null ? andere.Messzeit : andere.Messzeit is null ? Messzeit : Messzeit > andere.Messzeit ? Messzeit : andere.Messzeit)
    {
        AbflussSchwellen = AbflussSchwellen ?? andere.AbflussSchwellen,
    };
}

/// <summary>Stand aller Messstationen aus den Quellen (ein Abruf für alle).</summary>
/// <param name="Stationen">Nach Stationsnummer.</param>
/// <param name="Werte">Nach Stationsnummer, nur Stationen mit aktuellen Werten.</param>
/// <param name="Abgerufen">Zeit des letzten erfolgreichen Abrufs, leer = noch nie.</param>
/// <param name="Erreichbar">Der letzte Abruf hat geantwortet.</param>
public sealed record Messdaten(
    IReadOnlyDictionary<string, Station> Stationen,
    IReadOnlyDictionary<string, Messwerte> Werte,
    DateTimeOffset? Abgerufen,
    bool Erreichbar)
{
    public static readonly Messdaten Keine = new(new Dictionary<string, Station>(), new Dictionary<string, Messwerte>(), null, false);

    public Messwerte WerteVon(string id) => Werte.TryGetValue(id, out var w) ? w : Messwerte.Leer;

    /// <summary>
    /// Je Bezugspunkt die <paramref name="anzahl"/> nächsten Stationen mit aktuellen Werten im Umkreis (Seen nur mit <paramref name="seen"/>),
    /// ohne Doppel und nach Distanz sortiert (PA-04).
    /// </summary>
    public IReadOnlyList<(Station Station, double DistanzM)> Naechste(IEnumerable<(double Breite, double Laenge)> punkte, double umkreisKm, int anzahl, bool seen)
    {
        var gewaehlt = new Dictionary<string, (Station, double)>();
        foreach (var (breite, laenge) in punkte)
        {
            var kandidaten = Stationen.Values
                .Where(s => (seen || !s.See) && WerteVon(s.Id).Vorhanden)
                .Select(s => (Station: s, Distanz: Distanz.Meter(breite, laenge, s.Breite, s.Laenge)))
                .Where(x => x.Distanz <= umkreisKm * 1000)
                .OrderBy(x => x.Distanz)
                .Take(anzahl);
            foreach (var (s, d) in kandidaten)
            {
                if (!gewaehlt.TryGetValue(s.Id, out var bisher) || d < bisher.Item2)
                {
                    gewaehlt[s.Id] = (s, d);
                }
            }
        }

        return [.. gewaehlt.Values.OrderBy(x => x.Item2)];
    }
}

/// <summary>Distanz auf der Kugel (Haversine).</summary>
public static class Distanz
{
    public static double Meter(double breite1, double laenge1, double breite2, double laenge2)
    {
        const double R = 6371008.8;
        static double Rad(double g) => g * Math.PI / 180;
        var db = Rad(breite2 - breite1);
        var dl = Rad(laenge2 - laenge1);
        var a = (Math.Sin(db / 2) * Math.Sin(db / 2)) + (Math.Cos(Rad(breite1)) * Math.Cos(Rad(breite2)) * Math.Sin(dl / 2) * Math.Sin(dl / 2));
        return 2 * R * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }
}

/// <summary>Einstellungen «Pegel und Abfluss» des Mandanten (PA-05).</summary>
public sealed class Umwelteinstellungen : Entity<Guid>, IMandantGebunden
{
    public const int UmkreisStandard = 15;
    public const int AnzahlStandard = 3;

    private Umwelteinstellungen(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Umwelteinstellungen()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    /// <summary>Umkreis um jeden PLS in km (1 bis 100).</summary>
    public int UmkreisKm { get; private set; } = UmkreisStandard;

    /// <summary>Stationen je PLS (1 bis 10).</summary>
    public int Anzahl { get; private set; } = AnzahlStandard;

    /// <summary>Auch Stationen an Seen.</summary>
    public bool Seen { get; private set; }

    public static Umwelteinstellungen Neu() => new(Guid.CreateVersion7());

    public Result Aendern(int umkreisKm, int anzahl, bool seen)
    {
        if (umkreisKm is < 1 or > 100)
        {
            return Fehler.Validierung("umwelt.umkreis", "Der Umkreis muss zwischen 1 und 100 km liegen.");
        }

        if (anzahl is < 1 or > 10)
        {
            return Fehler.Validierung("umwelt.anzahl", "Es sind 1 bis 10 Stationen je PLS möglich.");
        }

        UmkreisKm = umkreisKm;
        Anzahl = anzahl;
        Seen = seen;
        return Result.Erfolg();
    }
    /// <summary>Warnung bei steigendem Pegel oder Abfluss im Einsatz (PA-18, PA-19).</summary>
    public bool WarnungAn { get; private set; } = true;

    /// <summary>Anstieg des Abflusses in % (5 bis 200).</summary>
    public int AnstiegProzent { get; private set; } = 20;

    /// <summary>Anstieg des Pegels in cm an Stationen ohne Abfluss (2 bis 200).</summary>
    public int AnstiegCm { get; private set; } = 10;

    /// <summary>Zeitfenster des Anstiegs in Minuten (10 bis 120).</summary>
    public int ZeitfensterMin { get; private set; } = 30;

    /// <summary>Umkreis um den PLS für Stationen flussaufwärts und Schwallbetriebe in km (0 = keine Stationen flussaufwärts).</summary>
    public int FlussaufwaertsKm { get; private set; } = 30;

    /// <summary>Warnung bei höherer Gefahrenstufe des BAFU.</summary>
    public bool GefahrenstufeWarnen { get; private set; } = true;

    public Result WarnungAendern(bool an, int anstiegProzent, int anstiegCm, int zeitfensterMin, int flussaufwaertsKm, bool gefahrenstufe)
    {
        if (anstiegProzent is < 5 or > 200 || anstiegCm is < 2 or > 200 || zeitfensterMin is < 10 or > 120 || flussaufwaertsKm is < 0 or > 100)
        {
            return Fehler.Validierung("umwelt.warnung", "Ein Wert der Warnung liegt ausserhalb des Bereichs.");
        }

        WarnungAn = an;
        AnstiegProzent = anstiegProzent;
        AnstiegCm = anstiegCm;
        ZeitfensterMin = zeitfensterMin;
        FlussaufwaertsKm = flussaufwaertsKm;
        GefahrenstufeWarnen = gefahrenstufe;
        return Result.Erfolg();
    }

    /// <summary>Faktor der Untergrenze der Drift (0.5 bis 1.0, PA-09).</summary>
    public double DriftTief { get; private set; } = 0.8;

    /// <summary>Faktor der Obergrenze der Drift (0.6 bis 1.2).</summary>
    public double DriftHoch { get; private set; } = 1.0;

    /// <summary>Zusatzmarge der Obergrenze für die Hauptströmung in % (0 bis 100).</summary>
    public int MargeProzent { get; private set; } = 20;

    /// <summary>Meldung bei Abweichung vom eingestellten Wert in % (5 bis 100, PA-10).</summary>
    public int AbweichungProzent { get; private set; } = 20;

    /// <summary>Abweichung mindestens in km/h (0.2 bis 5).</summary>
    public double MindestKmh { get; private set; } = 1.0;

    /// <summary>Horizont der Abweichung in Stunden (1 bis 48).</summary>
    public int HorizontH { get; private set; } = 2;

    /// <summary>Meldung bei Änderung des Abflusses in 3 h in % (5 bis 100).</summary>
    public int AbflussProzent { get; private set; } = 25;

    /// <summary>Höhere Gefahrenstufe in der Vorhersage melden.</summary>
    public bool VorhersageGefahrenstufe { get; private set; } = true;

    /// <summary>Neue BAFU-Vorhersage mit deutlich höherem Abfluss melden.</summary>
    public bool NeueVorhersage { get; private set; } = true;

    /// <summary>Meldungen an alle Teilnehmenden statt nur an die Einsatzleitung.</summary>
    public bool FliessAlle { get; private set; }

    public Driftfaktoren Drift => new(DriftTief, DriftHoch, MargeProzent);

    public Meldeschwellen Meldeschwellen =>
        new(Drift, AbweichungProzent, MindestKmh, HorizontH, AbflussProzent, VorhersageGefahrenstufe, NeueVorhersage);

    public Result FliessAendern(
        double driftTief,
        double driftHoch,
        int margeProzent,
        int abweichungProzent,
        double mindestKmh,
        int horizontH,
        int abflussProzent,
        bool gefahrenstufe,
        bool neueVorhersage,
        bool alle)
    {
        if (driftTief is < 0.5 or > 1.0 || driftHoch is < 0.6 or > 1.2 || driftTief > driftHoch || margeProzent is < 0 or > 100
            || abweichungProzent is < 5 or > 100 || mindestKmh is < 0.2 or > 5 || horizontH is < 1 or > 48 || abflussProzent is < 5 or > 100
            || double.IsNaN(driftTief) || double.IsNaN(driftHoch) || double.IsNaN(mindestKmh))
        {
            return Fehler.Validierung("umwelt.fliess", "Ein Wert der Fliessgeschwindigkeit liegt ausserhalb des Bereichs.");
        }

        DriftTief = Math.Round(driftTief, 2);
        DriftHoch = Math.Round(driftHoch, 2);
        MargeProzent = margeProzent;
        AbweichungProzent = abweichungProzent;
        MindestKmh = Math.Round(mindestKmh, 1);
        HorizontH = horizontH;
        AbflussProzent = abflussProzent;
        VorhersageGefahrenstufe = gefahrenstufe;
        NeueVorhersage = neueVorhersage;
        FliessAlle = alle;
        return Result.Erfolg();
    }
}

/// <summary>Persönlich gewählte Messstationen einer Person (PA-07).</summary>
public sealed class PersoenlicheStationen : Entity<Guid>, IMandantGebunden
{
    public const int Hoechstens = 20;

    private List<string> _stationen = [];

    private PersoenlicheStationen(Guid id, Guid kontoId)
        : base(id) => KontoId = kontoId;

    // Für EF Core
    private PersoenlicheStationen()
        : this(Guid.Empty, Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid KontoId { get; private set; }

    public IReadOnlyList<string> Stationen => _stationen;

    public static PersoenlicheStationen Neu(Guid kontoId) => new(Guid.CreateVersion7(), kontoId);

    public Result Setzen(IEnumerable<string> stationen)
    {
        var liste = stationen.Select(s => s.Trim()).Distinct(StringComparer.Ordinal).ToList();
        if (liste.Count > Hoechstens)
        {
            return Fehler.Validierung("umwelt.zu_viele", $"Höchstens {Hoechstens} persönliche Messstationen.");
        }

        if (liste.Any(s => !Station.IdGueltig(s)))
        {
            return Fehler.Validierung("umwelt.station", "Ungültige Stationsnummer.");
        }

        _stationen = liste;
        return Result.Erfolg();
    }
}

/// <summary>Messwerte der nächsten Stationen zu Beginn oder am Ende eines Einsatzes (PA-06).</summary>
public sealed class Einsatzmessung : Entity<Guid>, IMandantGebunden
{
    public const string Beginn = "beginn";
    public const string Ende = "ende";

    private Einsatzmessung(Guid id, Guid einsatzId, string phase, DateTimeOffset zeit, string stationId, string name, double distanzM, Messwerte werte)
        : base(id)
    {
        EinsatzId = einsatzId;
        Phase = phase;
        Zeit = zeit;
        StationId = stationId;
        Name = name;
        DistanzM = distanzM;
        Abfluss = werte.Abfluss;
        PegelMeereshoehe = werte.PegelMeereshoehe;
        Pegel = werte.Pegel;
        Temperatur = werte.Temperatur;
        Gefahrenstufe = werte.Gefahrenstufe;
        Messzeit = werte.Messzeit;
    }

    // Für EF Core
    private Einsatzmessung()
        : base(Guid.Empty)
    {
        Phase = string.Empty;
        StationId = string.Empty;
        Name = string.Empty;
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public string Phase { get; private set; }

    public DateTimeOffset Zeit { get; private set; }

    public string StationId { get; private set; }

    /// <summary>Gewässer und Ort, wie beim Abruf.</summary>
    public string Name { get; private set; }

    public double DistanzM { get; private set; }

    public double? Abfluss { get; private set; }

    public double? PegelMeereshoehe { get; private set; }

    public double? Pegel { get; private set; }

    public double? Temperatur { get; private set; }

    public int? Gefahrenstufe { get; private set; }

    public DateTimeOffset? Messzeit { get; private set; }

    public static Einsatzmessung Neu(Guid einsatzId, string phase, DateTimeOffset zeit, Station station, double distanzM, Messwerte werte) =>
        new(Guid.CreateVersion7(), einsatzId, phase, zeit, station.Id, Anzeigename(station), Math.Round(distanzM), werte);

    public static string Anzeigename(Station s) => s.Gewaesser.Length > 0 ? $"{s.Gewaesser}, {s.Name}" : s.Name;

    public Messwerte Werte => new(Abfluss, PegelMeereshoehe, Pegel, Temperatur, Gefahrenstufe, null, Messzeit);
}
