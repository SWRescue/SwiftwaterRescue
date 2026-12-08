using Swiftwater.SharedKernel;

namespace Swiftwater.Dokumente.Domain;

/// <summary>Wer einen Eintrag bestätigen muss und bis wann (DO-06).</summary>
/// <param name="Pflicht">keine, alle (alle Lesenden) oder zielgruppe.</param>
/// <param name="Zielgruppe">Einsatzgruppen bzw. Benutzerrollen bei «zielgruppe».</param>
/// <param name="FristTage">Frist in Tagen ab Freigabe bzw. neuer Version; leer = ohne Frist.</param>
/// <param name="NurWesentlich">Neue Versionen verlangen nur bei wesentlichen Änderungen eine neue Bestätigung.</param>
public sealed record Bestaetigung(string Pflicht, Zugriff Zielgruppe, int? FristTage, bool NurWesentlich)
{
    public const string Keine = "keine";
    public const string Alle = "alle";
    public const string Zielgruppen = "zielgruppe";

    public static readonly Bestaetigung Ohne = new(Keine, Zugriff.Niemand, null, false);

    public bool Aktiv => Pflicht != Keine;
}

/// <summary>Angaben eines Eintrags (DO-02, DO-04, DO-08).</summary>
/// <param name="Titel">Titel.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="Schlagwoerter">Schlagwörter.</param>
/// <param name="UeberpruefenBis">Datum der nächsten Überprüfung.</param>
/// <param name="Aktiv">Aktiv; deaktivierte sieht nur die Redaktion.</param>
/// <param name="Einsatztypen">Einsatztypen («Für diesen Einsatz»).</param>
/// <param name="Standorte">Feste Standorte.</param>
/// <param name="Inhalt">Text einer Seite (Markdown).</param>
/// <param name="Url">Adresse eines Links.</param>
/// <param name="Offline">Von der Redaktion für alle Geräte offline bestimmt.</param>
/// <param name="Bestaetigung">Lesebestätigung.</param>
public sealed record Eintragswerte(
    string? Titel,
    string? Beschreibung,
    IReadOnlyList<string> Schlagwoerter,
    DateOnly? UeberpruefenBis,
    bool Aktiv,
    IReadOnlyList<Guid> Einsatztypen,
    IReadOnlyList<Guid> Standorte,
    string? Inhalt,
    string? Url,
    bool Offline,
    Bestaetigung Bestaetigung);

/// <summary>Ein Eintrag der Ablage: Datei mit Versionen, Seite oder Link (DO-02).</summary>
public sealed class Dokument : Entity<Guid>, IMandantGebunden
{
    public const string Datei = "datei";
    public const string Seite = "seite";
    public const string Link = "link";
    public const int TitelMax = 150;
    public const int BeschreibungMax = 2000;
    public const int InhaltMax = 200_000;
    public const int UrlMax = 2000;

    private List<string> _schlagwoerter = [];
    private List<Guid> _einsatztypen = [];
    private List<Guid> _standorte = [];

    private Dokument(Guid id)
        : base(id)
    {
        Art = Datei;
        Titel = string.Empty;
        Beschreibung = string.Empty;
        Bestaetigung = Bestaetigung.Ohne;
    }

    // Für EF Core
    private Dokument()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid OrdnerId { get; private set; }

    public string Art { get; private set; }

    public string Titel { get; private set; }

    public string Beschreibung { get; private set; }

    public IReadOnlyList<string> Schlagwoerter => _schlagwoerter;

    public DateOnly? UeberpruefenBis { get; private set; }

    public bool Aktiv { get; private set; } = true;

    public IReadOnlyList<Guid> Einsatztypen => _einsatztypen;

    public IReadOnlyList<Guid> Standorte => _standorte;

    public string? Inhalt { get; private set; }

    public string? Url { get; private set; }

    public bool Offline { get; private set; }

    /// <summary>Laufende Version (Dateien und Seiten).</summary>
    public int Version { get; private set; }

