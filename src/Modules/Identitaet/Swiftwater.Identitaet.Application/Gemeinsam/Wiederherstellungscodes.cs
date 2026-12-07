using System.Security.Cryptography;

namespace Swiftwater.Identitaet.Application.Gemeinsam;

/// <summary>Zehn einmal gültige Wiederherstellungscodes (KO-14), gespeichert nur als Hash.</summary>
public static class Wiederherstellungscodes
{
    public const int Anzahl = 10;
    private const string Zeichen = "abcdefghjkmnpqrstuvwxyz23456789";

    /// <summary>Neue Codes im Format «xxxxx-xxxxx» und ihre Hashes.</summary>
    public static (IReadOnlyList<string> Codes, IReadOnlyList<string> Hashes) Erzeugen()
    {
        var codes = Enumerable.Range(0, Anzahl)
            .Select(_ => RandomNumberGenerator.GetString(Zeichen, 5) + "-" + RandomNumberGenerator.GetString(Zeichen, 5))
            .ToList();
        return (codes, codes.Select(c => Geheimnisse.HashText(Normalisieren(c))).ToList());
    }

    /// <summary>Ohne Bindestrich, Leerzeichen und Gross-/Kleinschreibung.</summary>
    public static string Normalisieren(string? code) =>
        new string((code ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
}
