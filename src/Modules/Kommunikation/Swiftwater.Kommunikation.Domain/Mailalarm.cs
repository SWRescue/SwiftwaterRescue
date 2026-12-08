using System.Globalization;
using System.Text.RegularExpressions;
using Swiftwater.SharedKernel;

namespace Swiftwater.Kommunikation.Domain;

/// <summary>Postfach und Schlüssel des E-Mail-Alarms (EM-06, EM-07, EM-08). Passwort geschützt, Schlüssel nur als Hash.</summary>
public sealed class Mailpostfach : Entity<Guid>, IMandantGebunden
{
    public const string SicherheitSsl = "ssl";
    public const string SicherheitStarttls = "starttls";

    private Mailpostfach(Guid id)
        : base(id)
    {
        Ordner = "INBOX";
        Sicherheit = SicherheitSsl;
    }

    // Für EF Core
    private Mailpostfach()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    /// <summary>Abruf über IMAP eingeschaltet.</summary>
    public bool ImapAn { get; private set; }

    public string? Host { get; private set; }

    public int Port { get; private set; } = 993;

    /// <summary>ssl oder starttls.</summary>
    public string Sicherheit { get; private set; }

    public string? Benutzer { get; private set; }

    /// <summary>Geschützt (ADR 0022); wird nie angezeigt.</summary>
    public string? Passwort { get; private set; }

    public string Ordner { get; private set; }

    /// <summary>Abstand des Abrufs bei Anfragen offener Apps (30 bis 3600 s).</summary>
    public int IntervallS { get; private set; } = 60;

    /// <summary>Ältere E-Mails lösen nie aus (1 bis 1440 min).</summary>
    public int MaxAlterMin { get; private set; } = 30;

    /// <summary>SHA-256 des Schlüssels für Webhook und Cron-Job.</summary>
    public string? SchluesselHash { get; private set; }

    /// <summary>Zeitpunkt des Einrichtens: Ältere E-Mails lösen nie aus (EM-06).</summary>
    public DateTimeOffset? Eingerichtet { get; private set; }

    public DateTimeOffset? LetzterAbruf { get; private set; }

    public string? LetzterFehler { get; private set; }

    /// <summary>Höchste verarbeitete UID; nur neuere werden gelesen.</summary>
    public long LetzteUid { get; private set; } = -1;

    public long UidValidity { get; private set; }

    public bool ImapBereit => ImapAn && !string.IsNullOrEmpty(Host) && !string.IsNullOrEmpty(Benutzer) && !string.IsNullOrEmpty(Passwort);

    public static Mailpostfach Neu() => new(Guid.CreateVersion7());

    public Result Aendern(MailpostfachWerte w, DateTimeOffset jetzt)
    {
        var host = string.IsNullOrWhiteSpace(w.Host) ? null : w.Host.Trim();
        if (host is not null && (host.Length > 200 || Uri.CheckHostName(host) == UriHostNameType.Unknown))
        {
            return Fehler.Validierung("mail.host", "Ungültiger Server.");
        }

        if (w.Port is < 1 or > 65535 || w.Sicherheit is not (SicherheitSsl or SicherheitStarttls))
        {
            return Fehler.Validierung("mail.verbindung", "Port 1 bis 65535, Sicherheit SSL/TLS oder STARTTLS.");
        }

        if (w.IntervallS is < 30 or > 3600 || w.MaxAlterMin is < 1 or > 1440)
        {
            return Fehler.Validierung("mail.bereich", "Abstand 30 bis 3600 s, Höchstalter 1 bis 1440 min.");
        }

        var ordner = string.IsNullOrWhiteSpace(w.Ordner) ? "INBOX" : w.Ordner.Trim();
        if (w.ImapAn && (host is null || string.IsNullOrWhiteSpace(w.Benutzer)))
        {
            return Fehler.Validierung("mail.unvollstaendig", "Für den Abruf braucht es Server und Benutzer.");
        }

        // Anderes Postfach: wieder ab jetzt, damit vorhandene E-Mails nie auslösen (EM-06)
        if (!string.Equals(host, Host, StringComparison.OrdinalIgnoreCase) || !string.Equals(w.Benutzer?.Trim(), Benutzer, StringComparison.Ordinal)
            || !string.Equals(ordner, Ordner, StringComparison.Ordinal) || (w.ImapAn && !ImapAn))
        {
            LetzteUid = -1;
            UidValidity = 0;
            Eingerichtet = jetzt;
        }

        ImapAn = w.ImapAn;
        Host = host;
        Port = w.Port;
        Sicherheit = w.Sicherheit;
        Benutzer = string.IsNullOrWhiteSpace(w.Benutzer) ? null : w.Benutzer.Trim();
        Ordner = ordner.Length > 100 ? ordner[..100] : ordner;
        IntervallS = w.IntervallS;
        MaxAlterMin = w.MaxAlterMin;
        if (w.GeschuetztesPasswort is not null)
        {
            Passwort = w.GeschuetztesPasswort;
        }

        Eingerichtet ??= jetzt;
        return Result.Erfolg();
    }