    public Bestaetigung Bestaetigung { get; private set; }

    /// <summary>Version, ab der eine Bestätigung gilt.</summary>
    public int BestaetigungsVersion { get; private set; }

    /// <summary>Beginn der Frist zur Bestätigung.</summary>
    public DateTimeOffset? BestaetigungSeit { get; private set; }

    public DateTimeOffset Erstellt { get; private set; }

    public DateTimeOffset Geaendert { get; private set; }

    public Guid? GeaendertVon { get; private set; }

    /// <summary>Frist der Bestätigung oder leer.</summary>
    public DateTimeOffset? Frist => Bestaetigung.FristTage is { } t && BestaetigungSeit is { } s ? s.AddDays(t) : null;

    public static Result<Dokument> Neu(Guid ordnerId, string art, Eintragswerte w, Guid von, DateTimeOffset jetzt)
    {
        if (art is not (Datei or Seite or Link))
        {
            return Fehler.Validierung("dokumente.art", "Art des Eintrags: Datei, Seite oder Link.");
        }

        var d = new Dokument(Guid.CreateVersion7()) { OrdnerId = ordnerId, Art = art, Erstellt = jetzt, Version = art == Link ? 0 : 1 };
        var r = d.Aendern(w, true, von, jetzt);
        return r.IstErfolg ? d : r.Fehler!;
    }

    /// <summary>Angaben ändern; bei einer Seite mit neuem Text entsteht eine neue Version.</summary>
    public Result Aendern(Eintragswerte w, bool wesentlich, Guid von, DateTimeOffset jetzt)
    {
        var titel = (w.Titel ?? string.Empty).Trim();
        if (titel.Length is 0 or > TitelMax)
        {
            return Fehler.Validierung("dokumente.titel", $"Titel: 1 bis {TitelMax} Zeichen.");
        }

        var beschreibung = (w.Beschreibung ?? string.Empty).Trim();
        if (beschreibung.Length > BeschreibungMax)
        {
            return Fehler.Validierung("dokumente.beschreibung", $"Beschreibung: höchstens {BeschreibungMax} Zeichen.");
        }

        var woerter = w.Schlagwoerter.Select(s => s.Trim()).Where(s => s.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (woerter.Count > 20 || woerter.Any(s => s.Length > 40))
        {
            return Fehler.Validierung("dokumente.schlagwoerter", "Höchstens 20 Schlagwörter mit je 40 Zeichen.");
        }

        string? url = null;
        if (Art == Link)
        {
            url = (w.Url ?? string.Empty).Trim();
            if (url.Length > UrlMax || !Uri.TryCreate(url, UriKind.Absolute, out var u) || (u.Scheme != Uri.UriSchemeHttps && u.Scheme != Uri.UriSchemeHttp))
            {
                return Fehler.Validierung("dokumente.url", "Der Link braucht eine Adresse mit http oder https.");
            }
        }

        string? inhalt = null;
        if (Art == Seite)
        {
            inhalt = w.Inhalt ?? string.Empty;
            if (inhalt.Length > InhaltMax)
            {
                return Fehler.Validierung("dokumente.inhalt", "Der Text der Seite ist zu lang.");
            }
        }

        var b = w.Bestaetigung;
        if (b.Pflicht is not (Bestaetigung.Keine or Bestaetigung.Alle or Bestaetigung.Zielgruppen)
            || (b.Pflicht == Bestaetigung.Zielgruppen && b.Zielgruppe.Leer)
            || b.FristTage is < 1 or > 365)
        {
            return Fehler.Validierung("dokumente.bestaetigung", "Lesebestätigung: Zielgruppe wählen, Frist 1 bis 365 Tage.");
        }

        var neuerText = Art == Seite && Inhalt is not null && inhalt != Inhalt;
        var bestaetigungNeu = b.Aktiv && (!Bestaetigung.Aktiv || BestaetigungSeit is null);
        Titel = titel;
        Beschreibung = beschreibung;
        _schlagwoerter = woerter;
        UeberpruefenBis = w.UeberpruefenBis;
        Aktiv = w.Aktiv;
        _einsatztypen = [.. w.Einsatztypen.Distinct()];
        _standorte = [.. w.Standorte.Distinct()];
        Inhalt = inhalt;
        Url = url;
        Offline = w.Offline;
        Bestaetigung = b with { Zielgruppe = b.Zielgruppe.Bereinigt() };
        Geaendert = jetzt;
        GeaendertVon = von;
        if (neuerText)
        {
            NeueVersion(wesentlich, von, jetzt);
        }
        else if (bestaetigungNeu)
        {
            BestaetigungsVersion = Version;
            BestaetigungSeit = jetzt;
        }

        return Result.Erfolg();
    }

    /// <summary>Neue Version (Datei hochgeladen oder Text der Seite geändert); verlangt je nach Einstellung eine neue Bestätigung.</summary>
    public void NeueVersion(bool wesentlich, Guid von, DateTimeOffset jetzt)
    {
        Version++;
        Geaendert = jetzt;
        GeaendertVon = von;
        if (Bestaetigung.Aktiv && (wesentlich || !Bestaetigung.NurWesentlich))
        {
            BestaetigungsVersion = Version;
            BestaetigungSeit = jetzt;
        }
    }

    /// <summary>Eine frühere Version wird wieder die laufende (als neue Nummer).</summary>
    public void Wiederhergestellt(Guid von, DateTimeOffset jetzt) => NeueVersion(true, von, jetzt);

    public void Verschieben(Guid ordnerId) => OrdnerId = ordnerId;

    /// <summary>Muss die Person bestätigen (sofern sie den Eintrag lesen darf)?</summary>
    public bool Pflichtig(Leser p) => Bestaetigung.Pflicht switch
    {
        Bestaetigung.Alle => true,
        Bestaetigung.Zielgruppen => Bestaetigung.Zielgruppe.Trifft(p),
        _ => false,
    };

    /// <summary>Gilt eine Bestätigung der genannten Version als aktuell?</summary>
    public bool Bestaetigt(int? version) => version is { } v && v >= BestaetigungsVersion;
}

/// <summary>Eine Version einer Datei (DO-02); Inhalt in <see cref="Dateiinhalt"/>, ausgelesener Text in <see cref="Dateitext"/>.</summary>
public sealed class Dateiversion : Entity<Guid>, IMandantGebunden
{
    private Dateiversion(Guid id)
        : base(id)
    {
        Dateiname = string.Empty;
        Inhaltstyp = string.Empty;
    }

