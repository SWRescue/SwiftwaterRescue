using System.Text.RegularExpressions;

namespace Swiftwater.Einsatzkonfiguration.Domain;

/// <summary>
/// Kategorie eines Einsatztyps und der Einrückoptionen und Spezialrollen, die zu ihm passen (Issue #164 der
/// PHP-Version): Primäreinsätze alarmieren, Sekundäreinsätze (z. B. Nachsuche) nie, freie Ereignisse wahlweise.
/// </summary>
public enum Kategorie
{
    Primaer = 0,
    Sekundaer = 1,
    FreiesEreignis = 2,
}

/// <summary>Stufe eines Alarms bzw. einer Benachrichtigung (EI-03); Schlüssel wie in der PHP-Version.</summary>
public enum Alarmstufe
{
    /// <summary>Vollbild-Alarm mit Dauerton und Vibration; der Push bleibt stehen, bis man ihn antippt.</summary>
    Kritisch = 0,

    /// <summary>Vollbild-Alarm mit einmaligem Ton.</summary>
    Hoch = 1,

    /// <summary>Hinweis mit kurzem Ton, normaler Push.</summary>
    Normal = 2,

    /// <summary>Hinweis ohne Ton und Vibration, stiller Push.</summary>
    Leise = 3,

    /// <summary>Kein Alarm und kein Push; der Einsatz erscheint nur in der App.</summary>
    Keine = 4,
}

/// <summary>Bezug eines Sekundäreinsatzes oder freien Ereignisses auf einen früheren Einsatz.</summary>
public enum Bezug
{
    Kein = 0,
    Optional = 1,
    Pflicht = 2,
}

/// <summary>
/// Funktionen der Einsatz-App, je Einsatztyp ausschaltbar (FU-01 bis FU-03). Neu sind sie eingeschaltet: Der
/// Einsatztyp speichert die ausgeschalteten. Schlüssel wie in der PHP-Version (<c>FEATURES</c>), damit die
/// Migration sie übernimmt; die Bezeichnungen übersetzt die Oberfläche (<c>funktion.&lt;schluessel&gt;</c>).
/// </summary>
public static class Funktionen
{
    public static IReadOnlyList<string> Alle { get; } =
    [
        "area", "res", "msg", "poi", "ext", "rd", "pub", "rec", "nav", "place", "hydro", "pinfo", "geo", "voice",
        "veh", "vehp", "call", "docs", "wtime", "sos", "dman", "cc", "check", "sitrep", "meteo", "swept", "photos", "status",
        "flow", "flownote",
    ];

    public static bool IstBekannt(string schluessel) => Alle.Contains(schluessel, StringComparer.Ordinal);
}

/// <summary>Töne für kritische Alarme (EI-04); «system» = Ton des Geräts. Schlüssel wie in der PHP-Version.</summary>
public static class Toene
{
    public const string System = "system";
    public const string Vorgabe = "horn2";

    /// <summary>Gruppe je Ton für die Auswahl in der Oberfläche.</summary>
    public static IReadOnlyList<(string Schluessel, string Gruppe)> Alle { get; } =
    [
        ("horn2", "horn"), ("horn2_fast", "horn"), ("hilo", "horn"), ("wail", "horn"), ("yelp", "horn"), ("airhorn", "horn"),
        ("siren_general", "siren"), ("siren_water", "siren"), ("siren_mech", "siren"),
        ("beep3", "tone"), ("clock", "tone"), ("bell", "tone"), ("gong", "tone"), ("pager", "tone"), ("rising", "tone"),
    ];

    public static bool IstGueltig(string? schluessel) =>
        schluessel == System || Alle.Any(t => t.Schluessel == schluessel);
}

/// <summary>Farben als <c>#rrggbb</c>; andere Werte nimmt der Server nicht an (sie stehen in der Karte als Stil).</summary>
public static partial class Farbe
{
    public static bool IstGueltig(string? wert) => wert is not null && Muster().IsMatch(wert);

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex Muster();
}

internal static class Text
{
    /// <summary>Getrimmter Text, null bei leer oder zu lang.</summary>
    public static string? Pflicht(string? wert, int max)
    {
        var t = wert?.Trim() ?? string.Empty;
        return t.Length is 0 || t.Length > max ? null : t;
    }
}
