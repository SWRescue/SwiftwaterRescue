namespace Swiftwater.Geodaten.Domain;

/// <summary>Punkt in WGS84 (Grad).</summary>
public readonly record struct Punkt(double Breite, double Laenge)
{
    public bool Gueltig => double.IsFinite(Breite) && double.IsFinite(Laenge) && Math.Abs(Breite) <= 90 && Math.Abs(Laenge) <= 180;
}

/// <summary>Einfache Rechnungen auf der Kugel, wie in der bisherigen Version (hav, lineMid).</summary>
public static class Geometrie
{
    private const double Erddurchmesser = 12_742_000;

    /// <summary>Distanz in Metern (Haversine).</summary>
    public static double Distanz(Punkt a, Punkt b)
    {
        var p1 = Grad(a.Breite);
        var p2 = Grad(b.Breite);
        var dp = p2 - p1;
        var dl = Grad(b.Laenge - a.Laenge);
        var x = (Math.Sin(dp / 2) * Math.Sin(dp / 2)) + (Math.Cos(p1) * Math.Cos(p2) * Math.Sin(dl / 2) * Math.Sin(dl / 2));
        return Erddurchmesser * Math.Asin(Math.Min(1, Math.Sqrt(x)));
    }

    /// <summary>Punkt bei der halben Länge einer Linie.</summary>
    public static Punkt Linienmitte(IReadOnlyList<Punkt> punkte)
    {
        ArgumentNullException.ThrowIfNull(punkte);
        var d = new double[punkte.Count];
        for (var i = 1; i < punkte.Count; i++)
        {
            d[i] = d[i - 1] + Distanz(punkte[i - 1], punkte[i]);
        }

        var halb = d[^1] / 2;
        for (var i = 1; i < punkte.Count; i++)
        {
            if (d[i] >= halb)
            {
                var f = d[i] > d[i - 1] ? (halb - d[i - 1]) / (d[i] - d[i - 1]) : 0;
                return new Punkt(
                    Runden(punkte[i - 1].Breite + ((punkte[i].Breite - punkte[i - 1].Breite) * f)),
                    Runden(punkte[i - 1].Laenge + ((punkte[i].Laenge - punkte[i - 1].Laenge) * f)));
            }
        }

        return punkte[0];
    }

    /// <summary>Höchstens <paramref name="anzahl"/> Punkte, gleichmässig ausgedünnt; Anfang und Ende bleiben.</summary>
    public static IReadOnlyList<Punkt> Ausduennen(IReadOnlyList<Punkt> punkte, int anzahl = 200)
    {
        ArgumentNullException.ThrowIfNull(punkte);
        if (punkte.Count <= anzahl)
        {
            return punkte;
        }

        var ergebnis = new Punkt[anzahl];
        for (var i = 0; i < anzahl; i++)
        {
            ergebnis[i] = punkte[(int)Math.Round(i * (punkte.Count - 1) / (double)(anzahl - 1), MidpointRounding.AwayFromZero)];
        }

        return ergebnis;
    }

    /// <summary>Schneiden sich die Strecken p1–p2 und q1–q2? Eben gerechnet, genügt für kurze Abschnitte.</summary>
    public static bool Schneiden(Punkt p1, Punkt p2, Punkt q1, Punkt q2)
    {
        static double O(Punkt a, Punkt b, Punkt c) =>
            ((b.Laenge - a.Laenge) * (c.Breite - a.Breite)) - ((b.Breite - a.Breite) * (c.Laenge - a.Laenge));
        var d1 = O(q1, q2, p1);
        var d2 = O(q1, q2, p2);
        var d3 = O(p1, p2, q1);
        var d4 = O(p1, p2, q2);
        return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
    }

    public static double Runden(double wert, int stellen = 7) => Math.Round(wert, stellen, MidpointRounding.AwayFromZero);

    private static double Grad(double wert) => wert * Math.PI / 180;
}
