using System.Text.RegularExpressions;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsatzkonfiguration.Domain;

/// <summary>Ein Status der globalen Statusliste (ST-02).</summary>
/// <param name="Code">Stabiler Schlüssel; Systemstatus fest, eigene «c_…».</param>
/// <param name="Name">Anzeigename.</param>
/// <param name="Farbe">#rrggbb.</param>
/// <param name="Verfuegbar">Zählt als verfügbar.</param>
/// <param name="Aktiv">Aktiv; Systemstatus bleiben aktiv.</param>
/// <param name="System">Systemstatus: nicht löschbar, die Automatik arbeitet nur mit ihnen.</param>
public sealed record Statusart(string Code, string Name, string Farbe, bool Verfuegbar, bool Aktiv, bool System);

/// <summary>Status-Einstellungen eines Einsatztyps (ST-02, ST-04, ST-09).</summary>
/// <param name="Aus">Ausgeblendete Status.</param>
/// <param name="RadiusPls">Radius um den PLS in m.</param>
/// <param name="RadiusPosten">Radius um Posten in m.</param>
/// <param name="RadiusStandort">Radius um feste Standorte in m.</param>
/// <param name="RadiusMarkierung">Radius um Markierungen und Punkte in m.</param>
/// <param name="Warnung">Warnung «Unterwegs / Ziel unbekannt».</param>
public sealed record Statustyp(IReadOnlyList<string> Aus, int RadiusPls, int RadiusPosten, int RadiusStandort, int RadiusMarkierung, bool Warnung)
{
    public static Statustyp Vorgabe { get; } = new([], 300, 100, 100, 100, true);
}

/// <summary>Ziel einer Einrückoption (ST-03).</summary>
/// <param name="Zielart">keins, pls, posten oder standort.</param>
/// <param name="StandortId">Fester Standort; leer = der nächste.</param>
/// <param name="Folgezielart">Folgeziel: keins, pls, posten oder standort.</param>
/// <param name="FolgeStandortId">Fester Standort des Folgeziels; leer = der nächste.</param>
/// <param name="Anfangsstatus">Status beim Einrücken; leer = aus dem Ziel abgeleitet.</param>
public sealed record Statusziel(string Zielart, Guid? StandortId, string Folgezielart, Guid? FolgeStandortId, string? Anfangsstatus);

