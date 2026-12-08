using Swiftwater.SharedKernel;

namespace Swiftwater.Sicherheit.Domain;

/// <summary>Stufen einer Meldung wie im Einsatz-Kern (Push gemäss Stufe).</summary>
public static class Stufen
{
    public static IReadOnlyList<string> Alle { get; } = ["Kritisch", "Hoch", "Normal", "Leise", "Keine"];

    public static string Pruefen(string? stufe, string standard) => stufe is not null && Alle.Contains(stufe) ? stufe : standard;
}

/// <summary>Einstellungen des Notrufs (SO-06).</summary>
/// <param name="Empfaenger">«nahe» (Einsatzleitung und Teilnehmende im Umkreis), «leitung» oder «alle».</param>
/// <param name="UmkreisKm">Umkreis um den Notruf (0.1 bis 50 km).</param>
/// <param name="HaltenS">Dauer des Drückens (1 bis 5 s).</param>
/// <param name="CountdownS">Countdown vor dem Auslösen (0 bis 10 s, 0 = ohne).</param>
/// <param name="Bestaetigen">Vor dem Auslösen bestätigen.</param>
public sealed record Notrufvorgaben(string Empfaenger, double UmkreisKm, int HaltenS, int CountdownS, bool Bestaetigen)
{
    public static IReadOnlyList<string> Empfaengerarten { get; } = ["nahe", "leitung", "alle"];

    public static Notrufvorgaben Standard { get; } = new("nahe", 2, 2, 5, true);

    public Notrufvorgaben Normalisiert() => new(
        Empfaengerarten.Contains(Empfaenger) ? Empfaenger : Standard.Empfaenger,
        Math.Round(Math.Clamp(double.IsFinite(UmkreisKm) ? UmkreisKm : Standard.UmkreisKm, 0.1, 50), 1),
        Math.Clamp(HaltenS, 1, 5),
        Math.Clamp(CountdownS, 0, 10),
        Bestaetigen);
}

