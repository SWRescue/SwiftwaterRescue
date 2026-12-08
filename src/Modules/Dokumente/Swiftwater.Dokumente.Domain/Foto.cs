using Swiftwater.SharedKernel;

namespace Swiftwater.Dokumente.Domain;

/// <summary>Foto mit Standort im Einsatz (FO-01); Personendaten (FO-10). Bild und Vorschau liegen in <see cref="Fotodaten"/>.</summary>
public sealed class Foto : Entity<Guid>, IMandantGebunden
{
    public const int BemerkungMax = 500;

    private Foto(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Foto()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Guid KontoId { get; private set; }

    /// <summary>Zeitpunkt der Aufnahme auf dem Gerät (FO-03).</summary>
    public DateTimeOffset Aufnahme { get; private set; }

    public DateTimeOffset Empfangen { get; private set; }

    public double? Breite { get; private set; }

    public double? Laenge { get; private set; }

    public double? Genauigkeit { get; private set; }

    /// <summary>Blickrichtung in Grad (0 = Nord).</summary>
    public double? Richtung { get; private set; }

    public string? Bemerkung { get; private set; }

    /// <summary>Bild und Vorschau in Bytes (für den Speicher je Einsatz).</summary>
    public long Groesse { get; private set; }

    public static Result<Foto> Neu(Guid einsatzId, Guid kontoId, DateTimeOffset? aufnahme, double? breite, double? laenge, double? genauigkeit, double? richtung, string? bemerkung, long groesse, DateTimeOffset jetzt)
    {
        var zeit = aufnahme ?? jetzt;
        if (zeit > jetzt.AddMinutes(5) || zeit < jetzt.AddHours(-24))
        {
            return Fehler.Validierung("fotos.zeit", "Die Aufnahme liegt mehr als 24 Stunden zurück oder in der Zukunft.");
        }

        if ((breite is null) != (laenge is null) || breite is < -90 or > 90 || laenge is < -180 or > 180 || genauigkeit is < 0 || richtung is < 0 or >= 360)
        {
            return Fehler.Validierung("fotos.standort", "Ungültiger Standort oder Blickrichtung.");
        }

        var f = new Foto(Guid.CreateVersion7())
        {
            EinsatzId = einsatzId,
            KontoId = kontoId,
            Aufnahme = zeit,
            Empfangen = jetzt,
            Breite = breite,
            Laenge = laenge,
            Genauigkeit = breite is null ? null : genauigkeit,
            Richtung = richtung,
            Groesse = groesse,
        };
        var r = f.BemerkungAendern(bemerkung);
        return r.IstErfolg ? f : r.Fehler!;
    }

    public Result BemerkungAendern(string? bemerkung)
    {
        var b = (bemerkung ?? string.Empty).Trim();
        if (b.Length > BemerkungMax)
        {
            return Fehler.Validierung("fotos.bemerkung", $"Bemerkung: höchstens {BemerkungMax} Zeichen.");
        }

        Bemerkung = b.Length == 0 ? null : b;
        return Result.Erfolg();
    }
}

/// <summary>Bild und Vorschaubild eines Fotos (nur über die API abrufbar, FO-07).</summary>
public sealed class Fotodaten : Entity<Guid>, IMandantGebunden
{
    private Fotodaten(Guid id, byte[] bild, byte[] vorschau)
        : base(id)
    {
        Bild = bild;
        Vorschau = vorschau;
    }

    // Für EF Core
    private Fotodaten()
        : this(Guid.Empty, [], [])
    {
    }

    public MandantId TenantId { get; private set; }

    public byte[] Bild { get; private set; }

    public byte[] Vorschau { get; private set; }

    public static Fotodaten Neu(Guid fotoId, byte[] bild, byte[] vorschau) => new(fotoId, bild, vorschau);
}

/// <summary>Einstellungen der Fotos (FO-08).</summary>
/// <param name="SpeicherMb">Speicher je Einsatz.</param>
/// <param name="Kante">Längste Seite in Pixeln, auf die das Gerät verkleinert.</param>
/// <param name="Qualitaet">JPEG-Qualität in Prozent.</param>
public sealed record Fotowerte(int SpeicherMb, int Kante, int Qualitaet)
{
    public static Fotowerte Standard { get; } = new(200, 1600, 75);
}

/// <summary>Einstellungen der Fotos des Mandanten.</summary>
public sealed class Fotoeinstellungen : Entity<Guid>, IMandantGebunden
{
    private Fotoeinstellungen(Guid id)
        : base(id) => Werte = Fotowerte.Standard;

    // Für EF Core
    private Fotoeinstellungen()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Fotowerte Werte { get; private set; }

    public static Fotoeinstellungen Neu() => new(Guid.CreateVersion7());

    public Result Aendern(Fotowerte w)
    {
        if (w.SpeicherMb is < 10 or > 10_000 || w.Kante is < 640 or > 4096 || w.Qualitaet is < 40 or > 95)
        {
            return Fehler.Validierung("fotos.einstellungen", "Speicher 10 bis 10000 MB, Bildgrösse 640 bis 4096 Pixel, Qualität 40 bis 95 %.");
        }

        Werte = w;
        return Result.Erfolg();
    }
}

/// <summary>
/// Normalisiert ein JPEG ohne Bildbibliothek (FO-02): EXIF, XMP, Kommentare und übrige Zusatzsegmente fallen weg,
/// die Bilddaten bleiben unverändert. Die Drehung wendet das Gerät beim Verkleinern an.
/// </summary>
public static class Jpeg
{
    /// <summary>Das bereinigte Bild oder leer, wenn es kein gültiges JPEG ist.</summary>
    public static byte[]? Bereinigen(ReadOnlySpan<byte> d)
    {
        if (d.Length < 4 || d[0] != 0xFF || d[1] != 0xD8)
        {
            return null;
        }

        var aus = new List<byte>(d.Length) { 0xFF, 0xD8 };
        var i = 2;
        while (i + 4 <= d.Length)
        {
            if (d[i] != 0xFF)
            {
                return null;
            }

            var marker = d[i + 1];
            if (marker == 0xFF)
            {
                i++;
                continue;
            }

            if (marker == 0xDA)
            {
                // Bilddaten bis zum Ende übernehmen
                aus.AddRange(d[i..]);
                return aus.ToArray();
            }

            if (marker is 0xD8 or 0xD9 or (>= 0xD0 and <= 0xD7) or 0x01)
            {
                return null;
            }

            var laenge = (d[i + 2] << 8) | d[i + 3];
            if (laenge < 2 || i + 2 + laenge > d.Length)
            {
                return null;
            }

            // APP0 (JFIF) behalten; APP1 bis APP15 (EXIF, XMP, ICC …) und Kommentare (COM) entfernen
            var weg = marker is (>= 0xE1 and <= 0xEF) or 0xFE;
            if (!weg)
            {
                aus.AddRange(d.Slice(i, 2 + laenge));
            }

            i += 2 + laenge;
        }

        return null;
    }
}
