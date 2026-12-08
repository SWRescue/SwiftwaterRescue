using Swiftwater.SharedKernel;

namespace Swiftwater.Kommunikation.Domain;

/// <summary>Zustand einer nativen App, wie sie ihn meldet (ER-01); Personendaten (ER-08).</summary>
public sealed class Geraetezustand : Entity<Guid>, IMandantGebunden
{
    public const int GeraetMax = 100;

    private Geraetezustand(Guid id)
        : base(id)
    {
        Geraet = string.Empty;
        Plattform = string.Empty;
        Version = string.Empty;
        Standort = string.Empty;
    }

    // Für EF Core
    private Geraetezustand()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid KontoId { get; private set; }

    /// <summary>Kennung der Installation (von der App erzeugt).</summary>
    public string Geraet { get; private set; }

    /// <summary>Android oder Ios.</summary>
    public string Plattform { get; private set; }

    public string? Modell { get; private set; }

    public string Version { get; private set; }

    public bool Benachrichtigungen { get; private set; }

    public bool Push { get; private set; }

    /// <summary>immer, app oder nie.</summary>
    public string Standort { get; private set; }

    /// <summary>Kritische Hinweise (iOS) bzw. «Nicht stören» umgehen (Android) erlaubt.</summary>
    public bool Kritisch { get; private set; }

    /// <summary>Android: Akku-Optimierung aktiv (schlecht); iOS: leer.</summary>
    public bool? AkkuOptimiert { get; private set; }

    /// <summary>«Immer im Hintergrund abfragen» bzw. Hintergrundaktualisierung erlaubt.</summary>
    public bool? Hintergrund { get; private set; }

    public DateTimeOffset? LetzterPush { get; private set; }

    public DateTimeOffset Gemeldet { get; private set; }

    /// <summary>Letzter stiller Test an dieses Gerät (ER-03).</summary>
    public DateTimeOffset? TestGesendet { get; private set; }

    public DateTimeOffset? TestQuittiert { get; private set; }

    public static Result<Geraetezustand> Neu(Guid kontoId, string? geraet) =>
        string.IsNullOrWhiteSpace(geraet) || geraet.Trim().Length > GeraetMax
            ? Fehler.Validierung("geraet.kennung", "Ungültige Gerätekennung.")
            : new Geraetezustand(Guid.CreateVersion7()) { KontoId = kontoId, Geraet = geraet.Trim() };

    public Result Melden(Zustandsmeldung m, DateTimeOffset jetzt)
    {
        if (m.Plattform is not ("Android" or "Ios") || m.Standort is not ("immer" or "app" or "nie"))
        {
            return Fehler.Validierung("geraet.zustand", "Plattform Android oder Ios, Standort immer, app oder nie.");
        }

        var version = (m.Version ?? string.Empty).Trim();
        if (version.Length is 0 or > 30)
        {
            return Fehler.Validierung("geraet.version", "Ungültige App-Version.");
        }

        Plattform = m.Plattform;
        Modell = string.IsNullOrWhiteSpace(m.Modell) ? null : m.Modell.Trim()[..Math.Min(m.Modell.Trim().Length, 60)];
        Version = version;
        Benachrichtigungen = m.Benachrichtigungen;
        Push = m.Push;
        Standort = m.Standort;
        Kritisch = m.Kritisch;
        AkkuOptimiert = m.Plattform == "Android" ? m.AkkuOptimiert : null;
        Hintergrund = m.Hintergrund;
        LetzterPush = m.LetzterPush is { } p && p <= jetzt ? p : LetzterPush;
        Gemeldet = jetzt;
        return Result.Erfolg();
    }

    public void TestSenden(DateTimeOffset jetzt) => TestGesendet = jetzt;

    public void Quittieren(DateTimeOffset jetzt)
    {
        TestQuittiert = jetzt;
        LetzterPush = jetzt;
    }
}

/// <summary>Meldung der App (ER-01).</summary>
public sealed record Zustandsmeldung(
    string Plattform,
    string? Modell,
    string? Version,
    bool Benachrichtigungen,
    bool Push,
    string Standort,
    bool Kritisch,
    bool? AkkuOptimiert,
    bool? Hintergrund,
    DateTimeOffset? LetzterPush);

/// <summary>Ampel der Erreichbarkeit (ER-02).</summary>
public static class Ampel
{
    public const string Gruen = "gruen";
    public const string Gelb = "gelb";
    public const string Rot = "rot";

