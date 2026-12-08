using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Domain;

/// <summary>Punkt in WGS84.</summary>
public readonly record struct Koordinate(double Breite, double Laenge)
{
    public bool Gueltig => double.IsFinite(Breite) && double.IsFinite(Laenge) && Math.Abs(Breite) <= 90 && Math.Abs(Laenge) <= 180;
}

/// <summary>Form einer Markierung oder eines festen Standorts (MB-01, MB-08, MB-11, MB-12).</summary>
public enum Form
{
    Punkt,
    Bereich,
    Linie,
}

/// <summary>Prüfen und Kennzahlen der Geometrien; gespeichert als Liste von Punkten (ADR 0020).</summary>
public static class Geometrie
{
    public const int MaxPunkte = 200;
    private const double Erddurchmesser = 12_742_000;

    public static double Runden(double wert, int stellen = 7) => Math.Round(wert, stellen, MidpointRounding.AwayFromZero);

    /// <summary>Luftlinie in Metern (Haversine).</summary>
    public static double Distanz(Koordinate a, Koordinate b)
    {
        static double Rad(double g) => g * Math.PI / 180;
        var dB = Rad(b.Breite - a.Breite);
        var dL = Rad(b.Laenge - a.Laenge);
        var h = (Math.Sin(dB / 2) * Math.Sin(dB / 2)) + (Math.Cos(Rad(a.Breite)) * Math.Cos(Rad(b.Breite)) * Math.Sin(dL / 2) * Math.Sin(dL / 2));
        return Erddurchmesser * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }

    public static double Laenge(IReadOnlyList<Koordinate> punkte)
    {
        var m = 0d;
        for (var i = 1; i < punkte.Count; i++)
        {
            m += Distanz(punkte[i - 1], punkte[i]);
        }

        return m;
    }

    /// <summary>Fläche in Hektaren über eine lokale Projektion (Shoelace); reicht für Angaben im Log.</summary>
    public static double FlaecheHektaren(IReadOnlyList<Koordinate> punkte)
    {
        if (punkte.Count < 3)
        {
            return 0;
        }

        var k = 111_320 * Math.Cos(punkte[0].Breite * Math.PI / 180);
        var a = 0d;
        for (var i = 0; i < punkte.Count; i++)
        {
            var p = punkte[i];
            var q = punkte[(i + 1) % punkte.Count];
            a += (p.Laenge * k * q.Breite * 111_320) - (q.Laenge * k * p.Breite * 111_320);
        }

        return Math.Abs(a) / 2 / 10_000;
    }

    /// <summary>Bezugspunkt für Navigation und Listen: Punkt, Schwerpunkt der Eckpunkte bzw. Punkt auf halber Länge.</summary>
    public static Koordinate Mitte(Form form, IReadOnlyList<Koordinate> punkte)
    {
        switch (form)
        {
            case Form.Bereich:
                return new Koordinate(Runden(punkte.Average(p => p.Breite)), Runden(punkte.Average(p => p.Laenge)));
            case Form.Linie:
                var haelfte = Laenge(punkte) / 2;
                var bisher = 0d;
                for (var i = 1; i < punkte.Count; i++)
                {
                    var d = Distanz(punkte[i - 1], punkte[i]);
                    if (bisher + d >= haelfte)
                    {
                        var f = d > 0 ? (haelfte - bisher) / d : 0;
                        return new Koordinate(
                            Runden(punkte[i - 1].Breite + ((punkte[i].Breite - punkte[i - 1].Breite) * f)),
                            Runden(punkte[i - 1].Laenge + ((punkte[i].Laenge - punkte[i - 1].Laenge) * f)));
                    }

                    bisher += d;
                }

                return punkte[0];
            default:
                return punkte[0];
        }
    }

    /// <summary>Prüft die Punkte einer Form (Punkt 1, Linie 2–200, Bereich 3–200) und rundet auf 7 Stellen.</summary>
    public static Result<IReadOnlyList<Koordinate>> Pruefen(Form form, IReadOnlyList<Koordinate>? punkte)
    {
        punkte ??= [];
        if (punkte.Any(p => !p.Gueltig))
        {
            return Fehler.Validierung("lage.koordinaten_ungueltig", "Ungültige Koordinaten.");
        }

        var (min, max, text) = form switch
        {
            Form.Linie => (2, MaxPunkte, "Eine Linie braucht 2 bis 200 Punkte."),
            Form.Bereich => (3, MaxPunkte, "Ein Bereich braucht 3 bis 200 Punkte."),
            _ => (1, 1, "Für eine Markierung ist genau ein Punkt nötig."),
        };
        if (punkte.Count < min || punkte.Count > max)
        {
            return Fehler.Validierung("lage.punkte_anzahl", text);
        }

        return Result<IReadOnlyList<Koordinate>>.Erfolg([.. punkte.Select(p => new Koordinate(Runden(p.Breite), Runden(p.Laenge)))]);
    }
}