/// <summary>
/// Statusmeldungen und Eintreffzeit (ST-01 bis ST-09): globale Statusliste, Berechnung der Eintreffzeit, Routingdienst,
/// Einstellungen je Einsatztyp und Ziele je Einrückoption (Schlüssel = Code der Option). Als JSON in den Einstellungen.
/// </summary>
/// <param name="Liste">Statusliste in Reihenfolge.</param>
/// <param name="Umwegfaktor">Faktor auf die Luftlinie (1 bis 3).</param>
/// <param name="RueckfallKmh">Geschwindigkeit, wenn die Person steht (5 bis 150 km/h).</param>
/// <param name="RoutingArt">osrm, valhalla oder leer.</param>
/// <param name="RoutingUrl">Adresse des Routingdienstes.</param>
/// <param name="Typen">Einstellungen je Einsatztyp.</param>
/// <param name="Ziele">Ziel je Einrückoption (Code).</param>
public sealed partial record Statusvorgaben(
    IReadOnlyList<Statusart> Liste,
    double Umwegfaktor,
    double RueckfallKmh,
    string? RoutingArt,
    string? RoutingUrl,
    IReadOnlyDictionary<Guid, Statustyp> Typen,
    IReadOnlyDictionary<string, Statusziel> Ziele)
{
    public const string Unterwegs = "travel";
    public const string Stuetzpunkt = "base";
    public const string VorOrt = "site";
    public const string Auftrag = "task";
    public const string Wasser = "water";
    public const string Pause = "pause";
    public const string Abgeloest = "relieved";
    public const string OhneStandort = "nopos";
    public const string ZielUnbekannt = "lost";

    public const string Keins = "keins";
    public const string Pls = "pls";
    public const string Posten = "posten";
    public const string Standort = "standort";

    public const int NameMaxLaenge = 40;
    public const int MaxAnzahl = 30;

    /// <summary>Zielarten einer Einrückoption.</summary>
    public static IReadOnlyList<string> Zielarten { get; } = [Keins, Pls, Posten, Standort];

    public static IReadOnlyList<string> Routingarten { get; } = ["osrm", "valhalla"];

    /// <summary>Status, die die Automatik setzt und wieder ändert.</summary>
    public static IReadOnlyList<string> Automatisch { get; } = [Unterwegs, Stuetzpunkt, VorOrt, OhneStandort, ZielUnbekannt];

    private static readonly Statusart[] Systemliste =
    [
        new(Unterwegs, "Unterwegs", "#1d7fd1", false, true, true),
        new(Stuetzpunkt, "Am Stützpunkt", "#6c757d", false, true, true),
        new(VorOrt, "Vor Ort", "#2a9d5c", true, true, true),
        new(Auftrag, "Im Auftrag", "#e6a100", false, true, false),
        new(Wasser, "Im Wasser", "#0077b6", false, true, true),
        new(Pause, "Pause", "#9c6644", false, true, false),
        new(Abgeloest, "Abgelöst", "#495057", false, true, true),
        new(OhneStandort, "Kein Standort", "#adb5bd", false, true, true),
        new(ZielUnbekannt, "Unterwegs / Ziel unbekannt", "#d62828", false, true, true),
    ];

    public static Statusvorgaben Vorgabe { get; } = new(
        Systemliste,
        1.4,
        50,
        null,
        null,
        new Dictionary<Guid, Statustyp>(),
        new Dictionary<string, Statusziel>
        {
            ["base"] = new(Standort, null, Pls, null, null),
            ["coordinator"] = new(Keins, null, Keins, null, Auftrag),
        });

    public static bool IstSystem(string code) => Systemliste.Any(s => s.Code == code && s.System);

    /// <summary>Einstellungen des Typs oder die Vorgabe.</summary>
    public Statustyp Typ(Guid einsatztypId) => Typen.TryGetValue(einsatztypId, out var t) ? t : Statustyp.Vorgabe;

    /// <summary>Ziel der Einrückoption; ohne Eintrag PLS, wenn die Option den Standort teilt, sonst keins.</summary>
    public Statusziel Ziel(string optionCode, bool standortTeilen) =>
        Ziele.TryGetValue(optionCode, out var z) ? z : new(standortTeilen ? Pls : Keins, null, Keins, null, null);

    /// <summary>Aktive, beim Typ nicht ausgeblendete Status; Systemstatus der Automatik immer.</summary>
    public IReadOnlyList<Statusart> FuerTyp(Guid einsatztypId)
    {
        var aus = Typ(einsatztypId).Aus;
        return [.. Liste.Where(s => s.Aktiv && (!aus.Contains(s.Code) || Automatisch.Contains(s.Code)))];
    }

    /// <summary>Prüft und vervollständigt neue Einstellungen: Systemstatus bleiben erhalten, Werte in ihren Grenzen.</summary>
    public static Result<Statusvorgaben> Pruefen(Statusvorgaben neu, IReadOnlyCollection<Guid> typen, IReadOnlyCollection<string> optionen)
    {
        ArgumentNullException.ThrowIfNull(neu);
        var liste = new List<Statusart>();
        foreach (var s in neu.Liste ?? [])
        {
            if (Text.Pflicht(s.Name, NameMaxLaenge) is not { } name)
            {
                return Fehler.Validierung("status.name_ungueltig", $"Der Name ist Pflicht und höchstens {NameMaxLaenge} Zeichen lang.");
            }

            if (!FarbeMuster().IsMatch(s.Farbe ?? string.Empty))
            {
                return Fehler.Validierung("status.farbe_ungueltig", "Die Farbe ist ungültig.");
            }

            var system = IstSystem(s.Code ?? string.Empty);
            var vorlage = Systemliste.FirstOrDefault(x => x.Code == s.Code);
            var code = vorlage is not null ? vorlage.Code : CodeMuster().IsMatch(s.Code ?? string.Empty) ? s.Code! : "c_" + Guid.CreateVersion7().ToString("N")[..10];
            if (liste.Any(x => x.Code == code))
            {
                continue;
            }

            liste.Add(new(code, name, s.Farbe!.ToLowerInvariant(), s.Verfuegbar, system || s.Aktiv, system));
        }

        // Systemstatus sind nicht löschbar
        foreach (var s in Systemliste.Where(s => s.System && liste.All(x => x.Code != s.Code)))
        {
            liste.Add(s);
        }

        if (liste.Count > MaxAnzahl)
        {
            return Fehler.Validierung("status.zu_viele", $"Höchstens {MaxAnzahl} Status.");
        }

        if (!double.IsFinite(neu.Umwegfaktor) || neu.Umwegfaktor is < 1 or > 3 || !double.IsFinite(neu.RueckfallKmh) || neu.RueckfallKmh is < 5 or > 150)
        {
            return Fehler.Validierung("status.berechnung_ungueltig", "Umwegfaktor 1 bis 3, Geschwindigkeit 5 bis 150 km/h.");
        }

        string? art = null;
        string? url = null;
        if (!string.IsNullOrWhiteSpace(neu.RoutingArt))
        {
            art = neu.RoutingArt.Trim().ToLowerInvariant();
            url = neu.RoutingUrl?.Trim().TrimEnd('/');
            if (!Routingarten.Contains(art) || !Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("https" or "http") || url!.Length > 300)
            {
                return Fehler.Validierung("status.routing_ungueltig", "Routingdienst: OSRM oder Valhalla mit einer http(s)-Adresse.");
            }
        }

        var typenNeu = new Dictionary<Guid, Statustyp>();
        foreach (var (id, t) in neu.Typen ?? new Dictionary<Guid, Statustyp>())
        {
            if (!typen.Contains(id) || t is null)
            {
                continue;
            }

            static int R(int r) => Math.Clamp(r, 20, 5000);
            typenNeu[id] = new([.. (t.Aus ?? []).Where(c => liste.Any(s => s.Code == c) && !Automatisch.Contains(c)).Distinct()],
                R(t.RadiusPls), R(t.RadiusPosten), R(t.RadiusStandort), R(t.RadiusMarkierung), t.Warnung);
        }

        var zieleNeu = new Dictionary<string, Statusziel>();
        foreach (var (code, z) in neu.Ziele ?? new Dictionary<string, Statusziel>())
        {
            if (!optionen.Contains(code) || z is null)
            {
                continue;
            }

            if (!Zielarten.Contains(z.Zielart) || !Zielarten.Contains(z.Folgezielart ?? Keins)
                || (z.Anfangsstatus is { } a && liste.All(s => s.Code != a)))
            {
                return Fehler.Validierung("status.ziel_ungueltig", "Ungültiges Ziel einer Einrückoption.");
            }

            var folge = z.Zielart == Keins ? Keins : z.Folgezielart ?? Keins;
            zieleNeu[code] = new(z.Zielart, z.Zielart == Standort ? z.StandortId : null, folge, folge == Standort ? z.FolgeStandortId : null, z.Anfangsstatus);
        }

        return new Statusvorgaben(liste, Math.Round(neu.Umwegfaktor, 2), Math.Round(neu.RueckfallKmh), art, art is null ? null : url, typenNeu, zieleNeu);
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex FarbeMuster();

    [GeneratedRegex("^c_[0-9a-f]{10}$")]
    private static partial Regex CodeMuster();
}
