using Microsoft.AspNetCore.Identity;
using Swiftwater.Identitaet.Application.Abstraktionen;

namespace Swiftwater.Identitaet.Infrastructure.Anmeldung;

/// <summary>PBKDF2 aus ASP.NET Core Identity (Format V3); ältere Formate werden beim Anmelden neu gehasht.</summary>
internal sealed class PasswortHasher : IPasswortHasher
{
    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object Benutzer = new();

    public string Hashen(string passwort) => Hasher.HashPassword(Benutzer, passwort);

    public PasswortPruefung Pruefen(string hash, string passwort)
    {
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
}