    /// <summary>Bewertet ein Gerät; Gründe sind stabile Codes für die Übersetzung.</summary>
    public static (string Stufe, IReadOnlyList<string> Gruende) Bewerten(Geraetezustand g, string? mindestversion, DateTimeOffset jetzt)
    {
        var rot = new List<string>();
        var gelb = new List<string>();
        if (!g.Push)
        {
            rot.Add("kein_push");
        }

        if (!g.Benachrichtigungen)
        {
            rot.Add("benachrichtigungen_aus");
        }

        // ER-03: ohne Quittung nach 24 Stunden; Android rot, iOS (drosselt stille Pushes) nur gelb
        if (g.TestGesendet is { } t && (g.TestQuittiert is null || g.TestQuittiert < t) && jetzt >= t.AddHours(24))
        {
            (g.Plattform == "Android" ? rot : gelb).Add("test_unquittiert");
        }

        if (!g.Kritisch)
        {
            gelb.Add("kritisch_aus");
        }

        if (g.AkkuOptimiert == true)
        {
            gelb.Add("akku");
        }

        if (g.Standort == "nie")
        {
            gelb.Add("standort");
        }

        if (mindestversion is not null && Versionen.Kleiner(g.Version, mindestversion))
        {
            gelb.Add("version");
        }

        return rot.Count > 0 ? (Rot, [.. rot, .. gelb]) : gelb.Count > 0 ? (Gelb, gelb) : (Gruen, []);
    }

    /// <summary>Die Person nach ihrem besten Gerät; ohne gemeldete App nicht erreichbar.</summary>
    public static string Person(IEnumerable<string> geraete)
    {
        var l = geraete.ToList();
        return l.Contains(Gruen) ? Gruen : l.Contains(Gelb) ? Gelb : Rot;
    }
}

/// <summary>Vergleich von Versionsnummern MAJOR.MINOR.PATCH.</summary>
public static class Versionen
{
    public static bool Kleiner(string a, string b)
    {
        static int[] Teile(string v) => [.. v.Split('+', '-')[0].Split('.').Take(3).Select(t => int.TryParse(t, out var n) ? n : 0)];
        var x = Teile(a);
        var y = Teile(b);
        for (var i = 0; i < 3; i++)
        {
            var p = i < x.Length ? x[i] : 0;
            var q = i < y.Length ? y[i] : 0;
            if (p != q)
            {
                return p < q;
            }
        }

        return false;
    }
}

/// <summary>Einstellungen der Erreichbarkeit und des Probealarms (ER-03, ER-05).</summary>
public sealed class Erreichbarkeitseinstellungen : Entity<Guid>, IMandantGebunden
{
    public const string WocheJede = "woche";
    public const string WocheZweite = "zweiwochen";
    public const string WocheVierte = "vierwochen";
    public const string Monat = "monat";

    private List<Guid> _gruppen = [];

    private Erreichbarkeitseinstellungen(Guid id)
        : base(id)
    {
        Rhythmus = WocheJede;
        Stufe = "Normal";
    }

    // Für EF Core
    private Erreichbarkeitseinstellungen()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public bool StillerTest { get; private set; } = true;

    /// <summary>Abstand der stillen Tests (1 bis 30 Tage).</summary>
    public int TestTage { get; private set; } = 7;

    /// <summary>Apps darunter gelten als eingeschränkt.</summary>
    public string? Mindestversion { get; private set; }

    public DateTimeOffset? LetzterTest { get; private set; }

    public bool Probealarm { get; private set; }

    /// <summary>Wochentag 0 (Sonntag) bis 6.</summary>
    public int Wochentag { get; private set; } = 6;

    /// <summary>Uhrzeit in Minuten nach Mitternacht (Ortszeit).</summary>
    public int Uhrzeit { get; private set; } = 600;

    public string Rhythmus { get; private set; }

    /// <summary>Beim Rhythmus «monat»: 1 bis 4 = erster bis vierter, 5 = letzter Wochentag des Monats.</summary>
    public int MonatsWoche { get; private set; } = 1;

    /// <summary>Bezugswoche für «jede zweite» und «jede vierte» Woche.</summary>
    public DateOnly Bezug { get; private set; } = new(2026, 1, 5);

    public string Stufe { get; private set; }

    /// <summary>Gewählte Einsatzgruppen; leer = alle aktiven Personen.</summary>
    public IReadOnlyList<Guid> Gruppen => _gruppen;

    public DateTimeOffset? LetzterProbealarm { get; private set; }

    public static Erreichbarkeitseinstellungen Neu() => new(Guid.CreateVersion7());

