using System.Security.Cryptography;
using System.Text;

namespace Swiftwater.Identitaet.Application.Gemeinsam;

/// <summary>Zufällige Token und ihre Hashes; gespeichert wird nur der Hash (KO-13).</summary>
public static class Geheimnisse
{
    /// <summary>256 Bit Zufall, URL-tauglich (Base64url ohne Auffüllung).</summary>
    public static string NeuerToken() => Base64Url(RandomNumberGenerator.GetBytes(32));

    public static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    public static string HashText(string wert) => Convert.ToHexString(Hash(wert));

    private static string Base64Url(byte[] daten) =>
        Convert.ToBase64String(daten).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
