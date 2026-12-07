using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Domain.Konten;

/// <summary>
/// Konto einer Person mit Anmeldung, über alle Organisationen hinweg (ADR 0005). Rollen und Rechte
/// hängen an der Mitgliedschaft im Mandanten, nicht am Konto.
/// </summary>
[Mandantenuebergreifend("Ein Konto gilt für alle Organisationen einer Person (ADR 0005)")]
public sealed class Konto : Entity<KontoId>
{
    public const int AnmeldenameMaxLaenge = 100;
    public const int NameMaxLaenge = 100;
    public const int EmailMaxLaenge = 254;

    /// <summary>KO-12: so viele Fehlversuche je Konto innert <see cref="Sperrfenster"/>.</summary>
    public const int MaxFehlversuche = 5;

    public static readonly TimeSpan Sperrfenster = TimeSpan.FromMinutes(15);

    private readonly List<string> _wiederherstellungscodes = [];

    private Konto(KontoId id, string anmeldename, string name, DateTimeOffset jetzt)
        : base(id)
    {
        Anmeldename = anmeldename;
        NormalisierterAnmeldename = Normalisieren(anmeldename);
        Name = name;
        ErstelltAm = jetzt;
        Aktiv = true;
    }

    // Für EF Core
    private Konto()
        : base(default)
    {
        Anmeldename = null!;
        NormalisierterAnmeldename = null!;
        Name = null!;
    }

    public string Anmeldename { get; private set; }

    /// <summary>Für die eindeutige Suche ohne Gross-/Kleinschreibung.</summary>
    public string NormalisierterAnmeldename { get; private set; }

    public string Name { get; private set; }

    public string? Email { get; private set; }

    public string? NormalisierteEmail { get; private set; }

    public string? PasswortHash { get; private set; }

    /// <summary>KO-03: Die Person muss bei der nächsten Anmeldung ein eigenes Passwort setzen.</summary>
    public bool PasswortWechselNoetig { get; private set; }

    public DateTimeOffset? PasswortGeaendertAm { get; private set; }

    public int Fehlversuche { get; private set; }

    public DateTimeOffset? FehlversucheSeit { get; private set; }

    /// <summary>Darf Organisationen anlegen und sperren (Plattform-Administration).</summary>
    public bool IstPlattformAdministrator { get; private set; }

    public bool Aktiv { get; private set; }

    public DateTimeOffset ErstelltAm { get; private set; }

    public DateTimeOffset? LetzteAnmeldungAm { get; private set; }

    /// <summary>Schlüssel der Authenticator-App (Base32); gesetzt erst nach Bestätigung mit dem ersten Code.</summary>
    public string? TotpSchluessel { get; private set; }

    /// <summary>Schlüssel während des Einrichtens, bis der erste Code bestätigt ist.</summary>
    public string? TotpSchluesselNeu { get; private set; }

    /// <summary>Letzter verwendeter Zeitschritt: Ein Code gilt nur einmal (KO-14).</summary>
    public long LetzterTotpSchritt { get; private set; }

    /// <summary>Hashes der noch nicht verwendeten Wiederherstellungscodes.</summary>
    public IReadOnlyList<string> Wiederherstellungscodes => _wiederherstellungscodes;

    public bool ZweiFaktorAktiv => TotpSchluessel is not null;

    public static Result<Konto> Anlegen(string? anmeldename, string? name, string? email, DateTimeOffset jetzt)
    {
        var gepruefterName = PruefeAnmeldename(anmeldename);
        if (!gepruefterName.IstErfolg)
        {
            return gepruefterName.Fehler;
        }

        var konto = new Konto(KontoId.Neu(), gepruefterName.Wert, string.Empty, jetzt);
        var angaben = konto.AngabenAendern(name, email);
        return angaben.IstErfolg ? konto : angaben.Fehler;
    }

    public static string Normalisieren(string wert) => wert.Trim().ToUpperInvariant();

    public Result AngabenAendern(string? name, string? email)
    {
        var gepruefterName = name?.Trim() ?? string.Empty;
        if (gepruefterName.Length is 0 or > NameMaxLaenge)
        {
            return Fehler.Validierung("konto.name_ungueltig", $"Der Name ist Pflicht und höchstens {NameMaxLaenge} Zeichen lang.");
        }

        var gepruefteEmail = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        if (gepruefteEmail is not null && !IstEmail(gepruefteEmail))
        {
            return Fehler.Validierung("konto.email_ungueltig", "Die E-Mail-Adresse ist ungültig.");
        }

        Name = gepruefterName;
        Email = gepruefteEmail;
        NormalisierteEmail = gepruefteEmail is null ? null : Normalisieren(gepruefteEmail);
        return Result.Erfolg();
    }

