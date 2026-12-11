using Swiftwater.SharedKernel;

namespace Swiftwater.Assistent.Domain;

/// <summary>Modus einer Funktion; aufsteigend geordnet, der höchste gilt (AI-04).</summary>
public enum Modus
{
    Aus = 0,
    AufAbruf = 1,
    Begleitend = 2,
}

/// <summary>Freigabe einer Funktion für eine Rolle in einem Bereich (Einsatztyp-Kennung oder «adm»).</summary>
/// <param name="Rolle"><c>u:&lt;Benutzerrolle&gt;</c> oder <c>r:&lt;Spezialrolle&gt;</c>.</param>
/// <param name="Funktion">Funktion, z. B. «sit».</param>
/// <param name="Bereich">Einsatztyp-Kennung oder «adm».</param>
/// <param name="Modus">Modus.</param>
public sealed record Freigabe(string Rolle, string Funktion, string Bereich, Modus Modus);

/// <summary>Datenschutz eines Einsatztyps (AI-05).</summary>
public sealed record Datenschutz(Guid EinsatztypId, bool NamenErsetzen, bool KoordinatenRunden)
{
    /// <summary>Ohne Eintrag gilt beides (Standard ein).</summary>
    public static Datenschutz Standard(Guid typ) => new(typ, true, true);
}

/// <summary>Einstellungen des AI-Assistenten eines Mandanten (AI-01, AI-04 bis AI-06).</summary>
public sealed class Assistenteinstellungen : Entity<Guid>, IMandantGebunden
{
    public const string OpenAi = "openai";
    public const string Anthropic = "anthropic";
    public const string AnthropicUrl = "https://api.anthropic.com";

    private List<Freigabe> _freigaben = [];
    private List<Datenschutz> _datenschutz = [];

