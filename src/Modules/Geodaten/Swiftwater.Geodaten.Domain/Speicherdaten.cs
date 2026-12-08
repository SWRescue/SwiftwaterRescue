using Swiftwater.SharedKernel;

namespace Swiftwater.Geodaten.Domain;

/// <summary>Quelle von Geodaten.</summary>
public enum Quelle
{
    PostGis,
    PostGisApi,
    Overpass,
}

/// <summary>Herkunft eines Abfrageergebnisses in der Statistik: vom Server oder direkt vom Gerät (Rückfall).</summary>
public enum Herkunft
{
    Server,
    Geraet,
}

/// <summary>Zwischengespeichertes Gewässernetz eines Ausschnitts (Wege als JSON).</summary>
[Mandantenuebergreifend("OpenStreetMap-Daten, für alle Organisationen gleich")]
public sealed class Netzeintrag : Entity<string>
{
    private Netzeintrag(string id, string inhalt, Quelle? quelle, DateTimeOffset zeit)
        : base(id)
    {
        Inhalt = inhalt;
        Quelle = quelle;
        Zeit = zeit;
    }

    public string Inhalt { get; private set; }

    /// <summary>Quelle oder null, wenn das Gerät das Netz geliefert hat.</summary>
    public Quelle? Quelle { get; private set; }

    public DateTimeOffset Zeit { get; private set; }

    public static Netzeintrag Anlegen(string schluessel, string inhalt, Quelle? quelle, DateTimeOffset jetzt) => new(schluessel, inhalt, quelle, jetzt);

    public void Ersetzen(string inhalt, Quelle? quelle, DateTimeOffset jetzt)
    {
        Inhalt = inhalt;
        Quelle = quelle;
        Zeit = jetzt;
    }
}

/// <summary>Objekte am Gewässer einer Kachel von 0,1 Grad (JSON).</summary>
[Mandantenuebergreifend("OpenStreetMap-Daten, für alle Organisationen gleich")]
public sealed class Objektkachel : Entity<string>
{
    private Objektkachel(string id, int x, int y, string inhalt, Quelle quelle, DateTimeOffset zeit)
        : base(id)
    {
        X = x;
        Y = y;
        Inhalt = inhalt;
        Quelle = quelle;
        Zeit = zeit;
    }

    public int X { get; private set; }

    public int Y { get; private set; }

    public string Inhalt { get; private set; }

    public Quelle Quelle { get; private set; }

    public DateTimeOffset Zeit { get; private set; }

    public static string Schluessel(int x, int y) => FormattableString.Invariant($"{x}_{y}");

    public static Objektkachel Anlegen(int x, int y, string inhalt, Quelle quelle, DateTimeOffset jetzt) => new(Schluessel(x, y), x, y, inhalt, quelle, jetzt);

    public void Ersetzen(string inhalt, Quelle quelle, DateTimeOffset jetzt)
    {
        Inhalt = inhalt;
        Quelle = quelle;
        Zeit = jetzt;
    }
}

/// <summary>Verwendung einer Quelle (Overpass-Server, PostGIS, PostGIS-API) je Herkunft (KA-15).</summary>
[Mandantenuebergreifend("Statistik der gemeinsamen Geodaten-Quellen der Plattform")]
public sealed class Quellenstatistik : Entity<Guid>
{
    public const int FehlertextMax = 150;

    private Quellenstatistik(Guid id, string adresse, Herkunft herkunft)
        : base(id)
    {
        Adresse = adresse;
        Herkunft = herkunft;
    }

    /// <summary>Adresse des Overpass-Servers oder «postgis» bzw. «pgapi».</summary>
    public string Adresse { get; private set; }

    public Herkunft Herkunft { get; private set; }

    public int Nutzungen { get; private set; }

    public int Erfolge { get; private set; }

    public int Fehler { get; private set; }

    /// <summary>Summe der Antwortzeiten erfolgreicher Abfragen in Millisekunden.</summary>
    public long ErfolgMs { get; private set; }

    public DateTimeOffset? LetzterErfolg { get; private set; }

    public DateTimeOffset? LetzterFehler { get; private set; }

    public string? Fehlertext { get; private set; }

    public static Quellenstatistik Anlegen(string adresse, Herkunft herkunft) => new(Guid.NewGuid(), adresse, herkunft);

