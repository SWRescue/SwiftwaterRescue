using System.Text.RegularExpressions;
using Swiftwater.SharedKernel;

namespace Swiftwater.Mittel.Domain;

/// <summary>Ein Luftfahrzeug aus den ADS-B-Daten; Einheiten SI (m, m/s), Kurs in Grad.</summary>
/// <param name="Hex">ICAO-Adresse (klein, ohne «~»).</param>
/// <param name="Rufzeichen">Callsign oder leer.</param>
/// <param name="Kennzeichen">Registrierung oder leer.</param>
/// <param name="Typ">ICAO-Typ (z. B. EC45).</param>
/// <param name="Beschreibung">Typbezeichnung der Quelle.</param>
/// <param name="Kategorie">ADS-B-Kategorie («A7» = Drehflügler).</param>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
/// <param name="HoeheM">Barometrische Höhe in Metern; leer am Boden oder unbekannt.</param>
/// <param name="AmBoden">Meldet «am Boden».</param>
/// <param name="GeschwindigkeitMs">Geschwindigkeit über Grund.</param>
/// <param name="Kurs">Kurs über Grund in Grad.</param>
/// <param name="SteigrateMs">Steig- oder Sinkrate.</param>
/// <param name="Gesehen">Zeit der Position.</param>
public sealed record Luftfahrzeug(
    string Hex,
    string? Rufzeichen,
    string? Kennzeichen,
    string? Typ,
    string? Beschreibung,
    string? Kategorie,
    double Breite,
    double Laenge,
    double? HoeheM,
    bool AmBoden,
    double? GeschwindigkeitMs,
    double? Kurs,
    double? SteigrateMs,
    DateTimeOffset Gesehen)
{
    public const string KategorieDrehfluegler = "A7";

    public bool IstHelikopter => string.Equals(Kategorie, KategorieDrehfluegler, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Eintrag der Liste der Rettungshelikopter: Präfix von Rufzeichen oder Kennzeichen, oder ICAO-Adresse.</summary>
public sealed record Rettungskennung(string Kennung, string Name)
{
    private static readonly Regex Muster = new("^[A-Z0-9-]{2,8}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    public bool Gueltig => Muster.IsMatch(Kennung) && !string.IsNullOrWhiteSpace(Name) && Name.Length <= 60;

    /// <summary>Trifft auf das Luftfahrzeug zu (Rufzeichen- oder Kennzeichen-Präfix, ICAO-Adresse).</summary>
    public bool Trifft(Luftfahrzeug lf)
    {
        static string Ohne(string? s) => (s ?? string.Empty).Replace("-", string.Empty, StringComparison.Ordinal).Trim().ToUpperInvariant();
        var k = Ohne(Kennung);
        return k.Length > 0
            && ((lf.Rufzeichen ?? string.Empty).Trim().StartsWith(Kennung, StringComparison.OrdinalIgnoreCase)
                || Ohne(lf.Kennzeichen).StartsWith(k, StringComparison.Ordinal)
                || string.Equals(lf.Hex, Kennung, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>Ein abzufragender Kreis (Mittelpunkt WGS84, Radius in Metern).</summary>
public readonly record struct Kreis(double Breite, double Laenge, double RadiusM);

/// <summary>Relevanzzone: Kreise um die Orte, nahe beieinander zusammengefasst, höchstens <see cref="MaxAbfragen"/> (HE-04).</summary>
public static class Zone
{
    public const int MaxAbfragen = 6;

    /// <summary>Grösster Radius einer Abfrage (250 NM, Grenze der Quellen).</summary>
    public const double MaxRadiusM = 463000;

    public static IReadOnlyList<Kreis> Kreise(IEnumerable<(double Breite, double Laenge)> orte, double umkreisM)
    {
        var gruppen = new List<List<(double Breite, double Laenge)>>();
        foreach (var o in orte.Where(o => Math.Abs(o.Breite) <= 90 && Math.Abs(o.Laenge) <= 180))
        {
            var g = gruppen.FirstOrDefault(g => g.Any(p => Distanz.Meter(p.Breite, p.Laenge, o.Breite, o.Laenge) <= umkreisM));
            if (g is null)
            {
                gruppen.Add([o]);
            }
            else
            {
                g.Add(o);
            }
        }

        // Weit auseinanderliegende Gebiete einzeln abfragen; bei zu vielen die nächsten zusammenlegen (#107)
        while (gruppen.Count > MaxAbfragen)
        {
            var (a, b, _) = gruppen.SelectMany((x, i) => gruppen.Select((y, j) => (i, j, d: i < j ? Distanz.Meter(Mitte(x).Breite, Mitte(x).Laenge, Mitte(y).Breite, Mitte(y).Laenge) : double.MaxValue)))
                .MinBy(t => t.d);
            gruppen[a].AddRange(gruppen[b]);
            gruppen.RemoveAt(b);
        }

        return [.. gruppen.Select(g =>
        {
            var m = Mitte(g);
            var r = g.Max(p => Distanz.Meter(m.Breite, m.Laenge, p.Breite, p.Laenge)) + umkreisM;
            return new Kreis(Math.Round(m.Breite, 4), Math.Round(m.Laenge, 4), Math.Min(r, MaxRadiusM));
        })];
    }

    public static bool Enthaelt(IEnumerable<Kreis> kreise, double breite, double laenge) =>
        kreise.Any(k => Distanz.Meter(k.Breite, k.Laenge, breite, laenge) <= k.RadiusM);

    private static (double Breite, double Laenge) Mitte(List<(double Breite, double Laenge)> g) => (g.Average(p => p.Breite), g.Average(p => p.Laenge));
}

public static class Distanz
{
    /// <summary>Distanz auf der Kugel in Metern (Haversine).</summary>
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

/// <summary>Einstellungen der Helikopter-Anzeige des Mandanten (HE-02, HE-03, HE-05).</summary>
public sealed class Helikoptereinstellungen : Entity<Guid>, IMandantGebunden
{
    public const string FilterRettung = "rettung";
    public const string FilterHelikopter = "heli";
    public const string FilterAlle = "alle";
    public const string SichtAlle = "alle";
    public const string SichtTeilnehmende = "teilnehmende";
    public const string SichtLeitung = "leitung";
    public const string SichtNiemand = "niemand";
    public const int MaxRettungsliste = 60;

    /// <summary>Freie Quellen ohne Schlüssel, in der Reihenfolge der Abfrage.</summary>
    public static readonly IReadOnlyList<string> BekannteQuellen = ["adsbfi", "adsblol"];

    private static readonly string[] Filter_ = [FilterRettung, FilterHelikopter, FilterAlle];
    private static readonly string[] Sichten = [SichtAlle, SichtTeilnehmende, SichtLeitung, SichtNiemand];

    private List<string> _quellen = [.. BekannteQuellen];
    private List<Rettungskennung> _rettungsliste = [new("RGA", "Rega"), new("AAA", "Alpine Air Ambulance")];
    private List<Guid> _einsatztypenAus = [];

    private Helikoptereinstellungen(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Helikoptereinstellungen()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    /// <summary>Hauptschalter (HE-02).</summary>
    public bool An { get; private set; }

    public IReadOnlyList<string> Quellen => _quellen;

    /// <summary>rettung, heli oder alle.</summary>
    public string Filter { get; private set; } = FilterHelikopter;

    /// <summary>Wer sie in der App sieht: alle, teilnehmende, leitung, niemand.</summary>
    public string Sichtbarkeit { get; private set; } = SichtAlle;

    /// <summary>In der öffentlichen Ansicht zeigen.</summary>
    public bool Oeffentlich { get; private set; }

    /// <summary>Im Replay zeigen (Spuren werden dafür gespeichert).</summary>
    public bool Replay { get; private set; }

    /// <summary>Umkreis um jeden Ort der Relevanzzone (1 bis 500 km).</summary>
    public int UmkreisKm { get; private set; } = 15;

    /// <summary>Grösste Flughöhe (150 bis 18 000 m).</summary>
    public int MaxHoeheM { get; private set; } = 3048;

    /// <summary>Älteste Position (10 bis 600 s).</summary>
    public int MaxAlterS { get; private set; } = 60;

    /// <summary>Länge der Spur (0 bis 60 min).</summary>
    public int SpurMin { get; private set; } = 5;

    /// <summary>Abfrageintervall bzw. Zwischenspeicher (2 bis 120 s).</summary>
    public int IntervallS { get; private set; } = 5;

    /// <summary>Umkreis um die aktiven festen Standorte ohne Einsatz (0 = aus, bis 500 km; HE-05).</summary>
    public int HeimKm { get; private set; }

    public IReadOnlyList<Rettungskennung> Rettungsliste => _rettungsliste;

    /// <summary>Einsatztypen mit Vorauswahl «aus» (HE-02).</summary>
    public IReadOnlyList<Guid> EinsatztypenAus => _einsatztypenAus;

    public static Helikoptereinstellungen Neu() => new(Guid.CreateVersion7());

    public Result Aendern(Helikopterwerte w)
    {
        var quellen = (w.Quellen ?? []).Distinct(StringComparer.Ordinal).ToList();
        if (quellen.Count == 0 || quellen.Any(q => !BekannteQuellen.Contains(q)))
        {
            return Fehler.Validierung("heli.quelle", "Mindestens eine bekannte Quelle wählen.");
        }

        if (!Filter_.Contains(w.Filter) || !Sichten.Contains(w.Sichtbarkeit))
        {
            return Fehler.Validierung("heli.wahl", "Unbekannter Filter oder unbekannte Sichtbarkeit.");
        }

        if (w.UmkreisKm is < 1 or > 500 || w.MaxHoeheM is < 150 or > 18000 || w.MaxAlterS is < 10 or > 600
            || w.SpurMin is < 0 or > 60 || w.IntervallS is < 2 or > 120 || w.HeimKm is < 0 or > 500)
        {
            return Fehler.Validierung("heli.bereich", "Ein Wert liegt ausserhalb des erlaubten Bereichs.");
        }

        var liste = (w.Rettungsliste ?? []).Select(r => r with { Kennung = (r.Kennung ?? string.Empty).Trim().ToUpperInvariant(), Name = (r.Name ?? string.Empty).Trim() }).ToList();
        if (liste.Count > MaxRettungsliste)
        {
            return Fehler.Validierung("heli.liste_lang", $"Höchstens {MaxRettungsliste} Einträge in der Liste der Rettungshelikopter.");
        }

        if (liste.Any(r => !r.Gueltig))
        {
            return Fehler.Validierung("heli.kennung", "Kennung: 2 bis 8 Zeichen A–Z, 0–9 oder «-»; Name bis 60 Zeichen.");
        }

        An = w.An;
        _quellen = quellen;
        Filter = w.Filter;
        Sichtbarkeit = w.Sichtbarkeit;
        Oeffentlich = w.Oeffentlich;
        Replay = w.Replay;
        UmkreisKm = w.UmkreisKm;
        MaxHoeheM = w.MaxHoeheM;
        MaxAlterS = w.MaxAlterS;
        SpurMin = w.SpurMin;
        IntervallS = w.IntervallS;
        HeimKm = w.HeimKm;
        _rettungsliste = liste.DistinctBy(r => r.Kennung).ToList();
        _einsatztypenAus = (w.EinsatztypenAus ?? []).Distinct().ToList();
        return Result.Erfolg();
    }

    /// <summary>Vorauswahl für einen Einsatz dieses Typs.</summary>
    public bool StandardAn(Guid einsatztypId) => An && !_einsatztypenAus.Contains(einsatztypId);

    /// <summary>Darf die Person sie sehen (HE-03)?</summary>
    public bool Sichtbar(bool teilnehmend, bool leitung) => Sichtbarkeit switch
    {
        SichtAlle => true,
        SichtTeilnehmende => teilnehmend || leitung,
        SichtLeitung => leitung,
        _ => false,
    };

    /// <summary>Name aus der Liste der Rettungshelikopter oder leer.</summary>
    public string? Rettung(Luftfahrzeug lf) => _rettungsliste.FirstOrDefault(r => r.Trifft(lf))?.Name;

    /// <summary>Filter, Flughöhe und Alter der Position (HE-03).</summary>
    public bool Zeigen(Luftfahrzeug lf, DateTimeOffset jetzt)
    {
        if (jetzt - lf.Gesehen > TimeSpan.FromSeconds(MaxAlterS) || lf.HoeheM > MaxHoeheM)
        {
            return false;
        }

        return Filter switch
        {
            FilterAlle => true,
            FilterRettung => Rettung(lf) is not null,
            _ => lf.IstHelikopter || Rettung(lf) is not null,
        };
    }
}

/// <summary>Werte zum Ändern der Einstellungen.</summary>
public sealed record Helikopterwerte(
    bool An,
    IReadOnlyList<string>? Quellen,
    string Filter,
    string Sichtbarkeit,
    bool Oeffentlich,
    bool Replay,
    int UmkreisKm,
    int MaxHoeheM,
    int MaxAlterS,
    int SpurMin,
    int IntervallS,
    int HeimKm,
    IReadOnlyList<Rettungskennung>? Rettungsliste,
    IReadOnlyList<Guid>? EinsatztypenAus);

/// <summary>Schalter der Einsatzleitung für einen Einsatz; ohne Eintrag gilt die Vorauswahl des Typs (HE-02).</summary>
public sealed class EinsatzHelikopter : Entity<Guid>, IMandantGebunden
{
    private EinsatzHelikopter(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private EinsatzHelikopter()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public bool An { get; set; }

    public static EinsatzHelikopter Neu(Guid einsatzId, bool an) => new(Guid.CreateVersion7()) { EinsatzId = einsatzId, An = an };
}
