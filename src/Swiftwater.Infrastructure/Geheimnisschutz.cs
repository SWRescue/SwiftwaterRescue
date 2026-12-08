using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Swiftwater.SharedKernel;

namespace Swiftwater.Infrastructure;

/// <summary>Geheimnisse der Organisationen mit Data Protection (Zweck «Swiftwater.Geheimnisse»).</summary>
internal sealed class Geheimnisschutz(IDataProtectionProvider anbieter) : IGeheimnisschutz
{
    private readonly IDataProtector _schutz = anbieter.CreateProtector("Swiftwater.Geheimnisse");

    public string Schuetzen(string klartext) => _schutz.Protect(klartext);

    public string? Lesen(string? geschuetzt)
    {
        if (string.IsNullOrEmpty(geschuetzt))
        {
            return null;
        }

        try
        {
            return _schutz.Unprotect(geschuetzt);
        }
        catch (CryptographicException)
        {
            // Schlüssel verloren oder gewechselt: Das Geheimnis muss in der Verwaltung neu eingetragen werden.
            return null;
        }
    }
}