    /// <summary>Setzt ein neues Passwort (als Hash); die Prüfung der Regeln liegt beim Anwendungsfall.</summary>
    public void PasswortSetzen(string hash, bool wechselNoetig, DateTimeOffset jetzt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hash);
        PasswortHash = hash;
        PasswortWechselNoetig = wechselNoetig;
        PasswortGeaendertAm = jetzt;
        FehlversucheZuruecksetzen();
    }

    /// <summary>Ersetzt den Hash bei gleichem Passwort (neuerer Algorithmus), ohne sonst etwas zu ändern.</summary>
    public void PasswortHashErneuern(string hash) => PasswortHash = hash;

    public void PasswortWechselVerlangen() => PasswortWechselNoetig = true;

    /// <summary>KO-12: gesperrt, solange <see cref="MaxFehlversuche"/> innert des Fensters erreicht sind.</summary>
    public bool IstGesperrt(DateTimeOffset jetzt) =>
        Fehlversuche >= MaxFehlversuche && FehlversucheSeit is { } seit && seit + Sperrfenster > jetzt;

    public void FehlversuchZaehlen(DateTimeOffset jetzt)
    {
        if (FehlversucheSeit is not { } seit || seit + Sperrfenster <= jetzt)
        {
            FehlversucheSeit = jetzt;
            Fehlversuche = 0;
        }

        Fehlversuche++;
    }

    public void FehlversucheZuruecksetzen()
    {
        Fehlversuche = 0;
        FehlversucheSeit = null;
    }

    public void Angemeldet(DateTimeOffset jetzt)
    {
        LetzteAnmeldungAm = jetzt;
        FehlversucheZuruecksetzen();
    }

    public void PlattformAdministratorSetzen(bool wert) => IstPlattformAdministrator = wert;

    public void ZweiFaktorVorbereiten(string schluessel)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schluessel);
        TotpSchluesselNeu = schluessel;
    }

    /// <summary>Schaltet die Zwei-Faktor-Anmeldung ein, nachdem der erste Code stimmte.</summary>
    public void ZweiFaktorEinschalten(long schritt, IEnumerable<string> codeHashes)
    {
        TotpSchluessel = TotpSchluesselNeu ?? throw new InvalidOperationException("Kein Schlüssel vorbereitet.");
        TotpSchluesselNeu = null;
        LetzterTotpSchritt = schritt;
        CodesErsetzen(codeHashes);
    }

    public void ZweiFaktorAusschalten()
    {
        TotpSchluessel = null;
        TotpSchluesselNeu = null;
        LetzterTotpSchritt = 0;
        _wiederherstellungscodes.Clear();
    }

    /// <summary>Merkt den verwendeten Zeitschritt; ein früherer oder gleicher ist danach ungültig.</summary>
    public bool TotpSchrittVerwenden(long schritt)
    {
        if (schritt <= LetzterTotpSchritt)
        {
            return false;
        }

        LetzterTotpSchritt = schritt;
        return true;
    }

    /// <summary>Verbraucht einen Wiederherstellungscode; jeder gilt nur einmal.</summary>
    public bool CodeVerwenden(string codeHash) => _wiederherstellungscodes.Remove(codeHash);

    public void CodesErsetzen(IEnumerable<string> codeHashes)
    {
        _wiederherstellungscodes.Clear();
        _wiederherstellungscodes.AddRange(codeHashes);
    }

    private static Result<string> PruefeAnmeldename(string? anmeldename)
    {
        var wert = anmeldename?.Trim() ?? string.Empty;
        if (wert.Length is < 2 or > AnmeldenameMaxLaenge || wert.Any(char.IsControl))
        {
            return Fehler.Validierung(
                "konto.anmeldename_ungueltig",
                $"Der Anmeldename muss 2 bis {AnmeldenameMaxLaenge} Zeichen lang sein.");
        }

        return wert;
    }

    // Bewusst einfach: genau ein @, Teile nicht leer, Domain mit Punkt, keine Leerzeichen.
    private static bool IstEmail(string wert)
    {
        var at = wert.IndexOf('@', StringComparison.Ordinal);
        return wert.Length <= EmailMaxLaenge
            && at > 0
            && at == wert.LastIndexOf('@')
            && wert.IndexOf('.', at) > at + 1
            && !wert.EndsWith('.')
            && !wert.Any(char.IsWhiteSpace);
    }
}