    public void Zaehlen(bool ok, double ms, string? fehler, DateTimeOffset jetzt)
    {
        Nutzungen++;
        if (ok)
        {
            Erfolge++;
            ErfolgMs += (long)Math.Clamp(ms, 0, 600_000);
            LetzterErfolg = jetzt;
            return;
        }

        Fehler++;
        LetzterFehler = jetzt;
        var text = string.IsNullOrWhiteSpace(fehler) ? "Fehler" : fehler.Trim();
        Fehlertext = text.Length > FehlertextMax ? text[..FehlertextMax] : text;
    }
}

/// <summary>
/// Einstellungen der Geodaten-Quellen der Plattform (KA-15): Reihenfolge, Ein/Aus je Quelle, Overpass-Server und Haltedauer des
/// Zwischenspeichers. Verbindungen und Schlüssel stehen nur in der Konfiguration (ADR 0015).
/// </summary>
[Mandantenuebergreifend("Einstellung der Plattform, gilt für alle Organisationen")]
public sealed class Geodateneinstellungen : Entity<int>
{
    public const int EinzigeId = 1;
    public const int CacheMinutenStandard = 120;
    public const int CacheMinutenMax = 7 * 24 * 60;
    public const int ServerMax = 10;

    public static readonly IReadOnlyList<string> StandardServer =
    [
        "https://overpass-api.de/api/interpreter",
        "https://maps.mail.ru/osm/tools/overpass/api/interpreter",
        "https://overpass.kumi.systems/api/interpreter",
    ];

    private Geodateneinstellungen()
        : base(EinzigeId)
    {
    }

    /// <summary>Reihenfolge der Quellen; fehlende werden in der Standardreihenfolge angehängt.</summary>
    public List<Quelle> Reihenfolge { get; private set; } = [Quelle.PostGis, Quelle.PostGisApi, Quelle.Overpass];

    public bool PostGisAn { get; private set; }

    public bool PostGisApiAn { get; private set; }

    public bool OverpassAn { get; private set; } = true;

    public List<string> OverpassServer { get; private set; } = [.. StandardServer];

    /// <summary>Hinterlegte, aber ausgeschaltete Overpass-Server.</summary>
    public List<string> OverpassAus { get; private set; } = [];

    /// <summary>Haltedauer des Zwischenspeichers in Minuten (0 = kein Zwischenspeicher).</summary>
    public int CacheMinuten { get; private set; } = CacheMinutenStandard;

    /// <summary>Beginn der Statistik.</summary>
    public DateTimeOffset? StatistikSeit { get; private set; }

    public static Geodateneinstellungen Standard() => new();

    /// <summary>Eingeschaltete Overpass-Server in der eingestellten Reihenfolge; leer, wenn Overpass aus ist.</summary>
    public IReadOnlyList<string> OverpassAktiv => OverpassAn ? [.. OverpassServer.Where(s => !OverpassAus.Contains(s))] : [];

    public Result Aendern(
        IReadOnlyList<Quelle> reihenfolge, bool postGis, bool postGisApi, bool overpass, IReadOnlyList<string> server, IReadOnlyList<string> aus, int cacheMinuten)
    {
        ArgumentNullException.ThrowIfNull(reihenfolge);
        ArgumentNullException.ThrowIfNull(server);
        ArgumentNullException.ThrowIfNull(aus);
        var liste = server.Select(s => s.Trim()).Where(s => s.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        if (liste.Count > ServerMax || liste.Any(s => !Uri.TryCreate(s, UriKind.Absolute, out var u) || u.Scheme is not ("https" or "http") || s.Length > 300))
        {
            return Fehler.Validierung("geodaten.server_ungueltig", "Ungültige Adresse eines Overpass-Servers (http oder https, höchstens 10).");
        }

        if (cacheMinuten is < 0 or > CacheMinutenMax)
        {
            return Fehler.Validierung("geodaten.cache_ungueltig", "Haltedauer des Zwischenspeichers zwischen 0 und 10080 Minuten.");
        }

        Reihenfolge = [.. reihenfolge.Distinct().Concat(Enum.GetValues<Quelle>()).Distinct()];
        PostGisAn = postGis;
        PostGisApiAn = postGisApi;
        OverpassAn = overpass;
        OverpassServer = liste.Count == 0 ? [.. StandardServer] : liste;
        OverpassAus = [.. aus.Where(OverpassServer.Contains).Distinct()];
        CacheMinuten = cacheMinuten;
        return Result.Erfolg();
    }

    public void StatistikZurueckgesetzt(DateTimeOffset jetzt) => StatistikSeit = jetzt;

    public void StatistikBegonnen(DateTimeOffset jetzt) => StatistikSeit ??= jetzt;
}