/// <summary>Einstellungen der Wasserzeit (WZT-03, WZT-06, WZT-07, WZT-11).</summary>
/// <param name="Baender">Grenzen der Wassertemperatur in °C, aufsteigend (höchstens 8).</param>
/// <param name="Minuten">Richtwert in Minuten je Kälteschutz und Temperaturstufe (eine Stufe mehr als Grenzen).</param>
/// <param name="Aus">Nicht angebotene Kälteschutze.</param>
/// <param name="Standard">Vorgabe der Organisation.</param>
/// <param name="VorwarnungProzent">Vorwarnung ab diesem Anteil des Richtwerts (50 bis 95).</param>
/// <param name="Stufe">Stufe der Meldungen.</param>
/// <param name="Automatisch">Aufenthalt im Wasser über den Standort erkennen.</param>
/// <param name="AutomatischS">So lange nahe am Wasser, bis die Wasserzeit startet (10 bis 600 s).</param>
/// <param name="StoppS">So lange weg vom Wasser, bis eine automatische Wasserzeit endet (30 bis 1800 s).</param>
/// <param name="AbstandM">Abstand zur Gewässerachse, der als «im Wasser» gilt (5 bis 80 m).</param>
/// <param name="UmkreisKm">Umkreis für die Messstation der Wassertemperatur (1 bis 100 km).</param>
public sealed record Wasserzeitvorgaben(
    IReadOnlyList<double> Baender,
    IReadOnlyDictionary<string, IReadOnlyList<int>> Minuten,
    IReadOnlyList<string> Aus,
    string Standard,
    int VorwarnungProzent,
    string Stufe,
    bool Automatisch,
    int AutomatischS,
    int StoppS,
    int AbstandM,
    int UmkreisKm)
{
    public const string Ohne = "none";
    public const string Nass = "wet";
    public const string Trocken = "dry";

    /// <summary>Kälteschutze: ohne, Neoprenanzug, Trockenanzug.</summary>
    public static IReadOnlyList<string> Kaelteschutze { get; } = [Ohne, Nass, Trocken];

    public static Wasserzeitvorgaben Vorgabe { get; } = new(
        [5, 10, 15, 20],
        new Dictionary<string, IReadOnlyList<int>>
        {
            [Ohne] = [5, 10, 15, 30, 45],
            [Nass] = [15, 20, 30, 45, 60],
            [Trocken] = [30, 45, 60, 75, 90],
        },
        [],
        Nass,
        75,
        "Hoch",
        true,
        60,
        120,
        20,
        20);

    /// <summary>Angebotene Kälteschutze.</summary>
    public IReadOnlyList<string> Angeboten => [.. Kaelteschutze.Where(k => !Aus.Contains(k))];

    public Result<Wasserzeitvorgaben> Pruefen()
    {
        var baender = (Baender ?? []).Where(double.IsFinite).Select(b => Math.Round(Math.Clamp(b, -2, 35), 1)).Distinct().Order().ToList();
        if (baender.Count is 0 or > 8)
        {
            return Fehler.Validierung("sicherheit.baender", "Eine bis acht Temperaturgrenzen angeben.");
        }

        var minuten = new Dictionary<string, IReadOnlyList<int>>();
        foreach (var k in Kaelteschutze)
        {
            var liste = Minuten?.GetValueOrDefault(k) ?? Vorgabe.Minuten[k];
            if (liste.Count != baender.Count + 1 || liste.Any(m => m is < 1 or > 600))
            {
                return Fehler.Validierung("sicherheit.minuten", "Je Kälteschutz einen Richtwert (1 bis 600 Minuten) pro Temperaturstufe angeben.");
            }

            minuten[k] = [.. liste];
        }

        var aus = (Aus ?? []).Where(Kaelteschutze.Contains).Distinct().ToList();
        if (aus.Count == Kaelteschutze.Count)
        {
            return Fehler.Validierung("sicherheit.kaelteschutz_aus", "Mindestens ein Kälteschutz muss angeboten werden.");
        }

        var standard = Kaelteschutze.Contains(Standard) && !aus.Contains(Standard) ? Standard : Kaelteschutze.First(k => !aus.Contains(k));
        return new Wasserzeitvorgaben(
            baender, minuten, aus, standard,
            Math.Clamp(VorwarnungProzent, 50, 95),
            Stufen.Pruefen(Stufe, "Hoch"),
            Automatisch,
            Math.Clamp(AutomatischS, 10, 600),
            Math.Clamp(StoppS, 30, 1800),
            Math.Clamp(AbstandM, 5, 80),
            Math.Clamp(UmkreisKm, 1, 100));
    }

    /// <summary>Richtwert in Sekunden; ohne Temperatur gilt die kälteste Stufe (WZT-03).</summary>
    public int RichtwertS(string kaelteschutz, double? grad)
    {
        var i = 0;
        if (grad is { } t)
        {
            i = Baender.Count;
            for (var n = 0; n < Baender.Count; n++)
            {
                if (t < Baender[n])
                {
                    i = n;
                    break;
                }
            }
        }

        var m = Minuten.GetValueOrDefault(kaelteschutz) ?? Minuten[Standard];
        return 60 * m[Math.Min(i, m.Count - 1)];
    }

    /// <summary>0 = im Rahmen, 1 = Vorwarnung, 2 = Richtwert erreicht (WZT-06).</summary>
    public int Warnstufe(TimeSpan dauer, int richtwertS)
    {
        var p = richtwertS > 0 ? 100 * dauer.TotalSeconds / richtwertS : 0;
        return p >= 100 ? 2 : p >= VorwarnungProzent ? 1 : 0;
    }
}

