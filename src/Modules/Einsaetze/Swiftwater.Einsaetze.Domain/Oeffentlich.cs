using System.Security.Cryptography;
using System.Text;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Domain;

/// <summary>
/// Link der öffentlichen Ansicht (OE-01): gehört zu einem Einsatz oder zu einer vorbereiteten Planung (OE-05), die ihn beim
/// Start an den Einsatz weitergibt. Ausschalten entfernt den Link; beim nächsten Einschalten gibt es einen neuen.
/// Gespeichert sind der SHA-256 des Tokens zum Suchen und das verschlüsselte Token für die Anzeige an die Einsatzleitung.
/// </summary>
public sealed class OeffentlicherLink : Entity<Guid>, IMandantGebunden
{
    public const int TitelMaxLaenge = 200;

    private OeffentlicherLink(Guid id)
        : base(id)
    {
        TokenHash = string.Empty;
        TokenGeschuetzt = string.Empty;
    }

    public MandantId TenantId { get; private set; }

    public Guid? EinsatzId { get; private set; }

    /// <summary>Vorbereitete Planung (Übung); bis zum Start zeigt der Link eine Warteseite.</summary>
    public Guid? PlanungId { get; private set; }

    /// <summary>Titel der Planung für die Warteseite.</summary>
    public string? Titel { get; private set; }

    public string TokenHash { get; private set; }

    public string TokenGeschuetzt { get; private set; }

    /// <summary>Namen ausblenden (OE-03), Standard.</summary>
    public bool Anonym { get; private set; }

    /// <summary>Einsatzlog zeigen.</summary>
    public bool Log { get; private set; }

    public DateTimeOffset Erstellt { get; private set; }

    /// <summary>Neuer Link; liefert das Token im Klartext, das nur verschlüsselt gespeichert wird.</summary>
    public static (OeffentlicherLink Link, string Token) Erstellen(Guid? einsatzId, Guid? planungId, string? titel, bool anonym, bool log, Func<string, string> schuetzen, DateTimeOffset jetzt)
    {
        ArgumentNullException.ThrowIfNull(schuetzen);
        var token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
        var link = new OeffentlicherLink(Guid.CreateVersion7())
        {
            EinsatzId = einsatzId,
            PlanungId = planungId,
            Titel = titel is null ? null : titel.Length > TitelMaxLaenge ? titel[..TitelMaxLaenge] : titel,
            TokenHash = Hash(token),
            TokenGeschuetzt = schuetzen(token),
            Anonym = anonym,
            Log = log,
            Erstellt = jetzt,
        };
        return (link, token);
    }

    /// <summary>Gültige Form eines Tokens (32 Hex-Zeichen).</summary>
    public static bool FormGueltig(string? token) => token is { Length: 32 } && token.All(char.IsAsciiHexDigitLower);

    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public void Einstellen(bool anonym, bool log)
    {
        Anonym = anonym;
        Log = log;
    }

    /// <summary>Die Planung wurde gestartet: Der Link gilt ab jetzt für den Einsatz.</summary>
    public void AnEinsatz(Guid einsatzId) => EinsatzId = einsatzId;
}
