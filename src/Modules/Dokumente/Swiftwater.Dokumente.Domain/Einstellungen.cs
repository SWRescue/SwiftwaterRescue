using System.Text;
using Swiftwater.SharedKernel;

namespace Swiftwater.Dokumente.Domain;

/// <summary>Ein Dateityp aus dem Katalog (DO-10).</summary>
/// <param name="Code">Kennung.</param>
/// <param name="Endungen">Erlaubte Endungen.</param>
/// <param name="Anzeigen">Wird in der App angezeigt (sonst nur heruntergeladen).</param>
public sealed record Dateityp(string Code, IReadOnlyList<string> Endungen, bool Anzeigen);

/// <summary>Katalog der Dateitypen und Prüfung des Inhalts (DO-10): ausführbare und aktive Dateien nie.</summary>
public static class Dateipruefung
{
    public static IReadOnlyList<Dateityp> Katalog { get; } =
    [
        new("pdf", ["pdf"], true),
        new("bild", ["jpg", "jpeg", "png", "gif", "webp"], true),
        new("office", ["docx", "xlsx", "pptx"], false),
        new("opendocument", ["odt", "ods", "odp"], false),
        new("text", ["txt", "csv", "md"], false),
        new("geo", ["gpx", "kml"], false),
        new("video", ["mp4", "mov"], false),
    ];

    /// <summary>Endungen, die nie erlaubt sind (ausführbar oder im Browser aktiv).</summary>
    public static IReadOnlySet<string> Verboten { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "exe", "dll", "bat", "cmd", "com", "msi", "msix", "ps1", "psm1", "sh", "bash", "js", "mjs", "cjs", "vbs", "vbe", "wsf", "jar",
        "html", "htm", "xhtml", "shtml", "svg", "svgz", "xml", "xsl", "xslt", "php", "phtml", "asp", "aspx", "jsp", "py", "pl", "rb",
        "scr", "lnk", "hta", "apk", "app", "dmg", "iso", "reg", "cpl", "msc", "pif", "gadget", "appx", "deb", "rpm", "swf",
    };

    /// <summary>Endung in Kleinbuchstaben ohne Punkt.</summary>
    public static string Endung(string dateiname)
    {
        var i = dateiname.LastIndexOf('.');
        return i < 0 ? string.Empty : dateiname[(i + 1)..].ToLowerInvariant();
    }

    /// <summary>Sicherer Dateiname (ohne Pfad und Steuerzeichen).</summary>
    public static string Dateiname(string? name)
    {
        var n = Path.GetFileName((name ?? string.Empty).Replace('\\', '/')).Trim();
        n = new string([.. n.Where(c => !char.IsControl(c) && c is not ('"' or '/' or ':' or '*' or '?' or '<' or '>' or '|'))]);
        return n.Length is 0 ? "datei" : n.Length > 150 ? n[^150..] : n;
    }

    /// <summary>Prüft Endung und Inhalt; gibt den Inhaltstyp für die Auslieferung zurück.</summary>
    public static Result<string> Pruefen(string dateiname, ReadOnlySpan<byte> daten, IReadOnlyList<string> typen, IReadOnlyList<string> freieEndungen)
    {
        var endung = Endung(dateiname);
        if (endung.Length == 0 || Verboten.Contains(endung) || Ausfuehrbar(daten))
        {
            return Fehler.Validierung("dokumente.dateityp", "Dieser Dateityp ist nicht erlaubt.");
        }

        var typ = Katalog.FirstOrDefault(t => t.Endungen.Contains(endung));
        if (typ is not null && typen.Contains(typ.Code))
        {
            return InhaltPasst(endung, daten) is { } inhaltstyp
                ? inhaltstyp
                : Fehler.Validierung("dokumente.inhalt_passt_nicht", "Der Inhalt passt nicht zur Endung der Datei.");
        }

        if (freieEndungen.Contains(endung, StringComparer.OrdinalIgnoreCase) && !Aktiv(daten))
        {
            return "application/octet-stream";
        }

        return Fehler.Validierung("dokumente.dateityp", "Dieser Dateityp ist nicht erlaubt.");
    }

    /// <summary>Der Typ wird in der App angezeigt (Bild, PDF), sonst heruntergeladen.</summary>
    public static bool Anzeigen(string inhaltstyp) => inhaltstyp is "application/pdf" || inhaltstyp.StartsWith("image/", StringComparison.Ordinal);