    public Result Aendern(Erreichbarkeitswerte w, DateOnly heute)
    {
        if (w.TestTage is < 1 or > 30 || w.Wochentag is < 0 or > 6 || w.Uhrzeit is < 0 or >= 1440 || w.MonatsWoche is < 1 or > 5)
        {
            return Fehler.Validierung("erreichbarkeit.bereich", "Ein Wert liegt ausserhalb des erlaubten Bereichs.");
        }

        if (w.Rhythmus is not (WocheJede or WocheZweite or WocheVierte or Monat) || w.Stufe is not ("Kritisch" or "Hoch" or "Normal" or "Leise"))
        {
            return Fehler.Validierung("erreichbarkeit.wahl", "Unbekannter Rhythmus oder unbekannte Stufe.");
        }

        var mindest = string.IsNullOrWhiteSpace(w.Mindestversion) ? null : w.Mindestversion.Trim();
        if (mindest is not null && !System.Text.RegularExpressions.Regex.IsMatch(mindest, @"^\d{1,4}(\.\d{1,4}){0,2}$", System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromMilliseconds(50)))
        {
            return Fehler.Validierung("erreichbarkeit.version", "Mindestversion als 1.2.3.");
        }

        // Neuer Rhythmus: die Woche der Änderung ist die Bezugswoche
        if (w.Rhythmus != Rhythmus || w.Wochentag != Wochentag)
        {
            Bezug = heute.AddDays(-(((int)heute.DayOfWeek + 6) % 7));
        }

        StillerTest = w.StillerTest;
        TestTage = w.TestTage;
        Mindestversion = mindest;
        Probealarm = w.Probealarm;
        Wochentag = w.Wochentag;
        Uhrzeit = w.Uhrzeit;
        Rhythmus = w.Rhythmus;
        MonatsWoche = w.MonatsWoche;
        Stufe = w.Stufe;
        _gruppen = (w.Gruppen ?? []).Distinct().ToList();
        return Result.Erfolg();
    }

    public bool TestFaellig(DateTimeOffset jetzt) => StillerTest && (LetzterTest is null || jetzt >= LetzterTest.Value.AddDays(TestTage));

    public void TestGesendet(DateTimeOffset jetzt) => LetzterTest = jetzt;

    public void ProbealarmAusgeloest(DateTimeOffset faelligkeit) => LetzterProbealarm = faelligkeit;

    /// <summary>
    /// Die letzte Fälligkeit des Probealarms bis <paramref name="jetzt"/>, falls sie noch nicht ausgelöst wurde und
    /// höchstens 2 Stunden zurückliegt (ER-05).
    /// </summary>
    public DateTimeOffset? ProbealarmFaellig(DateTimeOffset jetzt, TimeZoneInfo zone)
    {
        if (!Probealarm)
        {
            return null;
        }

        var letzte = Probealarmplan.Termine(this, zone, DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(jetzt, zone).Date).AddDays(-1), 2)
            .Where(t => t <= jetzt).OrderByDescending(t => t).FirstOrDefault();
        return letzte != default && jetzt - letzte <= TimeSpan.FromHours(2) && (LetzterProbealarm is null || LetzterProbealarm < letzte) ? letzte : null;
    }

    /// <summary>Nächster Termin nach <paramref name="jetzt"/> (ER-07).</summary>
    public DateTimeOffset? NaechsterProbealarm(DateTimeOffset jetzt, TimeZoneInfo zone) =>
        Probealarm
            ? Probealarmplan.Termine(this, zone, DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(jetzt, zone).Date), 70).FirstOrDefault(t => t > jetzt) is { } n && n != default ? n : null
            : null;
}

public sealed record Erreichbarkeitswerte(
    bool StillerTest,
    int TestTage,
    string? Mindestversion,
    bool Probealarm,
    int Wochentag,
    int Uhrzeit,
    string Rhythmus,
    int MonatsWoche,
    string Stufe,
    IReadOnlyList<Guid>? Gruppen);

/// <summary>Termine des Probealarms in Ortszeit, auch über die Sommerzeit gleich (ER-05).</summary>
public static class Probealarmplan
{
    public static IEnumerable<DateTimeOffset> Termine(Erreichbarkeitseinstellungen e, TimeZoneInfo zone, DateOnly ab, int tage)
    {
        for (var i = 0; i < tage; i++)
        {
            var tag = ab.AddDays(i);
            if ((int)tag.DayOfWeek != e.Wochentag || !Passt(e, tag))
            {
                continue;
            }

            var lokal = tag.ToDateTime(new TimeOnly(e.Uhrzeit / 60, e.Uhrzeit % 60), DateTimeKind.Unspecified);
            // Eine Uhrzeit in der Lücke der Zeitumstellung gilt eine Stunde später
            if (zone.IsInvalidTime(lokal))
            {
                lokal = lokal.AddHours(1);
            }

            yield return new DateTimeOffset(lokal, zone.GetUtcOffset(lokal));
        }
    }

    private static bool Passt(Erreichbarkeitseinstellungen e, DateOnly tag)
    {
        switch (e.Rhythmus)
        {
            case Erreichbarkeitseinstellungen.Monat:
                var nummer = ((tag.Day - 1) / 7) + 1;
                var letzter = tag.AddDays(7).Month != tag.Month;
                return e.MonatsWoche == 5 ? letzter : nummer == e.MonatsWoche;
            case Erreichbarkeitseinstellungen.WocheZweite:
            case Erreichbarkeitseinstellungen.WocheVierte:
                var montag = tag.AddDays(-(((int)tag.DayOfWeek + 6) % 7));
                var wochen = (montag.DayNumber - e.Bezug.DayNumber) / 7;
                var n = e.Rhythmus == Erreichbarkeitseinstellungen.WocheZweite ? 2 : 4;
                return ((wochen % n) + n) % n == 0;
            default:
                return true;
        }
    }
}
