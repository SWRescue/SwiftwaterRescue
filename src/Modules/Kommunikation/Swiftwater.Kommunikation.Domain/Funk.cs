using Swiftwater.SharedKernel;

namespace Swiftwater.Kommunikation.Domain;

/// <summary>Wer einen Kanal hört bzw. darin spricht (FK-02): alle Teilnehmenden, die Einsatzleitung, Spezialrollen, Einrückoptionen.</summary>
/// <param name="Alle">Alle Teilnehmenden.</param>
/// <param name="Leitung">Die Einsatzleitung (Personen mit Leitungsrechten).</param>
/// <param name="Rollen">Spezialrollen.</param>
/// <param name="Optionen">Einrückoptionen.</param>
public sealed record Zielgruppe(bool Alle, bool Leitung, IReadOnlyList<Guid> Rollen, IReadOnlyList<Guid> Optionen)
{
    public static readonly Zielgruppe Jede = new(true, false, [], []);

    public static readonly Zielgruppe NurLeitung = new(false, true, [], []);

    public bool Leer => !Alle && !Leitung && Rollen.Count == 0 && Optionen.Count == 0;

    /// <summary>Trifft auf eine Einsatzkraft zu; die Einsatzleitung gehört zu jeder Zielgruppe.</summary>
    public bool Trifft(bool leitung, Guid? rolle, Guid? option) =>
        leitung || Alle || (rolle is { } r && Rollen.Contains(r)) || (option is { } o && Optionen.Contains(o));

    public Zielgruppe Bereinigt() => this with { Rollen = [.. Rollen.Distinct()], Optionen = [.. Optionen.Distinct()] };
}

/// <summary>Ein Funkkanal der Organisation (FK-02).</summary>
public sealed class Kanal : Entity<Guid>, IMandantGebunden
{
    public const int NameMax = 40;

    private Kanal(Guid id)
        : base(id)
    {
        Name = string.Empty;
        Hoeren = Zielgruppe.Jede;
        Sprechen = Zielgruppe.Jede;
    }

    // Für EF Core
    private Kanal()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public string Name { get; private set; }

    public int Reihenfolge { get; private set; }

    public bool Aktiv { get; private set; } = true;

    public Zielgruppe Hoeren { get; private set; }

    public Zielgruppe Sprechen { get; private set; }

    public static Result<Kanal> Neu(string? name, Zielgruppe hoeren, Zielgruppe sprechen, int reihenfolge)
    {
        var k = new Kanal(Guid.CreateVersion7()) { Reihenfolge = reihenfolge };
        var r = k.Aendern(name, hoeren, sprechen, true);
        return r.IstErfolg ? k : r.Fehler!;
    }

    public Result Aendern(string? name, Zielgruppe hoeren, Zielgruppe sprechen, bool aktiv)
    {
        var n = (name ?? string.Empty).Trim();
        if (n.Length is 0 or > NameMax)
        {
            return Fehler.Validierung("funk.kanal_name", $"Name des Kanals: 1 bis {NameMax} Zeichen.");
        }

        if (hoeren.Leer)
        {
            return Fehler.Validierung("funk.kanal_hoeren", "Mindestens eine Gruppe muss den Kanal hören.");
        }

        Name = n;
        Hoeren = hoeren.Bereinigt();
        Sprechen = sprechen.Bereinigt();
        Aktiv = aktiv;
        return Result.Erfolg();
    }

    public void Einreihen(int reihenfolge) => Reihenfolge = reihenfolge;

    /// <summary>Hört die Person den Kanal? Sprechen setzt Hören voraus.</summary>
    public bool Hoert(bool leitung, Guid? rolle, Guid? option) => Hoeren.Trifft(leitung, rolle, option);

    public bool Spricht(bool leitung, Guid? rolle, Guid? option) => Hoert(leitung, rolle, option) && Sprechen.Trifft(leitung, rolle, option);
}

