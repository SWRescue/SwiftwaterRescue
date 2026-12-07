using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Domain.Konten;

namespace Swiftwater.Identitaet.Infrastructure.Anmeldung;

/// <summary>
/// Schlüssel und Angaben der Zugriffstoken. Schlüssel aus <c>Identitaet:Token:Schluessel</c> (mind. 32 Zeichen);
/// ohne Angabe ein zufälliger je Start: Clients erneuern dann einfach mit ihrem Erneuerungstoken.
/// Bei mehreren Instanzen (Azure, Skalierung) muss der Schlüssel eingestellt sein.
/// </summary>
public sealed partial class ZugriffstokenEinstellungen
{
    public const string Aussteller = "swiftwater";
    public const string Zielgruppe = "swiftwater-api";
    public const string SitzungClaim = "sid";

    public static readonly TimeSpan Gueltigkeit = TimeSpan.FromMinutes(15);

    public ZugriffstokenEinstellungen(IConfiguration konfiguration, ILogger<ZugriffstokenEinstellungen> logger)
    {
        ArgumentNullException.ThrowIfNull(konfiguration);
        var wert = konfiguration["Identitaet:Token:Schluessel"];
        byte[] schluessel;
        if (string.IsNullOrWhiteSpace(wert))
        {
            schluessel = RandomNumberGenerator.GetBytes(32);
            LogZufaellig(logger);
        }
        else
        {
            schluessel = Encoding.UTF8.GetBytes(wert);
            if (schluessel.Length < 32)
            {
                throw new InvalidOperationException("Identitaet:Token:Schluessel muss mindestens 32 Zeichen lang sein.");
            }
        }

        Schluessel = new SymmetricSecurityKey(schluessel);
    }

    public SymmetricSecurityKey Schluessel { get; }

    public TokenValidationParameters Pruefung() => new()
    {
        ValidIssuer = Aussteller,
        ValidAudience = Zielgruppe,
        IssuerSigningKey = Schluessel,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = JwtRegisteredClaimNames.Sub,
    };

    [LoggerMessage(Level = LogLevel.Warning, Message = "Identitaet:Token:Schluessel fehlt: zufälliger Schlüssel je Start (nur eine Instanz möglich)")]
    private static partial void LogZufaellig(ILogger logger);
}

internal sealed class ZugriffstokenDienst(ZugriffstokenEinstellungen einstellungen, TimeProvider zeit) : IZugriffstokenDienst
{
    private static readonly JsonWebTokenHandler Handler = new();

    public (string Token, DateTimeOffset GueltigBis) Ausstellen(KontoId kontoId, Guid sitzungId)
    {
        var jetzt = zeit.GetUtcNow();
        var bis = jetzt + ZugriffstokenEinstellungen.Gueltigkeit;
        var token = Handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = ZugriffstokenEinstellungen.Aussteller,
            Audience = ZugriffstokenEinstellungen.Zielgruppe,
            IssuedAt = jetzt.UtcDateTime,
            NotBefore = jetzt.UtcDateTime,
            Expires = bis.UtcDateTime,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, kontoId.Wert.ToString()),
                new Claim(ZugriffstokenEinstellungen.SitzungClaim, sitzungId.ToString()),
            ]),
            SigningCredentials = new SigningCredentials(einstellungen.Schluessel, SecurityAlgorithms.HmacSha256),
        });
        return (token, bis);
    }
}
