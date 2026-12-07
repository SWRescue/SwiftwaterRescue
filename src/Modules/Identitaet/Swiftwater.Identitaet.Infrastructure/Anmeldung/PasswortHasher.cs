using Microsoft.AspNetCore.Identity;
using Swiftwater.Identitaet.Application.Abstraktionen;

namespace Swiftwater.Identitaet.Infrastructure.Anmeldung;

/// <summary>
/// PBKDF2 aus ASP.NET Core Identity (Format V3); ältere Formate werden beim Anmelden neu gehasht.
/// Aus dem PHP-System übernommene bcrypt-Hashes (<c>$2y$</c>, ADR 0018) gelten einmal und werden dann ersetzt.
/// </summary>
internal sealed class PasswortHasher : IPasswortHasher
{
    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object Benutzer = new();

    public string Hashen(string passwort) => Hasher.HashPassword(Benutzer, passwort);

    public PasswortPruefung Pruefen(string hash, string passwort)
    {
        if (IstBcrypt(hash))
        {
            return BcryptPruefen(hash, passwort) ? PasswortPruefung.RichtigNeuHashen : PasswortPruefung.Falsch;
        }

        try
        {
            return Hasher.VerifyHashedPassword(Benutzer, hash, passwort) switch
            {
                PasswordVerificationResult.Success => PasswortPruefung.Richtig,
                PasswordVerificationResult.SuccessRehashNeeded => PasswortPruefung.RichtigNeuHashen,
                _ => PasswortPruefung.Falsch,
            };
        }
        catch (FormatException)
        {
            return PasswortPruefung.Falsch;
        }
    }

    private static bool IstBcrypt(string hash) =>
        hash.Length == 60 && (hash.StartsWith("$2y$", StringComparison.Ordinal)
            || hash.StartsWith("$2a$", StringComparison.Ordinal)
            || hash.StartsWith("$2b$", StringComparison.Ordinal));

    private static bool BcryptPruefen(string hash, string passwort)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(passwort, hash);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return false;
        }
    }
}
