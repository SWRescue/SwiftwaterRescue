using Swiftwater.SharedKernel;

namespace Swiftwater.Umwelt.Domain;

/// <summary>Gefahrentyp von MeteoAlarm («awareness_type») mit Vorwahl (UW-02).</summary>
/// <param name="Schluessel">Stabiler Schlüssel in Einstellungen und Oberfläche.</param>
/// <param name="Nummer">Nummer im Feed.</param>
/// <param name="Standard">Ohne Einstellung eingeschaltet.</param>
public sealed record Unwettertyp(string Schluessel, int Nummer, bool Standard);

/// <summary>Kataloge und Regeln der Unwetterwarnungen (UW-01 bis UW-06).</summary>
public static class Unwetter
{
    public const int MindeststufeStandard = 2;
    public const int UmkreisHoechstens = 30;

    /// <summary>Bezugspunkte der Einsatzkräfte gelten so lange als aktuell.</summary>
    public static readonly TimeSpan StandortAlter = TimeSpan.FromHours(2);

    public static readonly IReadOnlyList<Unwettertyp> Typen =
    [
        new("gewitter", 3, true),
        new("regen", 10, true),
        new("hochwasser", 12, true),
        new("regen_hochwasser", 13, true),
        new("wind", 1, true),
        new("schnee", 2, false),
        new("nebel", 4, false),
        new("hitze", 5, false),
        new("kaelte", 6, false),
        new("waldbrand", 8, false),
        new("lawinen", 9, false),
    ];

    public static IReadOnlyList<string> StandardTypen => [.. Typen.Where(t => t.Standard).Select(t => t.Schluessel)];

    public static string? TypZuNummer(int nummer) => Typen.FirstOrDefault(t => t.Nummer == nummer)?.Schluessel;

    /// <summary>Stufe aus «awareness_level» (Stufe 1 entfällt); Stufe 4 mit Schwere «Extreme» wird Stufe 5 (UW-02).</summary>
    public static int? Stufe(int level, string? schwere)
    {
        if (level < 2)
        {
            return null;
        }

        return level >= 4 && schwere == "Extreme" ? 5 : Math.Min(level, 5);
    }

    /// <summary>Ring mit Douglas-Peucker in Grad vereinfachen (genügt für die Anzeige), Koordinaten auf 4 Stellen.</summary>
    public static IReadOnlyList<Punkt> Vereinfachen(IReadOnlyList<Punkt> ring, double toleranz = 0.0015)
    {
        static Punkt R(Punkt p) => new(Math.Round(p.Breite, 4), Math.Round(p.Laenge, 4));
        if (ring.Count < 8)
        {
            return [.. ring.Select(R)];
        }

        var behalten = new bool[ring.Count];
        behalten[0] = behalten[^1] = true;
        var stapel = new Stack<(int A, int B)>();
        stapel.Push((0, ring.Count - 1));
        while (stapel.Count > 0)
        {
            var (a, b) = stapel.Pop();
            var dx = ring[b].Laenge - ring[a].Laenge;
            var dy = ring[b].Breite - ring[a].Breite;
            var l = Math.Sqrt((dx * dx) + (dy * dy));
            var max = 0.0;
            var mi = -1;
            for (var i = a + 1; i < b; i++)
            {
                var d = l > 0
                    ? Math.Abs((dy * (ring[i].Laenge - ring[a].Laenge)) - (dx * (ring[i].Breite - ring[a].Breite))) / l
                    : Math.Sqrt(Math.Pow(ring[i].Breite - ring[a].Breite, 2) + Math.Pow(ring[i].Laenge - ring[a].Laenge, 2));
                if (d > max)
                {
                    max = d;
                    mi = i;
                }
            }

            if (mi >= 0 && max > toleranz)
            {
                behalten[mi] = true;
                stapel.Push((a, mi));
                stapel.Push((mi, b));
            }
        }

        var o = ring.Where((_, i) => behalten[i]).Select(R).ToList();
        return o.Count >= 4 ? o : [.. ring.Select(R)];
    }
}

/// <summary>Punkt in WGS84.</summary>
public readonly record struct Punkt(double Breite, double Laenge);

/// <summary>Texte einer Warnung in einer Sprache, unverändert von MeteoSchweiz (UW-01).</summary>
public sealed record Unwettertext(string Ereignis, string Titel, string Beschreibung, string Anweisung);

/// <summary>Warngebiet mit vereinfachten Ringen und Umriss.</summary>
public sealed record Warngebiet(string Schluessel, string Name, IReadOnlyList<IReadOnlyList<Punkt>> Ringe)
{
    private readonly (double S, double W, double N, double O) _umriss = Umriss(Ringe);

