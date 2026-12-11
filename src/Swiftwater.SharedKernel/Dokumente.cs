namespace Swiftwater.SharedKernel.Druck;

/// <summary>Datei zum Herunterladen (PDF, Word, ZIP).</summary>
public sealed record Dokumentdatei(byte[] Daten, string Inhaltstyp, string Dateiname);

/// <summary>Baustein eines Dokuments; Reihenfolge = Reihenfolge im Dokument.</summary>
public abstract record Dokumentblock;

/// <summary>Überschrift; Ebene 1 oder 2.</summary>
public sealed record Ueberschrift(string Text, int Ebene = 1) : Dokumentblock;

/// <summary>Absatz; Zeilenumbrüche bleiben erhalten. <paramref name="Klein"/> für Hinweise.</summary>
public sealed record Absatz(string Text, bool Klein = false) : Dokumentblock;

/// <summary>Tabelle mit optionalem Kopf; leere Zellen erlaubt.</summary>
public sealed record Tabelle(IReadOnlyList<string>? Kopf, IReadOnlyList<IReadOnlyList<string>> Zeilen) : Dokumentblock;

/// <summary>Bild (PNG oder JPEG) mit Grösse in Pixeln und Beschriftung.</summary>
public sealed record Bild(byte[] Daten, string Typ, int Breite, int Hoehe, string? Beschriftung) : Dokumentblock;

/// <summary>Art eines Elements der Skizze.</summary>
public enum Skizzenart
{
    /// <summary>Linienzug.</summary>
    Linie,

    /// <summary>Geschlossener Linienzug (Bereich).</summary>
    Bereich,

    /// <summary>Punkt mit optionaler Beschriftung.</summary>
    Punkt,
}

/// <summary>Element einer Skizze; Punkte als [x, y] von 0 bis 1 (links oben = 0, 0).</summary>
/// <param name="Art">Linie, Bereich oder Punkt.</param>
/// <param name="Punkte">Normierte Punkte.</param>
/// <param name="Farbe">#rrggbb.</param>
/// <param name="Text">Beschriftung (nur Punkte).</param>
/// <param name="Staerke">Linienstärke in pt bzw. Grösse des Punkts.</param>
public sealed record Skizzenelement(Skizzenart Art, IReadOnlyList<double[]> Punkte, string Farbe, string? Text = null, double Staerke = 1);

/// <summary>
/// Vektorskizze ohne Kartenkacheln, z. B. die Lage im Lagebild (LO-21): Elemente, Massstab, Nordpfeil und Legende.
/// Im Word-Dokument steht stattdessen <paramref name="Ersatz"/>.
/// </summary>
/// <param name="Seitenverhaeltnis">Höhe durch Breite.</param>
/// <param name="Elemente">Zeichnung in Reihenfolge.</param>
/// <param name="Massstab">Beschriftung des Massstabsbalkens, z. B. «500 m».</param>
/// <param name="MassstabAnteil">Länge des Balkens als Anteil der Breite.</param>
/// <param name="Legende">Farbe und Text je Eintrag.</param>
/// <param name="Ersatz">Text für Word.</param>
public sealed record Skizze(
    double Seitenverhaeltnis,
    IReadOnlyList<Skizzenelement> Elemente,
    string? Massstab,
    double MassstabAnteil,
    IReadOnlyList<(string Farbe, string Text)> Legende,
    string Ersatz) : Dokumentblock;

/// <summary>Einfaches Dokument für PDF und Word: Titel, Untertitel, Logo oben rechts, Blöcke, Fusszeile mit Seitenzahl.</summary>
public sealed record Dokument(string Titel, IReadOnlyList<string> Untertitel, Bild? Logo, IReadOnlyList<Dokumentblock> Bloecke, string Fusszeile);

/// <summary>Schreibt Dokumente als PDF oder Word (.docx); umgesetzt in der gemeinsamen Infrastruktur.</summary>
public interface IDokumentSchreiber
{
    byte[] Pdf(Dokument dokument);

    byte[] Docx(Dokument dokument);
}

/// <summary>
/// Übersetzte Texte der Oberfläche (dieselben Wörterbücher wie im Web) für Dokumente des Servers.
/// Unbekannte Sprachen fallen auf Deutsch zurück, unbekannte Schlüssel auf den Schlüssel.
/// </summary>
public interface ITexte
{
    string Text(string sprache, string schluessel, IReadOnlyDictionary<string, string>? werte = null);
}

/// <summary>Prüft Bilder für Dokumente: nur PNG und JPEG; liefert Typ und Grösse.</summary>
public static class Bildpruefung
{
    /// <summary>Typ («png» oder «jpeg») und Grösse in Pixeln, sonst null.</summary>
    public static (string Typ, int Breite, int Hoehe)? Lesen(byte[] d)
    {
        if (d.Length > 24 && d[0] == 0x89 && d[1] == 0x50 && d[2] == 0x4E && d[3] == 0x47)
        {
            int Gross(int i) => (d[i] << 24) | (d[i + 1] << 16) | (d[i + 2] << 8) | d[i + 3];
            var b = Gross(16);
            var h = Gross(20);
            return b > 0 && h > 0 ? ("png", b, h) : null;
        }

        if (d.Length > 4 && d[0] == 0xFF && d[1] == 0xD8)
        {
            var i = 2;
            while (i + 9 < d.Length)
            {
                if (d[i] != 0xFF)
                {
                    return null;
                }

                var marke = d[i + 1];
                var laenge = (d[i + 2] << 8) | d[i + 3];
                // SOF0–SOF15 ausser DHT (C4), JPG (C8) und DAC (CC)
                if (marke is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
                {
                    var h = (d[i + 5] << 8) | d[i + 6];
                    var b = (d[i + 7] << 8) | d[i + 8];
                    return b > 0 && h > 0 ? ("jpeg", b, h) : null;
                }

                i += 2 + laenge;
            }
        }

        return null;
    }

    /// <summary>Data-URL (PNG oder JPEG) in ein Bild umwandeln; null, wenn ungültig.</summary>
    public static Bild? AusDataUrl(string? url, string? beschriftung = null)
    {
        if (url is null || !url.StartsWith("data:image/", StringComparison.Ordinal))
        {
            return null;
        }

        var k = url.IndexOf(";base64,", StringComparison.Ordinal);
        if (k < 0)
        {
            return null;
        }

        try
        {
            var daten = Convert.FromBase64String(url[(k + 8)..]);
            return Lesen(daten) is { } b ? new Bild(daten, b.Typ, b.Breite, b.Hoehe, beschriftung) : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