    public void SchluesselSetzen(string hash, DateTimeOffset jetzt)
    {
        SchluesselHash = hash;
        Eingerichtet ??= jetzt;
    }

    public bool Faellig(DateTimeOffset jetzt) => ImapBereit && (LetzterAbruf is null || jetzt >= LetzterAbruf.Value.AddSeconds(IntervallS));

    /// <summary>Den Abruf vormerken, bevor er läuft: Gleichzeitige Anfragen lösen ihn so nur einmal aus.</summary>
    public void Abrufen(DateTimeOffset jetzt) => LetzterAbruf = jetzt;

    public void Abgerufen(long uidValidity, long letzteUid, string? fehler)
    {
        UidValidity = uidValidity;
        LetzteUid = letzteUid;
        LetzterFehler = fehler;
    }
}

/// <summary>Werte des Postfachs; ein leeres Passwort behält das bisherige.</summary>
public sealed record MailpostfachWerte(bool ImapAn, string? Host, int Port, string Sicherheit, string? Benutzer, string? GeschuetztesPasswort, string? Ordner, int IntervallS, int MaxAlterMin);

/// <summary>Regel des E-Mail-Alarms je Einsatztyp (EM-01 bis EM-05).</summary>
public sealed class Mailregel : Entity<Guid>, IMandantGebunden
{
    private List<string> _schluesselwoerter = [];
    private List<string> _absender = [];
    private List<Guid> _gruppen = [];

