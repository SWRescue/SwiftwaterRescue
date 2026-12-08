using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Swiftwater.Kommunikation.Domain;

/// <summary>Zugangstoken für LiveKit (JWT HS256, FK-04): Der Server signiert mit dem API-Secret, das Gerät erhält nur das Token.</summary>
public static class LivekitToken
{
    private static readonly string[] Mikrofon = ["microphone"];

    /// <summary>Raumname je Organisation, Einsatz und Kanal.</summary>
    public static string Raum(string mandant, Guid einsatzId, Guid kanalId) => $"{mandant}-{einsatzId:N}-{kanalId:N}";

    public static string Erzeugen(string schluessel, string geheimnis, string identitaet, string name, string raum, bool sprechen, DateTimeOffset jetzt, TimeSpan gueltig)
    {
        var kopf = Base64Url("""{"alg":"HS256","typ":"JWT"}"""u8.ToArray());
        var inhalt = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["iss"] = schluessel,
            ["sub"] = identitaet,
            ["name"] = name,
            ["nbf"] = jetzt.AddSeconds(-10).ToUnixTimeSeconds(),
            ["exp"] = jetzt.Add(gueltig).ToUnixTimeSeconds(),
            ["video"] = new Dictionary<string, object>
            {
                ["room"] = raum,
                ["roomJoin"] = true,
                ["canPublish"] = sprechen,
                ["canSubscribe"] = true,
                ["canPublishData"] = false,
                ["canPublishSources"] = sprechen ? Mikrofon : Array.Empty<string>(),
            },
        }));
        var signatur = Base64Url(HMACSHA256.HashData(Encoding.UTF8.GetBytes(geheimnis), Encoding.ASCII.GetBytes($"{kopf}.{inhalt}")));
        return $"{kopf}.{inhalt}.{signatur}";
    }

    /// <summary>Token für die Serverschnittstelle (RoomService): Verwalten des Raums.</summary>
    public static string Verwaltung(string schluessel, string geheimnis, string? raum, DateTimeOffset jetzt)
    {
        var kopf = Base64Url("""{"alg":"HS256","typ":"JWT"}"""u8.ToArray());
        var video = new Dictionary<string, object> { ["roomAdmin"] = true, ["roomList"] = true };
        if (raum is not null)
        {
            video["room"] = raum;
        }

        var inhalt = Base64Url(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["iss"] = schluessel,
            ["nbf"] = jetzt.AddSeconds(-10).ToUnixTimeSeconds(),
            ["exp"] = jetzt.AddMinutes(5).ToUnixTimeSeconds(),
            ["video"] = video,
        }));
        var signatur = Base64Url(HMACSHA256.HashData(Encoding.UTF8.GetBytes(geheimnis), Encoding.ASCII.GetBytes($"{kopf}.{inhalt}")));
        return $"{kopf}.{inhalt}.{signatur}";
    }

    private static string Base64Url(byte[] daten) => Convert.ToBase64String(daten).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

/// <summary>Zufällige Tokens für Links und Schlüssel; gespeichert wird nur der Hash.</summary>
public static class Geheimtoken
{
    public static string Neu() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>Vergleich in konstanter Zeit.</summary>
    public static bool Passt(string? token, string? hash) =>
        !string.IsNullOrEmpty(token) && !string.IsNullOrEmpty(hash)
        && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Hash(token)), Encoding.ASCII.GetBytes(hash));
}
