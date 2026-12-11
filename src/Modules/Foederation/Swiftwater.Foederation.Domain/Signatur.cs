using System.Security.Cryptography;
using System.Text;

namespace Swiftwater.Foederation.Domain;

/// <summary>
/// Signatur der Anfragen zwischen Instanzen (PO-02, PO-13): HMAC-SHA256 über Zeit, Einmalwert, Route und Inhalt,
/// gültig im Zeitfenster und nur einmal.
/// </summary>
public static class Signatur
{
    /// <summary>Zeitfenster in beide Richtungen.</summary>
    public static readonly TimeSpan Fenster = TimeSpan.FromSeconds(120);

    public const string KopfKid = "X-Fed-Key";
    public const string KopfZeit = "X-Fed-Ts";
    public const string KopfEinmalwert = "X-Fed-Nonce";
    public const string KopfSignatur = "X-Fed-Sig";

    /// <summary>Neuer gemeinsamer Schlüssel: Präfix und 48 Hex-Zeichen (192 Bit).</summary>
    public static string NeuerSchluessel() => Partner.SchluesselPraefix + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));

    /// <summary>Hat der eingegebene Schlüssel das Format?</summary>
    public static bool SchluesselGueltig(string schluessel) =>
        schluessel.Length == Partner.SchluesselPraefix.Length + 48
        && schluessel.StartsWith(Partner.SchluesselPraefix, StringComparison.Ordinal)
        && schluessel[Partner.SchluesselPraefix.Length..].All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    /// <summary>Öffentliche Kennung des Schlüssels.</summary>
    public static string Kid(string schluessel) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(schluessel)))[..16];

    /// <summary>Neuer Einmalwert (32 Hex-Zeichen).</summary>
    public static string NeuerEinmalwert() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));

    public static string Berechnen(string schluessel, long zeit, string einmalwert, string route, string inhalt) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(schluessel), Encoding.UTF8.GetBytes($"{zeit}\n{einmalwert}\n{route}\n{inhalt}")));

    /// <summary>Prüft die Signatur in konstanter Zeit.</summary>
    public static bool Pruefen(string schluessel, long zeit, string einmalwert, string route, string inhalt, string signatur)
    {
        var soll = Encoding.ASCII.GetBytes(Berechnen(schluessel, zeit, einmalwert, route, inhalt));
        var ist = Encoding.ASCII.GetBytes(signatur ?? string.Empty);
        return CryptographicOperations.FixedTimeEquals(soll, ist);
    }

    /// <summary>Liegt der Zeitstempel (Unix-Sekunden) im Fenster?</summary>
    public static bool ImFenster(long zeit, DateTimeOffset jetzt) =>
        Math.Abs(jetzt.ToUnixTimeSeconds() - zeit) <= (long)Fenster.TotalSeconds;

    /// <summary>Hat der Einmalwert das Format?</summary>
    public static bool EinmalwertGueltig(string wert) =>
        wert.Length == 32 && wert.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    /// <summary>Erlaubte Routen: Kleinbuchstaben, Ziffern, Bindestrich und Schrägstrich.</summary>
    public static bool RouteGueltig(string route) =>
        route.Length is > 0 and <= 40 && route.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '/') && route[0] != '/';
}