    /// <summary>Abstand eines Punkts in Metern: 0 innen, sonst zur nächsten Kante; über <paramref name="maxM"/> unendlich.</summary>
    public double Abstand(double breite, double laenge, double maxM)
    {
        var g = maxM / 111000;
        if (breite < _umriss.S - g || breite > _umriss.N + g || laenge < _umriss.W - (g * 1.5) || laenge > _umriss.O + (g * 1.5))
        {
            return double.PositiveInfinity;
        }

        if (Ringe.Any(r => Innen(breite, laenge, r)))
        {
            return 0;
        }

        if (maxM <= 0)
        {
            return double.PositiveInfinity;
        }

        var m = Ringe.Select(r => KanteAbstand(breite, laenge, r)).DefaultIfEmpty(double.PositiveInfinity).Min();
        return m <= maxM ? m : double.PositiveInfinity;
    }

    /// <summary>Kürzester Abstand zu den Kanten eines Rings in Metern (lokal eben gerechnet, genügt bis einige 10 km).</summary>
    private static double KanteAbstand(double breite, double laenge, IReadOnlyList<Punkt> ring)
    {
        const double MeterJeGrad = 111195;
        var kx = MeterJeGrad * Math.Cos(breite * Math.PI / 180);
        var min = double.PositiveInfinity;
        for (var i = 0; i < ring.Count; i++)
        {
            var a = ring[i];
            var b = ring[(i + 1) % ring.Count];
            var (ax, ay) = ((a.Laenge - laenge) * kx, (a.Breite - breite) * MeterJeGrad);
            var (bx, by) = ((b.Laenge - laenge) * kx, (b.Breite - breite) * MeterJeGrad);
            var (dx, dy) = (bx - ax, by - ay);
            var l2 = (dx * dx) + (dy * dy);
            var t = l2 > 0 ? Math.Clamp(-((ax * dx) + (ay * dy)) / l2, 0, 1) : 0;
            var (px, py) = (ax + (t * dx), ay + (t * dy));
            min = Math.Min(min, Math.Sqrt((px * px) + (py * py)));
        }

        return min;
    }

    /// <summary>Punkt im Ring (Strahlverfahren).</summary>
    public static bool Innen(double breite, double laenge, IReadOnlyList<Punkt> ring)
    {
        var innen = false;
        for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
        {
            var (yi, xi) = (ring[i].Breite, ring[i].Laenge);
            var (yj, xj) = (ring[j].Breite, ring[j].Laenge);
            var dy = yj - yi;
            if ((yi > breite) != (yj > breite) && laenge < ((xj - xi) * (breite - yi) / (dy == 0 ? 1e-12 : dy)) + xi)
            {
                innen = !innen;
            }
        }

        return innen;
    }

    private static (double, double, double, double) Umriss(IReadOnlyList<IReadOnlyList<Punkt>> ringe)
    {
        var alle = ringe.SelectMany(r => r).ToList();
        return alle.Count == 0 ? (0, 0, 0, 0) : (alle.Min(p => p.Breite), alle.Min(p => p.Laenge), alle.Max(p => p.Breite), alle.Max(p => p.Laenge));
    }
}

/// <summary>Eine Warnung aus dem Feed (UW-01).</summary>
/// <param name="Id">Kennung von MeteoAlarm.</param>
/// <param name="Typ">Schlüssel aus <see cref="Unwetter.Typen"/>.</param>
/// <param name="Stufe">2 bis 5.</param>
/// <param name="Beginn">Gültig ab.</param>
/// <param name="Ende">Gültig bis.</param>
/// <param name="Gebiet">Bezeichnung der Warngebiete.</param>
/// <param name="Gebiete">Schlüssel der Warngebiete.</param>
/// <param name="Texte">Nach Sprache (de, fr, it, en).</param>
public sealed record Unwetterwarnung(
    string Id,
    string Typ,
    int Stufe,
    DateTimeOffset? Beginn,
    DateTimeOffset? Ende,
    string Gebiet,
    IReadOnlyList<string> Gebiete,
    IReadOnlyDictionary<string, Unwettertext> Texte)
{
    /// <summary>Schlüssel für «neu oder höher»: MeteoSchweiz ersetzt Warnungen bei Änderungen durch neue mit anderer Kennung (UW-05).</summary>
    public string Meldeschluessel => $"{Typ}|{Gebiet}";

    public bool Aktuell(DateTimeOffset jetzt) => Ende is null || Ende > jetzt;
}

/// <summary>Stand der Warnungen aus der Quelle (ein Abruf für den ganzen Server).</summary>
public sealed record Unwetterdaten(
    IReadOnlyList<Unwetterwarnung> Warnungen,
    IReadOnlyDictionary<string, Warngebiet> Gebiete,
    DateTimeOffset? Abgerufen,
    bool Erreichbar)
{
    public static readonly Unwetterdaten Keine = new([], new Dictionary<string, Warngebiet>(), null, false);

    /// <summary>Aktuelle Warnungen der eingeschalteten Typen ab der Mindeststufe (UW-02).</summary>
    public IReadOnlyList<Unwetterwarnung> Gefiltert(Unwettereinstellungen e, DateTimeOffset jetzt) =>
        [.. Warnungen.Where(w => e.Typen.Contains(w.Typ) && w.Stufe >= e.Mindeststufe && w.Aktuell(jetzt))];

    /// <summary>Warnungen, deren Gebiet einen Bezugspunkt berührt (mit Umkreis); je Warnung, ob ein PLS bzw. Einsatzkräfte betroffen sind (UW-04).</summary>
    public IReadOnlyList<(Unwetterwarnung Warnung, bool Pls, bool Kraefte)> Betroffen(
        IReadOnlyList<Unwetterwarnung> warnungen,
        IReadOnlyList<Punkt> pls,
        IReadOnlyList<Punkt> kraefte,
        int umkreisKm)
    {
        var m = umkreisKm * 1000.0;
        bool Trifft(Unwetterwarnung w, IReadOnlyList<Punkt> punkte) =>
            w.Gebiete.Any(k => Gebiete.TryGetValue(k, out var g) && punkte.Any(p => g.Abstand(p.Breite, p.Laenge, m) <= m));
        return [.. warnungen.Select(w => (w, Trifft(w, pls), Trifft(w, kraefte))).Where(x => x.Item2 || x.Item3)];
    }
}

