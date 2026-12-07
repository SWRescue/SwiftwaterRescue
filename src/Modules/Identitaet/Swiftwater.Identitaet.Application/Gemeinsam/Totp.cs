using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Swiftwater.Identitaet.Application.Gemeinsam;

/// <summary>
/// Einmalcodes nach RFC 6238 (TOTP, SHA-1, 6 Stellen, 30 Sekunden), wie sie Authenticator-Apps erzeugen.
/// Erlaubt einen Schritt Abweichung der Uhr; der Aufrufer merkt sich den Schritt, damit ein Code nur einmal gilt.
/// </summary>
public static class Totp
{
    public const int Stellen = 6;
    private const int Schrittdauer = 30;
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string NeuerSchluessel() => Base32(RandomNumberGenerator.GetBytes(20));

    public static long Schritt(DateTimeOffset zeit) => zeit.ToUnixTimeSeconds() / Schrittdauer;

    /// <summary>Gibt den Zeitschritt des passenden Codes zurück, sonst null.</summary>
    public static long? Pruefen(string schluessel, string? code, DateTimeOffset jetzt)
    {
        var eingabe = new string((code ?? string.Empty).Where(char.IsDigit).ToArray());
        if (eingabe.Length != Stellen)
        {
            return null;
        }

        var geheim = AusBase32(schluessel);
        var aktuell = Schritt(jetzt);
        for (var abweichung = -1; abweichung <= 1; abweichung++)
        {
            var schritt = aktuell + abweichung;
            if (CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Code(geheim, schritt)), Encoding.ASCII.GetBytes(eingabe)))
            {
                return schritt;
            }
        }

        return null;
    }

    public static string Code(byte[] geheim, long schritt)
    {
        Span<byte> zaehler = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(zaehler, schritt);
#pragma warning disable CA5350 // SHA-1 ist für HOTP/TOTP nach RFC 4226/6238 vorgegeben und hier sicher
        var hash = HMACSHA1.HashData(geheim, zaehler);
#pragma warning restore CA5350
        var versatz = hash[^1] & 0x0F;
        var wert = (BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(versatz)) & 0x7FFFFFFF) % 1_000_000;
        return wert.ToString("D6", CultureInfo.InvariantCulture);
    }

    /// <summary>otpauth-Adresse für den QR-Code der Authenticator-App.</summary>
    public static string Uri(string aussteller, string konto, string schluessel) =>
        $"otpauth://totp/{System.Uri.EscapeDataString(aussteller)}:{System.Uri.EscapeDataString(konto)}" +
        $"?secret={schluessel}&issuer={System.Uri.EscapeDataString(aussteller)}&digits={Stellen}&period={Schrittdauer}";

    /// <summary>Zum Abtippen in Vierergruppen.</summary>
    public static string Lesbar(string schluessel) =>
        string.Join(' ', schluessel.Chunk(4).Select(teil => new string(teil)));

    public static string Base32(byte[] daten)
    {
        var text = new StringBuilder();
        for (var bit = 0; bit < daten.Length * 8; bit += 5)
        {
            var index = bit / 8;
            var wert = daten[index] << 8 | (index + 1 < daten.Length ? daten[index + 1] : 0);
            text.Append(Base32Alphabet[(wert >> (11 - bit % 8)) & 0x1F]);
        }

        return text.ToString();
    }

    public static byte[] AusBase32(string text)
    {
        var bereinigt = text.Replace(" ", string.Empty, StringComparison.Ordinal).TrimEnd('=').ToUpperInvariant();
        var ergebnis = new byte[bereinigt.Length * 5 / 8];
        var puffer = 0;
        var bits = 0;
        var position = 0;
        foreach (var zeichen in bereinigt)
        {
            var wert = Base32Alphabet.IndexOf(zeichen, StringComparison.Ordinal);
            if (wert < 0)
            {
                throw new FormatException("Ungültiges Zeichen im Base32-Text.");
            }

            puffer = (puffer << 5) | wert;
            bits += 5;
            if (bits >= 8)
            {
                bits -= 8;
                ergebnis[position++] = (byte)(puffer >> bits);
                puffer &= (1 << bits) - 1;
            }
        }

        return ergebnis;
    }
}