    private static string? InhaltPasst(string endung, ReadOnlySpan<byte> d) => endung switch
    {
        "pdf" => d.StartsWith("%PDF-"u8) ? "application/pdf" : null,
        "jpg" or "jpeg" => d.Length > 3 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF ? "image/jpeg" : null,
        "png" => d.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) ? "image/png" : null,
        "gif" => d.StartsWith("GIF87a"u8) || d.StartsWith("GIF89a"u8) ? "image/gif" : null,
        "webp" => d.Length > 12 && d.StartsWith("RIFF"u8) && d[8..12].SequenceEqual("WEBP"u8) ? "image/webp" : null,
        "docx" => Zip(d) ? "application/vnd.openxmlformats-officedocument.wordprocessingml.document" : null,
        "xlsx" => Zip(d) ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : null,
        "pptx" => Zip(d) ? "application/vnd.openxmlformats-officedocument.presentationml.presentation" : null,
        "odt" => Zip(d) ? "application/vnd.oasis.opendocument.text" : null,
        "ods" => Zip(d) ? "application/vnd.oasis.opendocument.spreadsheet" : null,
        "odp" => Zip(d) ? "application/vnd.oasis.opendocument.presentation" : null,
        "txt" or "md" => Text(d) && !Aktiv(d) ? "text/plain" : null,
        "csv" => Text(d) && !Aktiv(d) ? "text/csv" : null,
        "gpx" => Text(d) && Enthaelt(d, "<gpx") && !Aktiv(d) ? "application/gpx+xml" : null,
        "kml" => Text(d) && Enthaelt(d, "<kml") && !Aktiv(d) ? "application/vnd.google-earth.kml+xml" : null,
        "mp4" => d.Length > 12 && d[4..8].SequenceEqual("ftyp"u8) ? "video/mp4" : null,
        "mov" => d.Length > 12 && d[4..8].SequenceEqual("ftyp"u8) ? "video/quicktime" : null,
        _ => null,
    };

    private static bool Zip(ReadOnlySpan<byte> d) => d.StartsWith((ReadOnlySpan<byte>)[0x50, 0x4B, 0x03, 0x04]);

    private static bool Ausfuehrbar(ReadOnlySpan<byte> d) =>
        d.StartsWith("MZ"u8) || d.StartsWith((ReadOnlySpan<byte>)[0x7F, 0x45, 0x4C, 0x46]) || d.StartsWith("#!"u8)
        || d.StartsWith((ReadOnlySpan<byte>)[0xCA, 0xFE, 0xBA, 0xBE]) || d.StartsWith((ReadOnlySpan<byte>)[0xCF, 0xFA, 0xED, 0xFE]);

    /// <summary>Inhalt, den ein Browser als Seite oder Skript ausführen könnte.</summary>
    private static bool Aktiv(ReadOnlySpan<byte> d) =>
        Enthaelt(d, "<script") || Enthaelt(d, "<html") || Enthaelt(d, "<svg") || Enthaelt(d, "<!doctype html") || Enthaelt(d, "<iframe") || Enthaelt(d, "javascript:");

    private static bool Text(ReadOnlySpan<byte> d)
    {
        var anfang = d[..Math.Min(d.Length, 65536)];
        if (anfang.Contains((byte)0))
        {
            return false;
        }

        try
        {
            _ = new UTF8Encoding(false, true).GetCharCount(anfang[..Utf8Grenze(anfang)]);
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }

    /// <summary>Länge ohne angeschnittenes Zeichen am Ende.</summary>
    private static int Utf8Grenze(ReadOnlySpan<byte> d)
    {
        var n = d.Length;
        for (var i = 1; i <= Math.Min(3, n); i++)
        {
            var b = d[n - i];
            if ((b & 0xC0) == 0xC0)
            {
                var noetig = (b & 0xE0) == 0xC0 ? 2 : (b & 0xF0) == 0xE0 ? 3 : 4;
                return noetig > i ? n - i : n;
            }

            if ((b & 0x80) == 0)
            {
                return n;
            }
        }

        return n;
    }

    private static bool Enthaelt(ReadOnlySpan<byte> d, string muster)
    {
        var text = Encoding.Latin1.GetString(d[..Math.Min(d.Length, 1 << 20)]);
        return text.Contains(muster, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>Einstellungen der Ablage (DO-08, DO-09, DO-10, DO-11).</summary>
/// <param name="Dateitypen">Eingeschaltete Typen aus dem Katalog.</param>
/// <param name="Endungen">Freie Endungen (nur zum Herunterladen).</param>
/// <param name="DateiMb">Höchstgrösse je Datei.</param>
/// <param name="SpeicherMb">Speicher insgesamt.</param>
/// <param name="Versionen">Aufbewahrte Versionen je Datei.</param>
/// <param name="OfflineMb">Höchstgrösse des Offline-Stands je Gerät.</param>
/// <param name="NurTeilbare">An Externe nur Einträge aus «mit Externen teilbaren» Ordnern.</param>
/// <param name="ExternHerunterladen">Vorgabe: Externe dürfen herunterladen.</param>
/// <param name="ExternProStunde">Vorgabe: Abrufe je Stunde.</param>
/// <param name="Abschnitte">Abschnitte des Fensters «Dokumente» in dieser Reihenfolge.</param>
/// <param name="PersonenOrdnen">Personen ordnen die Abschnitte für sich.</param>
public sealed record Ablagewerte(
    IReadOnlyList<string> Dateitypen,
    IReadOnlyList<string> Endungen,
    int DateiMb,
    int SpeicherMb,
    int Versionen,
    int OfflineMb,
    bool NurTeilbare,
    bool ExternHerunterladen,
    int ExternProStunde,
    IReadOnlyList<string> Abschnitte,
    bool PersonenOrdnen)
{
    /// <summary>Obergrenze der einstellbaren Dateigrösse; der Server liest Uploads bis zu dieser Grösse.</summary>
    public const int DateiMbMax = 100;

    public static IReadOnlyList<string> AlleAbschnitte { get; } = ["bestaetigen", "favoriten", "standorte", "einsatz", "zuletzt", "neu", "ordner"];

    public static Ablagewerte Standard { get; } = new(
        ["pdf", "bild", "office", "opendocument", "text", "geo"], [], 25, 2000, 5, 200, true, true, 60, AlleAbschnitte, true);
}

/// <summary>Einstellungen der Ablage des Mandanten.</summary>
public sealed class Ablageeinstellungen : Entity<Guid>, IMandantGebunden
{
    private Ablageeinstellungen(Guid id)
        : base(id) => Werte = Ablagewerte.Standard;

    // Für EF Core
    private Ablageeinstellungen()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Ablagewerte Werte { get; private set; }

    public static Ablageeinstellungen Neu() => new(Guid.CreateVersion7());

    public Result Aendern(Ablagewerte w)
    {
        if (w.Dateitypen.Any(t => Dateipruefung.Katalog.All(k => k.Code != t)))
        {
            return Fehler.Validierung("dokumente.dateitypen", "Unbekannter Dateityp.");
        }

        var endungen = w.Endungen.Select(e => e.Trim().TrimStart('.').ToLowerInvariant()).Where(e => e.Length > 0).Distinct().ToList();
        if (endungen.Any(e => e.Length > 10 || !e.All(char.IsAsciiLetterOrDigit) || Dateipruefung.Verboten.Contains(e)))
        {
            return Fehler.Validierung("dokumente.endungen", "Diese Endung ist nicht erlaubt (ausführbar oder aktiv).");
        }

        if (w.DateiMb is < 1 or > Ablagewerte.DateiMbMax || w.SpeicherMb is < 10 or > 100_000 || w.Versionen is < 1 or > 50 || w.OfflineMb is < 0 or > 5000
            || w.ExternProStunde is < 1 or > 1000 || w.DateiMb > w.SpeicherMb)
        {
            return Fehler.Validierung("dokumente.grenzen", "Grenzen ausserhalb des erlaubten Bereichs.");
        }

        if (w.Abschnitte.Any(a => !Ablagewerte.AlleAbschnitte.Contains(a)))
        {
            return Fehler.Validierung("dokumente.abschnitte", "Unbekannter Abschnitt.");
        }

        Werte = w with { Dateitypen = [.. w.Dateitypen.Distinct()], Endungen = endungen, Abschnitte = [.. w.Abschnitte.Distinct()] };
        return Result.Erfolg();
    }
}