    // Für EF Core
    private Dateiversion()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid DokumentId { get; private set; }

    public int Nummer { get; private set; }

    public string Dateiname { get; private set; }

    public string Inhaltstyp { get; private set; }

    public long Groesse { get; private set; }

    public bool Wesentlich { get; private set; }

    public DateTimeOffset Erstellt { get; private set; }

    public Guid? Von { get; private set; }

    public static Dateiversion Neu(Guid dokumentId, int nummer, string dateiname, string inhaltstyp, long groesse, bool wesentlich, Guid? von, DateTimeOffset jetzt) =>
        new(Guid.CreateVersion7())
        {
            DokumentId = dokumentId,
            Nummer = nummer,
            Dateiname = dateiname,
            Inhaltstyp = inhaltstyp,
            Groesse = groesse,
            Wesentlich = wesentlich,
            Von = von,
            Erstellt = jetzt,
        };
}

/// <summary>Ausgelesener Text einer Version für die Suche (DO-05); Seiten getrennt durch einen Seitenvorschub.</summary>
public sealed class Dateitext : Entity<Guid>, IMandantGebunden
{
    public const char Seitenwechsel = '\f';
    public const int TextMax = 2_000_000;

    private Dateitext(Guid id)
        : base(id) => Text = string.Empty;

    // Für EF Core
    private Dateitext()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid DokumentId { get; private set; }

    public string Text { get; private set; }