/// <summary>Aufbewahrung von Durchsagen nach dem Einsatzende (FK-09).</summary>
public static class Aufbewahrung
{
    public const string Beides = "beides";
    public const string Transkript = "transkript";
    public const string Aufnahme = "aufnahme";
    public const string Nichts = "nichts";

    public static readonly IReadOnlyList<string> Alle = [Beides, Transkript, Aufnahme, Nichts];

    public static bool AufnahmeLoeschen(string a) => a is Transkript or Nichts;

    public static bool TranskriptLoeschen(string a) => a is Aufnahme or Nichts;
}

/// <summary>Funkeinstellungen der Organisation (FK-01, FK-03, FK-05, FK-11, FK-17). Geheimnisse liegen geschützt (ADR 0022).</summary>
public sealed class Funkeinstellungen : Entity<Guid>, IMandantGebunden
{
    private Funkeinstellungen(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Funkeinstellungen()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    /// <summary>Durchsagen gesamt eingeschaltet (FK-17).</summary>
    public bool DurchsagenAn { get; private set; } = true;

    /// <summary>Höchste Länge einer Durchsage (5 bis 300 s, FK-01).</summary>
    public int MaxSekunden { get; private set; } = 60;

    /// <summary>Vorgabe «Mithören» für neue Geräte (FK-05).</summary>
    public bool Mithoeren { get; private set; } = true;

    /// <summary>Personen ohne Spezialrolle dürfen sprechen (FK-03).</summary>
    public bool SprechenOhneRolle { get; private set; } = true;

    /// <summary>Adresse des LiveKit-Servers (wss://…), leer = keine Konferenz.</summary>
    public string? MedienUrl { get; private set; }

    public string? MedienSchluessel { get; private set; }

    /// <summary>API-Secret von LiveKit, geschützt; geht nie an Geräte (FK-11).</summary>
    public string? MedienGeheimnis { get; private set; }

    /// <summary>Basisadresse eines Dienstes mit OpenAI-kompatibler Schnittstelle (…/v1), leer = keine Transkription.</summary>
    public string? TranskriptionUrl { get; private set; }

    public string? TranskriptionModell { get; private set; }

    /// <summary>Schlüssel des Transkriptionsdienstes, geschützt.</summary>
    public string? TranskriptionSchluessel { get; private set; }

    public bool KonferenzEingerichtet => !string.IsNullOrEmpty(MedienUrl) && !string.IsNullOrEmpty(MedienSchluessel) && !string.IsNullOrEmpty(MedienGeheimnis);

    public bool TranskriptionEingerichtet => !string.IsNullOrEmpty(TranskriptionUrl);

    public static Funkeinstellungen Neu() => new(Guid.CreateVersion7());

    public Result Aendern(bool durchsagenAn, int maxSekunden, bool mithoeren, bool sprechenOhneRolle)
    {
        if (maxSekunden is < 5 or > 300)
        {
            return Fehler.Validierung("funk.laenge", "Länge einer Durchsage: 5 bis 300 Sekunden.");
        }

        DurchsagenAn = durchsagenAn;
        MaxSekunden = maxSekunden;
        Mithoeren = mithoeren;
        SprechenOhneRolle = sprechenOhneRolle;
        return Result.Erfolg();
    }

    /// <summary>Medienserver setzen; ein leeres Geheimnis behält das bisherige (es wird nie angezeigt).</summary>
    public Result Medienserver(string? url, string? schluessel, string? geschuetztesGeheimnis)
    {
        var u = Leer(url);
        if (u is not null && !Adresse.Gueltig(u, "wss", "https"))
        {
            return Fehler.Validierung("funk.medien_url", "Adresse des Medienservers mit wss:// oder https://.");
        }

        MedienUrl = u;
        MedienSchluessel = Leer(schluessel);
        if (geschuetztesGeheimnis is not null)
        {
            MedienGeheimnis = geschuetztesGeheimnis;
        }

        if (u is null)
        {
            MedienSchluessel = null;
            MedienGeheimnis = null;
        }

        return Result.Erfolg();
    }

    public Result Transkription(string? url, string? modell, string? geschuetzterSchluessel)
    {
        var u = Leer(url)?.TrimEnd('/');
        if (u is not null && !Adresse.Gueltig(u, "https", "http"))
        {
            return Fehler.Validierung("funk.transkription_url", "Adresse des Transkriptionsdienstes mit https://.");
        }

        TranskriptionUrl = u;
        TranskriptionModell = Leer(modell) ?? (u is null ? null : "whisper-1");
        if (geschuetzterSchluessel is not null)
        {
            TranskriptionSchluessel = geschuetzterSchluessel.Length == 0 ? null : geschuetzterSchluessel;
        }

        if (u is null)
        {
            TranskriptionSchluessel = null;
        }

        return Result.Erfolg();
    }

    private static string? Leer(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}

/// <summary>Funk je Einsatztyp (FK-04, FK-08, FK-09, FK-10, FK-11, FK-17).</summary>
public sealed class FunkTyp : Entity<Guid>, IMandantGebunden
{
    private List<Guid> _kanaele = [];

    private FunkTyp(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private FunkTyp()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatztypId { get; private set; }

    public bool Konferenz { get; private set; } = true;

    public bool Durchsagen { get; private set; } = true;

    public bool Transkription { get; private set; } = true;

    public bool Externe { get; private set; }

    /// <summary>Kanäle des Einsatzes; leer = alle aktiven.</summary>
    public IReadOnlyList<Guid> Kanaele => _kanaele;

    public string Aufbewahrung { get; private set; } = Domain.Aufbewahrung.Beides;

    /// <summary>Stufe der Meldung neuer Durchsagen; leer = wie Nachrichten (FK-05).</summary>
    public string? Stufe { get; private set; }

    public static FunkTyp Neu(Guid einsatztypId) => new(Guid.CreateVersion7()) { EinsatztypId = einsatztypId };

    public Result Aendern(bool konferenz, bool durchsagen, bool transkription, bool externe, IEnumerable<Guid>? kanaele, string? aufbewahrung, string? stufe)
    {
        var a = aufbewahrung ?? Domain.Aufbewahrung.Beides;
        if (!Domain.Aufbewahrung.Alle.Contains(a))
        {
            return Fehler.Validierung("funk.aufbewahrung", "Unbekannte Aufbewahrung.");
        }

        if (stufe is not null and not ("Kritisch" or "Hoch" or "Normal" or "Leise" or "Keine"))
        {
            return Fehler.Validierung("funk.stufe", "Unbekannte Stufe.");
        }

        Konferenz = konferenz;
        Durchsagen = durchsagen;
        Transkription = transkription;
        Externe = externe;
        _kanaele = (kanaele ?? []).Distinct().ToList();
        Aufbewahrung = a;
        Stufe = stufe;
        return Result.Erfolg();
    }
}

/// <summary>Im Einsatz von der Leitung angepasste Kanäle (FK-02); ohne Eintrag gelten die des Einsatztyps.</summary>
public sealed class EinsatzFunk : Entity<Guid>, IMandantGebunden
{
    private List<Guid> _kanaele = [];

    private EinsatzFunk(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private EinsatzFunk()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public IReadOnlyList<Guid> Kanaele => _kanaele;

    public static EinsatzFunk Neu(Guid einsatzId) => new(Guid.CreateVersion7()) { EinsatzId = einsatzId };

    public void Setzen(IEnumerable<Guid> kanaele) => _kanaele = kanaele.Distinct().ToList();
}

/// <summary>Eine Durchsage (FK-01, FK-05 bis FK-09).</summary>
public sealed class Durchsage : Entity<Guid>, IMandantGebunden
{
    public const int MaxBytes = 4 * 1024 * 1024;
    public const string TranskriptOffen = "offen";
    public const string TranskriptFertig = "fertig";
    public const string TranskriptFehler = "fehler";
    public const string TranskriptAus = "aus";

    private static readonly string[] Formate = ["audio/webm", "audio/ogg", "audio/mp4", "audio/aac", "audio/mpeg", "audio/wav", "audio/m4a"];

    private Durchsage(Guid id)
        : base(id)
    {
        Name = string.Empty;
        Format = string.Empty;
        TranskriptStand = TranskriptAus;
    }

    // Für EF Core
    private Durchsage()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Guid KanalId { get; private set; }

    /// <summary>Sprechende Person oder leer bei Externen.</summary>
    public Guid? KontoId { get; private set; }

    /// <summary>Gastlink der sprechenden externen Person.</summary>
    public Guid? GastlinkId { get; private set; }

    /// <summary>Anzeigename zum Zeitpunkt der Durchsage.</summary>
    public string Name { get; private set; }

    public DateTimeOffset Aufgenommen { get; private set; }

    public DateTimeOffset Gesendet { get; private set; }

    public int DauerMs { get; private set; }

    /// <summary>Die Aufnahme besteht noch (Daten in <see cref="Durchsageaufnahme"/>).</summary>
    public bool Aufnahme { get; private set; }

    /// <summary>MIME-Typ der Aufnahme ohne Parameter.</summary>
    public string Format { get; private set; }

    public string? Transkript { get; private set; }

    public string TranskriptStand { get; private set; }

    public static Result<Durchsage> Neu(DurchsageNeu d)
    {
        var format = (d.Format ?? string.Empty).Split(';')[0].Trim().ToLowerInvariant();
        if (!Formate.Contains(format))
        {
            return Fehler.Validierung("funk.format", "Unbekanntes Audioformat.");
        }

        if (d.Audio.Length is 0 or > MaxBytes)
        {
            return Fehler.Validierung("funk.audio", "Die Aufnahme ist leer oder zu gross.");
        }

        if (d.DauerMs <= 0 || d.DauerMs > (d.MaxSekunden * 1000) + 1500)
        {
            return Fehler.Validierung("funk.dauer", $"Eine Durchsage dauert höchstens {d.MaxSekunden} Sekunden.");
        }

        // FK-06: nachgesendete Aufnahmen tragen ihren Aufnahmezeitpunkt, nie aber einen in der Zukunft
        var aufgenommen = d.Aufgenommen is { } a && a <= d.Jetzt && a >= d.Jetzt.AddDays(-1) ? a : d.Jetzt;
        return new Durchsage(Guid.CreateVersion7())
        {
            EinsatzId = d.EinsatzId,
            KanalId = d.KanalId,
            KontoId = d.KontoId,
            GastlinkId = d.GastlinkId,
            Name = d.Name.Length > 80 ? d.Name[..80] : d.Name,
            Aufgenommen = aufgenommen,
            Gesendet = d.Jetzt,
            DauerMs = d.DauerMs,
            Aufnahme = true,
            Format = format,
            TranskriptStand = d.Transkribieren ? TranskriptOffen : TranskriptAus,
        };
    }

    public void Transkribiert(string? text)
    {
        Transkript = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        TranskriptStand = text is null ? TranskriptFehler : TranskriptFertig;
    }

    /// <summary>FK-09: Aufbewahrung nach dem Einsatzende anwenden; true, wenn die Aufnahme zu löschen ist.</summary>
    public bool Aufbewahren(string aufbewahrung)
    {
        var aufnahmeWeg = Aufnahme && Aufbewahrung.AufnahmeLoeschen(aufbewahrung);
        if (aufnahmeWeg)
        {
            Aufnahme = false;
        }

        if (Aufbewahrung.TranskriptLoeschen(aufbewahrung))
        {
            Transkript = null;
            if (TranskriptStand is TranskriptFertig or TranskriptOffen)
            {
                TranskriptStand = TranskriptAus;
            }
        }

        return aufnahmeWeg;
    }
}

/// <summary>Aufnahme einer Durchsage, getrennt gespeichert, damit Listen sie nicht laden.</summary>
public sealed class Durchsageaufnahme : Entity<Guid>, IMandantGebunden
{
    private Durchsageaufnahme(Guid id)
        : base(id)
    {
        Daten = [];
    }

    // Für EF Core
    private Durchsageaufnahme()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public byte[] Daten { get; private set; }

    /// <summary>Kennung = Kennung der Durchsage.</summary>
    public static Durchsageaufnahme Neu(Guid durchsageId, byte[] daten) => new(durchsageId) { Daten = daten };
}

/// <summary>Daten einer neuen Durchsage.</summary>
public sealed record DurchsageNeu(
    Guid EinsatzId,
    Guid KanalId,
    Guid? KontoId,
    Guid? GastlinkId,
    string Name,
    byte[] Audio,
    string? Format,
    int DauerMs,
    DateTimeOffset? Aufgenommen,
    DateTimeOffset Jetzt,
    int MaxSekunden,
    bool Transkribieren);

/// <summary>Stummschaltung einer Person oder externen Person in der Konferenz eines Kanals (FK-14).</summary>
public sealed class Stummschaltung : Entity<Guid>, IMandantGebunden
{
    private Stummschaltung(Guid id)
        : base(id)
    {
        Identitaet = string.Empty;
    }

    // Für EF Core
    private Stummschaltung()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Guid KanalId { get; private set; }

    /// <summary>Identität in der Konferenz: Konto-Kennung oder «gast-…».</summary>
    public string Identitaet { get; private set; }

    public static Stummschaltung Neu(Guid einsatzId, Guid kanalId, string identitaet) =>
        new(Guid.CreateVersion7()) { EinsatzId = einsatzId, KanalId = kanalId, Identitaet = identitaet };
}

/// <summary>Link für Externe in einen Kanal (FK-10); gültig bis zum Einsatzende oder Entfernen.</summary>
public sealed class Gastlink : Entity<Guid>, IMandantGebunden
{
    public const int NameMax = 60;

    private Gastlink(Guid id)
        : base(id)
    {
        Name = string.Empty;
        TokenHash = string.Empty;
    }

    // Für EF Core
    private Gastlink()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Guid KanalId { get; private set; }

    /// <summary>Name der Organisation bzw. der Externen.</summary>
    public string Name { get; private set; }

    public bool Sprechen { get; private set; }

    /// <summary>SHA-256 des Tokens (hex); das Token selbst wird nur einmal angezeigt.</summary>
    public string TokenHash { get; private set; }

    public Guid ErstelltVon { get; private set; }

    public DateTimeOffset Erstellt { get; private set; }

    public DateTimeOffset? Entfernt { get; private set; }

    public static Result<Gastlink> Neu(Guid einsatzId, Guid kanalId, string? name, bool sprechen, string tokenHash, Guid von, DateTimeOffset jetzt)
    {
        var n = (name ?? string.Empty).Trim();
        if (n.Length is 0 or > NameMax)
        {
            return Fehler.Validierung("funk.gast_name", $"Name: 1 bis {NameMax} Zeichen.");
        }

        return new Gastlink(Guid.CreateVersion7())
        {
            EinsatzId = einsatzId,
            KanalId = kanalId,
            Name = n,
            Sprechen = sprechen,
            TokenHash = tokenHash,
            ErstelltVon = von,
            Erstellt = jetzt,
        };
    }

    public void Entfernen(DateTimeOffset jetzt) => Entfernt ??= jetzt;

    public string Identitaet => $"gast-{Id:N}";
}

/// <summary>Prüft Adressen aus der Verwaltung auf erlaubte Schemata.</summary>
public static class Adresse
{
    public static bool Gueltig(string url, params string[] schemata) =>
        url.Length <= 300 && Uri.TryCreate(url, UriKind.Absolute, out var u) && schemata.Contains(u.Scheme) && !string.IsNullOrEmpty(u.Host) && string.IsNullOrEmpty(u.UserInfo);
}
