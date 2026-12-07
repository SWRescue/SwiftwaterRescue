using System.Text.RegularExpressions;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Domain.Konten;

/// <summary>
/// Prüfung von Profilbildern (KO-11): nur PNG, JPEG, WebP oder GIF als Base64-Data-URL; der Inhalt muss zum
/// angegebenen Typ passen (Signatur der Datei). Die Oberfläche verkleinert Bilder vor dem Hochladen.
/// </summary>
public static partial class Profilbild
{
    /// <summary>Höchstlänge der Data-URL in Zeichen (rund 75 KB Bild).</summary>
    public const int MaxLaenge = 100_000;

    public static Result<string?> Pruefen(string? dataUrl)
    {
        if (string.IsNullOrWhiteSpace(dataUrl))
        {
            return Result.Erfolg<string?>(null);
        }

        if (dataUrl.Length > MaxLaenge)
        {
            return Fehler.Validierung("profilbild.zu_gross", "Das Bild ist zu gross.");
        }

        var treffer = Muster().Match(dataUrl);
        if (!treffer.Success)
        {
            return Ungueltig();
        }

        byte[] daten;
        try
        {
            daten = Convert.FromBase64String(treffer.Groups["daten"].Value);
        }
        catch (FormatException)
        {
            return Ungueltig();
        }

        var passt = treffer.Groups["typ"].Value switch
        {
            "png" => Beginnt(daten, 0, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A),
            "jpeg" => Beginnt(daten, 0, 0xFF, 0xD8, 0xFF),
            "gif" => Beginnt(daten, 0, (byte)'G', (byte)'I', (byte)'F', (byte)'8'),
            "webp" => Beginnt(daten, 0, (byte)'R', (byte)'I', (byte)'F', (byte)'F') && Beginnt(daten, 8, (byte)'W', (byte)'E', (byte)'B', (byte)'P'),
            _ => false,
        };
        return passt ? Result.Erfolg<string?>(dataUrl) : Ungueltig();
    }

    private static bool Beginnt(byte[] daten, int ab, params byte[] signatur) =>
        daten.Length >= ab + signatur.Length && daten.AsSpan(ab, signatur.Length).SequenceEqual(signatur);

    private static Fehler Ungueltig() => Fehler.Validierung("profilbild.ungueltig", "Nur PNG, JPEG, WebP oder GIF.");

    [GeneratedRegex("^data:image/(?<typ>png|jpeg|webp|gif);base64,(?<daten>[A-Za-z0-9+/]+={0,2})$")]
    private static partial Regex Muster();
}