    private Mailregel(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Mailregel()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatztypId { get; private set; }

    public bool An { get; private set; }

    public IReadOnlyList<string> Schluesselwoerter => _schluesselwoerter;

    /// <summary>Schlüsselwörter auch im Text suchen, nicht nur im Betreff.</summary>
    public bool AuchImText { get; private set; }

    /// <summary>Erlaubte Absender: Adressen oder Domains (inklusive Subdomains).</summary>
    public IReadOnlyList<string> Absender => _absender;

    /// <summary>Nur, wenn der eigene Mailserver den Absender bestätigt (SPF, DKIM oder DMARC «pass»).</summary>
    public bool NurBestaetigt { get; private set; }

    /// <summary>Meldung = Betreff und Text statt nur Betreff.</summary>
    public bool MitText { get; private set; }

    /// <summary>Koordinaten in der E-Mail werden zum PLS.</summary>
    public bool Pls { get; private set; }

    /// <summary>Aufgebotene Einsatzgruppen; leer = alle beim Typ aufbietbaren.</summary>
    public IReadOnlyList<Guid> Gruppen => _gruppen;

    public static Mailregel Neu(Guid einsatztypId) => new(Guid.CreateVersion7()) { EinsatztypId = einsatztypId };

    public Result Aendern(MailregelWerte w)
    {
        var woerter = (w.Schluesselwoerter ?? []).Select(s => s.Trim()).Where(s => s.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (woerter.Count > 20 || woerter.Any(s => s.Length > 60))
        {
            return Fehler.Validierung("mail.schluesselwoerter", "Höchstens 20 Schlüsselwörter mit je bis 60 Zeichen.");
        }

        var absender = (w.Absender ?? []).Select(s => s.Trim().ToLowerInvariant().TrimStart('@')).Where(s => s.Length > 0).Distinct().ToList();
        if (absender.Count > 50 || absender.Any(a => !Mailpruefung.AbsenderGueltig(a)))
        {
            return Fehler.Validierung("mail.absender", "Absender als Adresse (name@domain.ch) oder Domain (domain.ch), höchstens 50.");
        }

        if (w.An && absender.Count == 0)
        {
            return Fehler.Validierung("mail.absender_fehlt", "Mindestens ein erlaubter Absender.");
        }

        An = w.An;
        _schluesselwoerter = woerter;
        AuchImText = w.AuchImText;
        _absender = absender;
        NurBestaetigt = w.NurBestaetigt;
        MitText = w.MitText;
        Pls = w.Pls;
        _gruppen = (w.Gruppen ?? []).Distinct().ToList();
        return Result.Erfolg();
    }
}

public sealed record MailregelWerte(bool An, IReadOnlyList<string>? Schluesselwoerter, bool AuchImText, IReadOnlyList<string>? Absender, bool NurBestaetigt, bool MitText, bool Pls, IReadOnlyList<Guid>? Gruppen);

/// <summary>Eine verarbeitete E-Mail im Verlauf (EM-08) und zur Erkennung von Doppelten (EM-06).</summary>
public sealed class Maileingang : Entity<Guid>, IMandantGebunden
{
    private Maileingang(Guid id)
        : base(id)
    {
        Kennung = string.Empty;
        Absender = string.Empty;
        Betreff = string.Empty;
        Ergebnis = string.Empty;
        Weg = string.Empty;
    }

    // Für EF Core
    private Maileingang()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    /// <summary>SHA-256 der Message-ID bzw. des Inhalts.</summary>
    public string Kennung { get; private set; }

    public DateTimeOffset Zeit { get; private set; }

    public DateTimeOffset? Datum { get; private set; }

    public string Absender { get; private set; }

    public string Betreff { get; private set; }

    /// <summary>Ergebnis-Code (siehe <see cref="Mailergebnis"/>).</summary>
    public string Ergebnis { get; private set; }

    /// <summary>imap oder webhook.</summary>
    public string Weg { get; private set; }

    public Guid? EinsatztypId { get; private set; }

    public Guid? EinsatzId { get; private set; }

    public static Maileingang Neu(string kennung, DateTimeOffset zeit, DateTimeOffset? datum, string absender, string betreff, string weg, Mailentscheid entscheid) =>
        new(Guid.CreateVersion7())
        {
            Kennung = kennung,
            Zeit = zeit,
            Datum = datum,
            Absender = Kuerzen(absender, 200),
            Betreff = Kuerzen(betreff, 200),
            Weg = weg,
            Ergebnis = entscheid.Ergebnis,
            EinsatztypId = entscheid.EinsatztypId,
        };

    public void Ausgefuehrt(string ergebnis, Guid? einsatzId)
    {
        Ergebnis = ergebnis;
        EinsatzId = einsatzId;
    }

    private static string Kuerzen(string s, int n) => s.Length > n ? s[..n] : s;
}

/// <summary>Ergebnisse der Auswertung einer E-Mail.</summary>
public static class Mailergebnis
{
    public const string Gestartet = "gestartet";
    public const string Vermerkt = "vermerkt";
    public const string Passt = "passt";
    public const string KeinTyp = "kein_typ";
    public const string Absender = "absender";
    public const string NichtBestaetigt = "nicht_bestaetigt";
    public const string ZuAlt = "zu_alt";
    public const string Doppelt = "doppelt";
    public const string Fehler = "fehler";
}

/// <summary>Eine eingegangene E-Mail, wie sie die Auswertung braucht.</summary>
/// <param name="Absender">Adresse aus «From».</param>
/// <param name="Betreff">Betreff.</param>
/// <param name="Text">Text (ohne HTML).</param>
/// <param name="Datum">Datum der E-Mail.</param>
/// <param name="Bestaetigt">SPF, DKIM oder DMARC «pass» im obersten Authentication-Results.</param>
public sealed record Alarmmail(string Absender, string Betreff, string Text, DateTimeOffset? Datum, bool Bestaetigt);

/// <summary>Ergebnis der Regelprüfung; bei «passt» mit Einsatztyp, Meldung und optional PLS.</summary>
public sealed record Mailentscheid(string Ergebnis, Guid? EinsatztypId, string? Meldung, Wgs84? Pls);

/// <summary>Eine Regel mit der Reihenfolge ihres Einsatztyps.</summary>
public sealed record Regelstand(Mailregel Regel, int Reihenfolge, bool TypAktiv);

/// <summary>Wählt den Einsatztyp einer E-Mail (EM-02, EM-03, EM-06).</summary>
public static class Mailpruefung
{
    private static readonly Regex AdresseMuster = new(@"^[a-z0-9._%+\-]+@[a-z0-9.\-]+\.[a-z]{2,}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    private static readonly Regex DomainMuster = new(@"^([a-z0-9\-]+\.)+[a-z]{2,}$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    public static bool AbsenderGueltig(string a) => a.Length <= 200 && (a.Contains('@') ? AdresseMuster.IsMatch(a) : DomainMuster.IsMatch(a));

    /// <summary>Adresse genau, Domain inklusive Subdomains.</summary>
    public static bool AbsenderErlaubt(IEnumerable<string> erlaubt, string absender)
    {
        var a = absender.Trim().ToLowerInvariant();
        var at = a.LastIndexOf('@');
        if (at < 0)
        {
            return false;
        }

        var domain = a[(at + 1)..];
        return erlaubt.Any(e => e.Contains('@') ? e == a : domain == e || domain.EndsWith("." + e, StringComparison.Ordinal));
    }

    /// <summary>Schlüsselwort als ganzes Wort, ohne Gross- und Kleinschreibung.</summary>
    public static bool Enthaelt(string text, string wort) =>
        Regex.IsMatch(text, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(wort)}(?![\p{{L}}\p{{N}}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200));

    /// <summary>Wertet eine E-Mail gegen die Regeln aus, ohne etwas zu starten.</summary>
    public static Mailentscheid Auswerten(Alarmmail mail, IEnumerable<Regelstand> regeln, int maxAlterMin, DateTimeOffset? eingerichtet, DateTimeOffset jetzt)
    {
        if (mail.Datum is { } d && (d < jetzt.AddMinutes(-maxAlterMin) || (eingerichtet is { } e && d < e)))
        {
            return new Mailentscheid(Mailergebnis.ZuAlt, null, null, null);
        }

        var aktiv = regeln.Where(r => r.Regel.An && r.TypAktiv).OrderBy(r => r.Reihenfolge).ToList();
        var vomAbsender = aktiv.Where(r => AbsenderErlaubt(r.Regel.Absender, mail.Absender)).ToList();
        if (vomAbsender.Count == 0)
        {
            return new Mailentscheid(aktiv.Count == 0 ? Mailergebnis.KeinTyp : Mailergebnis.Absender, null, null, null);
        }

        // EM-02: zuerst Typen mit passendem Schlüsselwort, danach Typen ohne Schlüsselwort
        var passend = vomAbsender.FirstOrDefault(r => r.Regel.Schluesselwoerter.Any(w =>
                          Enthaelt(mail.Betreff, w) || (r.Regel.AuchImText && Enthaelt(mail.Text, w))))
                      ?? vomAbsender.FirstOrDefault(r => r.Regel.Schluesselwoerter.Count == 0);
        if (passend is null)
        {
            return new Mailentscheid(Mailergebnis.KeinTyp, null, null, null);
        }

        var regel = passend.Regel;
        if (regel.NurBestaetigt && !mail.Bestaetigt)
        {
            return new Mailentscheid(Mailergebnis.NichtBestaetigt, regel.EinsatztypId, null, null);
        }

        var betreff = mail.Betreff.Trim();
        var meldung = regel.MitText && mail.Text.Trim().Length > 0 ? $"{betreff}\n{mail.Text.Trim()}" : betreff;
        if (meldung.Length == 0)
        {
            meldung = "E-Mail";
        }

        var pls = regel.Pls ? Koordinaten.Finden($"{mail.Betreff}\n{mail.Text}") : null;
        return new Mailentscheid(Mailergebnis.Passt, regel.EinsatztypId, meldung.Length > 1000 ? meldung[..1000] : meldung, pls);
    }

    /// <summary>
    /// Bestätigung durch den eigenen Mailserver: Das oberste «Authentication-Results» (vom eigenen Server
    /// hinzugefügt) meldet für SPF, DKIM oder DMARC «pass».
    /// </summary>
    public static bool Bestaetigt(IEnumerable<string> authenticationResults)
    {
        var oberstes = authenticationResults.FirstOrDefault();
        return oberstes is not null && Regex.IsMatch(oberstes, @"\b(spf|dkim|dmarc)\s*=\s*pass\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    }
}

/// <summary>Position in WGS84.</summary>
public readonly record struct Wgs84(double Breite, double Laenge);

/// <summary>Findet Koordinaten im Text einer E-Mail (EM-05): LV95, LV03 und WGS84 dezimal, auch in Kartenlinks.</summary>
public static partial class Koordinaten
{
    public static Wgs84? Finden(string text)
    {
        var zahlen = ZahlMuster().Matches(text).Select(m => (Wert: Lesen(m.Value), Dezimalen: Dezimalen(m.Value))).ToList();
        for (var i = 0; i + 1 < zahlen.Count; i++)
        {
            var (a, da) = zahlen[i];
            var (b, db) = zahlen[i + 1];
            if (a is >= 2_480_000 and <= 2_840_000 && b is >= 1_070_000 and <= 1_300_000)
            {
                return Lv95(a, b);
            }

            if (a is >= 480_000 and <= 840_000 && b is >= 70_000 and <= 300_000)
            {
                return Lv95(a + 2_000_000, b + 1_000_000);
            }

            if (da >= 4 && db >= 4 && a is >= -90 and <= 90 && b is >= -180 and <= 180 && (a != 0 || b != 0))
            {
                return new Wgs84(Math.Round(a, 6), Math.Round(b, 6));
            }
        }

        return null;
    }

    /// <summary>Näherungsformeln von swisstopo (Genauigkeit rund 1 m).</summary>
    public static Wgs84 Lv95(double ost, double nord)
    {
        var y = (ost - 2_600_000) / 1_000_000;
        var x = (nord - 1_200_000) / 1_000_000;
        var l = 2.6779094 + (4.728982 * y) + (0.791484 * y * x) + (0.1306 * y * x * x) - (0.0436 * y * y * y);
        var p = 16.9023892 + (3.238272 * x) - (0.270978 * y * y) - (0.002528 * x * x) - (0.0447 * y * y * x) - (0.0140 * x * x * x);
        return new Wgs84(Math.Round(p * 100 / 36, 6), Math.Round(l * 100 / 36, 6));
    }

    private static double Lesen(string s) =>
        double.Parse(s.Replace("'", string.Empty, StringComparison.Ordinal).Replace("’", string.Empty, StringComparison.Ordinal), NumberStyles.Float, CultureInfo.InvariantCulture);

    private static int Dezimalen(string s) => s.Contains('.') ? s.Length - s.IndexOf('.') - 1 : 0;

    // Zahlen mit optionalem Vorzeichen, Tausender-Apostroph und Dezimalpunkt
    [GeneratedRegex(@"-?\d{1,3}(?:['’]\d{3})+(?:\.\d+)?|-?\d+(?:\.\d+)?", RegexOptions.CultureInvariant, 200)]
    private static partial Regex ZahlMuster();
}