/// <summary>Einstellungen des Totmanns (TM-07).</summary>
/// <param name="Rollen">Überwachte Spezialrollen.</param>
/// <param name="Optionen">Überwachte Einrückoptionen.</param>
/// <param name="Wasser">Personen mit laufender Wasserzeit überwachen.</param>
/// <param name="StillMin">Stillstand nach so vielen Minuten (1 bis 60).</param>
/// <param name="StillM">Bewegung unter diesem Abstand gilt als Stillstand (5 bis 200 m).</param>
/// <param name="AntwortS">Zeit für die Antwort der Person (15 bis 600 s).</param>
/// <param name="NotrufS">Danach Notruf (0 bis 1800 s, 0 = nie).</param>
/// <param name="Verloren">Fehlende Standortmeldungen melden.</param>
/// <param name="VerlorenMin">Ohne Standort nach so vielen Minuten (1 bis 60).</param>
/// <param name="VerlorenStufe">Stufe der Meldung an die Einsatzleitung.</param>
/// <param name="Bewegung">Bewegungssensor des Geräts zählt als Bewegung.</param>
public sealed record Totmannvorgaben(
    IReadOnlyList<Guid> Rollen,
    IReadOnlyList<Guid> Optionen,
    bool Wasser,
    int StillMin,
    int StillM,
    int AntwortS,
    int NotrufS,
    bool Verloren,
    int VerlorenMin,
    string VerlorenStufe,
    bool Bewegung)
{
    public static Totmannvorgaben Vorgabe { get; } = new([], [], true, 5, 20, 60, 60, true, 5, "Normal", true);

    public Totmannvorgaben Normalisiert() => new(
        [.. (Rollen ?? []).Distinct().Take(100)],
        [.. (Optionen ?? []).Distinct().Take(100)],
        Wasser,
        Math.Clamp(StillMin, 1, 60),
        Math.Clamp(StillM, 5, 200),
        Math.Clamp(AntwortS, 15, 600),
        Math.Clamp(NotrufS, 0, 1800),
        Verloren,
        Math.Clamp(VerlorenMin, 1, 60),
        Stufen.Pruefen(VerlorenStufe, "Normal"),
        Bewegung);
}

/// <summary>Einstellungen der Sicherheit je Organisation; eine Zeile je Mandant.</summary>
public sealed class Sicherheitseinstellungen : Entity<Guid>, IMandantGebunden
{
    private Sicherheitseinstellungen(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Sicherheitseinstellungen()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Notrufvorgaben Notruf { get; private set; } = Notrufvorgaben.Standard;

    public Wasserzeitvorgaben Wasserzeit { get; private set; } = Wasserzeitvorgaben.Vorgabe;

    public Totmannvorgaben Totmann { get; private set; } = Totmannvorgaben.Vorgabe;

    public static Sicherheitseinstellungen Neu() => new(Guid.CreateVersion7());

    public Result Aendern(Notrufvorgaben notruf, Wasserzeitvorgaben wasserzeit, Totmannvorgaben totmann)
    {
        var w = wasserzeit.Pruefen();
        if (!w.IstErfolg)
        {
            return w.Fehler;
        }

        Notruf = notruf.Normalisiert();
        Wasserzeit = w.Wert;
        Totmann = totmann.Normalisiert();
        return Result.Erfolg();
    }
}

/// <summary>Persönliche Vorgabe und zuletzt gewählter Kälteschutz (WZT-02).</summary>
public sealed class Kaelteschutzvorgabe : Entity<Guid>, IMandantGebunden
{
    private Kaelteschutzvorgabe(Guid id, Guid kontoId)
        : base(id) => KontoId = kontoId;

    // Für EF Core
    private Kaelteschutzvorgabe()
        : this(Guid.Empty, Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid KontoId { get; private set; }

    /// <summary>Im Profil gewählt; leer = keine.</summary>
    public string? Vorgabe { get; private set; }

    /// <summary>Zuletzt im Einsatz verwendet.</summary>
    public string? Zuletzt { get; private set; }

    public static Kaelteschutzvorgabe Neu(Guid kontoId) => new(Guid.CreateVersion7(), kontoId);

    public Result VorgabeSetzen(string? wert)
    {
        if (wert is not null && !Wasserzeitvorgaben.Kaelteschutze.Contains(wert))
        {
            return Wasserzeitregel.Ungueltig;
        }

        Vorgabe = wert;
        return Result.Erfolg();
    }

    public void Verwendet(string wert) => Zuletzt = wert;
}