    public static Dateitext Neu(Guid versionId, Guid dokumentId, IReadOnlyList<string> seiten)
    {
        var text = string.Join(Seitenwechsel, seiten.Select(s => s.Replace(Seitenwechsel, ' ')));
        return new Dateitext(versionId) { DokumentId = dokumentId, Text = text.Length > TextMax ? text[..TextMax] : text };
    }

    /// <summary>Erste Fundstelle mit Seitenzahl (ab 1) und Ausschnitt.</summary>
    public (int Seite, string Ausschnitt)? Finden(string begriff)
    {
        var i = Text.IndexOf(begriff, StringComparison.CurrentCultureIgnoreCase);
        if (i < 0)
        {
            return null;
        }

        var seite = 1 + Text.AsSpan(0, i).Count(Seitenwechsel);
        return (seite, Suche.Ausschnitt(Text, i, begriff.Length));
    }
}

/// <summary>Hilfen der Suche.</summary>
public static class Suche
{
    /// <summary>Text um eine Fundstelle, auf eine Zeile gebracht.</summary>
    public static string Ausschnitt(string text, int start, int laenge)
    {
        var von = Math.Max(0, start - 60);
        var bis = Math.Min(text.Length, start + laenge + 60);
        var a = string.Join(' ', text[von..bis].Split([' ', '\n', '\r', '\t', Dateitext.Seitenwechsel], StringSplitOptions.RemoveEmptyEntries));
        return (von > 0 ? "…" : string.Empty) + a + (bis < text.Length ? "…" : string.Empty);
    }
}

/// <summary>Inhalt einer Datei (Version oder Vorschlag), getrennt von den Angaben.</summary>
public sealed class Dateiinhalt : Entity<Guid>, IMandantGebunden
{
    private Dateiinhalt(Guid id, byte[] daten)
        : base(id) => Daten = daten;

    // Für EF Core
    private Dateiinhalt()
        : this(Guid.Empty, [])
    {
    }

    public MandantId TenantId { get; private set; }

    public byte[] Daten { get; private set; }

    public static Dateiinhalt Neu(Guid id, byte[] daten) => new(id, daten);
}

/// <summary>Lesebestätigung einer Person (DO-06); Personendaten.</summary>
public sealed class Lesebestaetigung : Entity<Guid>, IMandantGebunden
{
    private Lesebestaetigung(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Lesebestaetigung()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid DokumentId { get; private set; }

    public Guid KontoId { get; private set; }

    public int Version { get; private set; }

    public DateTimeOffset Zeit { get; private set; }

    /// <summary>Letzte Erinnerung per Push.</summary>
    public DateTimeOffset? Erinnert { get; private set; }

    public static Lesebestaetigung Neu(Guid dokumentId, Guid kontoId) =>
        new(Guid.CreateVersion7()) { DokumentId = dokumentId, KontoId = kontoId, Version = -1 };

    public void Bestaetigen(int version, DateTimeOffset jetzt)
    {
        Version = version;
        Zeit = jetzt;
    }

    public void Erinnern(DateTimeOffset jetzt) => Erinnert = jetzt;
}

/// <summary>Favorit oder zuletzt geöffneter Eintrag einer Person (DO-08, DO-09).</summary>
public sealed class Merkeintrag : Entity<Guid>, IMandantGebunden
{
    public const string Favorit = "favorit";
    public const string Geoeffnet = "geoeffnet";

    private Merkeintrag(Guid id)
        : base(id) => Art = Favorit;

    // Für EF Core
    private Merkeintrag()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid KontoId { get; private set; }

    public Guid DokumentId { get; private set; }

    public string Art { get; private set; }

    public DateTimeOffset Zeit { get; private set; }

    public static Merkeintrag Neu(Guid kontoId, Guid dokumentId, string art, DateTimeOffset jetzt) =>
        new(Guid.CreateVersion7()) { KontoId = kontoId, DokumentId = dokumentId, Art = art, Zeit = jetzt };

    public void Erneut(DateTimeOffset jetzt) => Zeit = jetzt;
}