    private Assistenteinstellungen(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Assistenteinstellungen()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public bool Aktiv { get; private set; }

    /// <summary>«openai» (Chat Completions) oder «anthropic» (Messages-API).</summary>
    public string Anbieter { get; private set; } = OpenAi;

    public string BasisUrl { get; private set; } = string.Empty;

    public string Modell { get; private set; } = string.Empty;

    /// <summary>Geschützter Schlüssel (Data Protection), leer ohne.</summary>
    public string? Schluessel { get; private set; }

    public int WartezeitS { get; private set; } = 60;

    public int Antwortlaenge { get; private set; } = 1500;

    /// <summary>0 = unbegrenzt.</summary>
    public int ProTag { get; private set; } = 200;

    /// <summary>0 = unbegrenzt.</summary>
    public int ProPersonTag { get; private set; } = 30;

    /// <summary>Gespeicherte Freigaben; leer = Standard.</summary>
    public IReadOnlyList<Freigabe> Freigaben => _freigaben;

    public IReadOnlyList<Datenschutz> Datenschutzliste => _datenschutz;

    /// <summary>Eingerichtet: Modell und bei Anthropic ein Schlüssel, sonst eine Basis-URL.</summary>
    public bool Eingerichtet =>
        !string.IsNullOrEmpty(Modell) && (Anbieter == Anthropic ? !string.IsNullOrEmpty(Schluessel) : !string.IsNullOrEmpty(BasisUrl));

    public bool Bereit => Aktiv && Eingerichtet;

    /// <summary>Basis-URL, die tatsächlich verwendet wird.</summary>
    public string Url => Anbieter == Anthropic && string.IsNullOrEmpty(BasisUrl) ? AnthropicUrl : BasisUrl;

    public static Assistenteinstellungen Neu() => new(Guid.CreateVersion7());

    public Datenschutz DatenschutzVon(Guid typ) => _datenschutz.FirstOrDefault(d => d.EinsatztypId == typ) ?? Datenschutz.Standard(typ);

    /// <summary>Ändert die Einstellungen; <paramref name="schluessel"/> null = behalten, leer = entfernen.</summary>
    public Result Aendern(
        bool aktiv, string anbieter, string? basisUrl, string? modell, string? schluessel, int wartezeitS, int antwortlaenge, int proTag, int proPersonTag)
    {
        if (anbieter is not (OpenAi or Anthropic))
        {
            return Fehler.Validierung("assistent.anbieter", "Unbekannte Schnittstelle.");
        }

        var url = (basisUrl ?? string.Empty).Trim().TrimEnd('/');
        if (url.Length > 300 || (url.Length > 0 && !UrlGueltig(url)))
        {
            return Fehler.Validierung("assistent.url", "Die Basis-URL muss mit http:// oder https:// beginnen.");
        }

        var m = (modell ?? string.Empty).Trim();
        if (m.Length > 120)
        {
            return Fehler.Validierung("assistent.modell", "Der Name des Modells ist zu lang.");
        }

        if (wartezeitS is < 5 or > 180)
        {
            return Fehler.Validierung("assistent.wartezeit", "Die Wartezeit muss zwischen 5 und 180 Sekunden liegen.");
        }

        if (antwortlaenge is < 100 or > 8000)
        {
            return Fehler.Validierung("assistent.antwortlaenge", "Die Antwortlänge muss zwischen 100 und 8000 Tokens liegen.");
        }

        if (proTag is < 0 or > 100000 || proPersonTag is < 0 or > 100000)
        {
            return Fehler.Validierung("assistent.limit", "Ungültige Grenze pro Tag.");
        }

        Aktiv = aktiv;
        Anbieter = anbieter;
        BasisUrl = url;
        Modell = m;
        if (schluessel is not null)
        {
            Schluessel = schluessel.Length == 0 ? null : schluessel;
        }

        WartezeitS = wartezeitS;
        Antwortlaenge = antwortlaenge;
        ProTag = proTag;
        ProPersonTag = proPersonTag;
        return Result.Erfolg();
    }

    /// <summary>Ersetzt Freigaben und Datenschutz; doppelte Freigaben gelten einmal, «Aus» wird nicht gespeichert.</summary>
    public Result FreigabenSetzen(IEnumerable<Freigabe> freigaben, IEnumerable<Datenschutz> datenschutz, IReadOnlyCollection<string> funktionen)
    {
        var liste = new List<Freigabe>();
        foreach (var f in freigaben)
        {
            if (!funktionen.Contains(f.Funktion) || !RolleGueltig(f.Rolle) || !BereichGueltig(f.Bereich) || !Enum.IsDefined(f.Modus))
            {
                return Fehler.Validierung("assistent.freigabe", "Ungültige Freigabe.");
            }

            if (f.Modus != Modus.Aus && !liste.Any(x => x.Rolle == f.Rolle && x.Funktion == f.Funktion && x.Bereich == f.Bereich))
            {
                liste.Add(f);
            }
        }

        if (liste.Count > 5000)
        {
            return Fehler.Validierung("assistent.freigabe", "Zu viele Freigaben.");
        }

        _freigaben = liste;
        _datenschutz = [.. datenschutz.GroupBy(d => d.EinsatztypId).Select(g => g.Last()).Where(d => !d.NamenErsetzen || !d.KoordinatenRunden)];
        return Result.Erfolg();
    }

    private static bool UrlGueltig(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp) && string.IsNullOrEmpty(u.UserInfo);

    private static bool RolleGueltig(string rolle) =>
        rolle.Length == 38 && (rolle.StartsWith("u:", StringComparison.Ordinal) || rolle.StartsWith("r:", StringComparison.Ordinal)) && Guid.TryParse(rolle.AsSpan(2), out _);

    private static bool BereichGueltig(string bereich) => bereich == Freigaberegeln.Verwaltung || Guid.TryParse(bereich, out _);
}

/// <summary>Eine Anfrage an den Anbieter, ohne Inhalt (AI-06).</summary>
public sealed class Assistentnutzung : Entity<Guid>, IMandantGebunden
{
    private Assistentnutzung(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Assistentnutzung()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid KontoId { get; private set; }

    public DateTimeOffset Zeit { get; private set; }

    public string Funktion { get; private set; } = string.Empty;

    public bool Erfolg { get; private set; }

    public int Eingabe { get; private set; }

    public int Ausgabe { get; private set; }

    public static Assistentnutzung Neu(Guid kontoId, DateTimeOffset zeit, string funktion, bool erfolg, int eingabe, int ausgabe) =>
        new(Guid.CreateVersion7()) { KontoId = kontoId, Zeit = zeit, Funktion = funktion, Erfolg = erfolg, Eingabe = eingabe, Ausgabe = ausgabe };
}

/// <summary>Eigene Wahl je Funktion im Profil; höchstens der freigegebene Modus (AI-04).</summary>
public sealed class Assistentwahl : Entity<Guid>, IMandantGebunden
{
    private Dictionary<string, Modus> _wahl = [];

    private Assistentwahl(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Assistentwahl()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid KontoId { get; private set; }

    public IReadOnlyDictionary<string, Modus> Wahl => _wahl;

    public static Assistentwahl Neu(Guid kontoId) => new(Guid.CreateVersion7()) { KontoId = kontoId };

    public void Setzen(IReadOnlyDictionary<string, Modus> wahl, IReadOnlyCollection<string> funktionen) =>
        _wahl = wahl.Where(w => funktionen.Contains(w.Key) && Enum.IsDefined(w.Value)).ToDictionary(w => w.Key, w => w.Value);
}
