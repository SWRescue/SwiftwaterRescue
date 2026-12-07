using System.Globalization;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Domain.Richtlinien;

/// <summary>
/// Passwortregeln einer Organisation (KO-10). Für ein Konto gilt die strengste Regel seiner
/// Mitgliedschaften (<see cref="Strengste"/>, ADR 0005).
/// </summary>
/// <param name="MinLaenge">Mindestlänge (4 bis 128, Standard 10).</param>
/// <param name="Zeichenarten">So viele der vier Zeichenarten (0 = keine Vorgabe).</param>
/// <param name="NichtBenutzername">Das Passwort darf nicht der Anmeldename sein.</param>
/// <param name="KeinHaeufiges">Keine häufigen Passwörter.</param>
/// <param name="BeiAnmeldungPruefen">Erfüllt ein bestehendes Passwort die Regeln nicht, muss bei der Anmeldung ein neues her.</param>
/// <param name="VerboteneBegriffe">Begriffe, die im Passwort nicht vorkommen dürfen (klein geschrieben).</param>
public sealed record Passwortregeln(
    int MinLaenge,
    int Zeichenarten,
    bool NichtBenutzername,
    bool KeinHaeufiges,
    bool BeiAnmeldungPruefen,
    IReadOnlyList<string> VerboteneBegriffe)
{
    public const int MinLaengeUntergrenze = 4;
    public const int MinLaengeObergrenze = 128;
    public const int MaxLaenge = 256;
    public const int MaxBegriffe = 200;
    public const int BegriffMaxLaenge = 60;

    public static readonly Passwortregeln Standard = new(10, 0, true, true, true, []);

    // Wie PW_COMMON der PHP-Version; dazu jedes Passwort aus nur einem wiederholten Zeichen.
    private static readonly HashSet<string> Haeufige = new(StringComparer.Ordinal)
    {
        "1234567890", "0123456789", "12345678910", "1234567891", "9876543210", "qwertzuiop", "qwertyuiop", "asdfghjkl",
        "passwort123", "password123", "password1234", "passwort1234", "administrator", "admin12345", "admin123456",
        "adminadmin", "swiftwater", "swiftwater1", "swiftwaterrescue", "wasserrettung", "rettung123", "sommer2026",
        "winter2026", "iloveyou12", "1111111111", "0000000000", "aaaaaaaaaa", "abcdefghij", "abc1234567", "letmein123",
        "willkommen", "willkommen1", "changeme123", "bitte-aendern",
    };

    /// <summary>Werte in die erlaubten Bereiche bringen, Begriffe bereinigen (wie <c>pwIn</c>).</summary>
    public Passwortregeln Bereinigt() => this with
    {
        MinLaenge = Math.Clamp(MinLaenge, MinLaengeUntergrenze, MinLaengeObergrenze),
        Zeichenarten = Math.Clamp(Zeichenarten, 0, 4),
        VerboteneBegriffe = (VerboteneBegriffe ?? [])
            .Select(b => b.Trim().ToLower(CultureInfo.InvariantCulture))
            .Select(b => b.Length > BegriffMaxLaenge ? b[..BegriffMaxLaenge] : b)
            .Where(b => b.Length >= 3)
            .Distinct(StringComparer.Ordinal)
            .Take(MaxBegriffe)
            .ToList(),
    };

    /// <summary>Strengste Kombination: höchste Werte, jede eingeschaltete Prüfung, alle Begriffe.</summary>
    public static Passwortregeln Strengste(IEnumerable<Passwortregeln> regeln)
    {
        var liste = regeln.ToList();
        return liste.Count == 0
            ? Standard
            : new Passwortregeln(
                liste.Max(r => r.MinLaenge),
                liste.Max(r => r.Zeichenarten),
                liste.Any(r => r.NichtBenutzername),
                liste.Any(r => r.KeinHaeufiges),
                liste.Any(r => r.BeiAnmeldungPruefen),
                liste.SelectMany(r => r.VerboteneBegriffe).Distinct(StringComparer.Ordinal).ToList());
    }

    /// <summary>Prüft ein Passwort; der Fehlercode dient der Übersetzung in der Oberfläche.</summary>
    public Result Pruefen(string? passwort, string? anmeldename)
    {
        if (string.IsNullOrEmpty(passwort))
        {
            return Fehler.Validierung("passwort.leer", "Das Passwort darf nicht leer sein.");
        }

        if (passwort.Length > MaxLaenge)
        {
            return Fehler.Validierung("passwort.zu_lang", $"Das Passwort darf höchstens {MaxLaenge} Zeichen lang sein.");
        }

        if (passwort.Length < MinLaenge)
        {
            return Fehler.Validierung("passwort.zu_kurz", $"Das Passwort muss mindestens {MinLaenge} Zeichen lang sein.");
        }

        var klein = passwort.ToLower(CultureInfo.InvariantCulture);
        if (NichtBenutzername && !string.IsNullOrWhiteSpace(anmeldename)
            && string.Equals(passwort, anmeldename.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return Fehler.Validierung("passwort.benutzername", "Das Passwort darf nicht der Anmeldename sein.");
        }

        if (KeinHaeufiges && (Haeufige.Contains(klein) || passwort.All(z => z == passwort[0])))
        {
            return Fehler.Validierung("passwort.haeufig", "Dieses Passwort ist zu häufig, bitte ein anderes wählen.");
        }

        if (VerboteneBegriffe.Any(b => klein.Contains(b, StringComparison.Ordinal)))
        {
            return Fehler.Validierung("passwort.verbotener_begriff", "Das Passwort enthält einen nicht erlaubten Begriff.");
        }

        if (Zeichenarten > 0 && AnzahlZeichenarten(passwort) < Zeichenarten)
        {
            return Fehler.Validierung(
                "passwort.zeichenarten",
                $"Das Passwort muss mindestens {Zeichenarten} der Zeichenarten Kleinbuchstaben, Grossbuchstaben, Ziffern und Sonderzeichen enthalten.");
        }

        return Result.Erfolg();
    }

    private static int AnzahlZeichenarten(string passwort) =>
        (passwort.Any(char.IsLower) ? 1 : 0)
        + (passwort.Any(char.IsUpper) ? 1 : 0)
        + (passwort.Any(char.IsDigit) ? 1 : 0)
        + (passwort.Any(z => !char.IsLetterOrDigit(z)) ? 1 : 0);
}