/// <summary>Einstellungen «Unwetterwarnungen» des Mandanten (UW-02, UW-05 bis UW-07).</summary>
public sealed class Unwettereinstellungen : Entity<Guid>, IMandantGebunden
{
    private List<string> _typen = [.. Unwetter.StandardTypen];

    private Unwettereinstellungen(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Unwettereinstellungen()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    /// <summary>Eingeschaltete Gefahrentypen.</summary>
    public IReadOnlyList<string> Typen => _typen;

    /// <summary>Mindeststufe 2 bis 5.</summary>
    public int Mindeststufe { get; private set; } = Unwetter.MindeststufeStandard;

    /// <summary>Warnungen auch ohne Einsatz auf der Karte (UW-06).</summary>
    public bool OhneEinsatz { get; private set; } = true;

    /// <summary>Neue oder höhere Warnungen den Teilnehmenden melden (UW-05).</summary>
    public bool Melden { get; private set; } = true;

    /// <summary>Umkreis um die Bezugspunkte (0 bis 30 km).</summary>
    public int UmkreisKm { get; private set; }

    public static Unwettereinstellungen Neu() => new(Guid.CreateVersion7());

    public Result Aendern(IEnumerable<string> typen, int mindeststufe, bool ohneEinsatz, bool melden, int umkreisKm)
    {
        var liste = typen.Distinct(StringComparer.Ordinal).ToList();
        if (liste.Any(t => Unwetter.Typen.All(x => x.Schluessel != t)))
        {
            return Fehler.Validierung("unwetter.typ", "Unbekannter Gefahrentyp.");
        }

        if (mindeststufe is < 2 or > 5)
        {
            return Fehler.Validierung("unwetter.stufe", "Die Mindeststufe muss zwischen 2 und 5 liegen.");
        }

        if (umkreisKm is < 0 or > Unwetter.UmkreisHoechstens)
        {
            return Fehler.Validierung("unwetter.umkreis", "Der Umkreis muss zwischen 0 und 30 km liegen.");
        }

        _typen = [.. Unwetter.Typen.Select(t => t.Schluessel).Where(liste.Contains)];
        Mindeststufe = mindeststufe;
        OhneEinsatz = ohneEinsatz;
        Melden = melden;
        UmkreisKm = umkreisKm;
        return Result.Erfolg();
    }
}

/// <summary>Im Einsatz gemeldete Warnung (Gefahrentyp und Gebiet) mit der höchsten gemeldeten Stufe (UW-05).</summary>
public sealed class Unwettermeldung : Entity<Guid>, IMandantGebunden
{
    private Unwettermeldung(Guid id, Guid einsatzId, string schluessel, int stufe, DateTimeOffset? bis)
        : base(id)
    {
        EinsatzId = einsatzId;
        Schluessel = schluessel;
        Stufe = stufe;
        Bis = bis;
    }

    // Für EF Core
    private Unwettermeldung()
        : base(Guid.Empty) => Schluessel = string.Empty;

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    /// <summary>Gefahrentyp und Gebiet (<see cref="Unwetterwarnung.Meldeschluessel"/>).</summary>
    public string Schluessel { get; private set; }

    public int Stufe { get; private set; }

    public DateTimeOffset? Bis { get; private set; }

    public static Unwettermeldung Neu(Guid einsatzId, Unwetterwarnung w) =>
        new(Guid.CreateVersion7(), einsatzId, Kuerzen(w.Meldeschluessel), w.Stufe, w.Ende);

    public static string Kuerzen(string s) => s.Length > 250 ? s[..250] : s;

    /// <summary>Abgelaufen: eine spätere Warnung im selben Gebiet gilt wieder als neu.</summary>
    public bool Abgelaufen(DateTimeOffset jetzt) => Bis is { } b && b <= jetzt;

    /// <summary>Neue Warnung im selben Gebiet: höhere Stufe übernehmen, Ende nachführen.</summary>
    public void Nachfuehren(Unwetterwarnung w, bool neu)
    {
        Stufe = neu ? w.Stufe : Math.Max(Stufe, w.Stufe);
        Bis = w.Ende;
    }
}
