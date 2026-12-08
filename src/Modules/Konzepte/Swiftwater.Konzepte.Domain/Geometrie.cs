namespace Swiftwater.Konzepte.Domain;

/// <summary>Einfache Geometrie für den Geltungsbereich (lokal eben genähert; genügt für Abschnitte bis einige Kilometer).</summary>
public static class Geometrie
{
    private const double Erdradius = 6371000;

    /// <summary>Gültige WGS84-Koordinate [Breite, Länge].</summary>
    public static bool Gueltig(double[]? p) =>
        p is { Length: 2 } && double.IsFinite(p[0]) && double.IsFinite(p[1]) && p[0] is >= -90 and <= 90 && p[1] is >= -180 and <= 180;

    /// <summary>Liegt der Punkt im Polygon (Strahlverfahren)?</summary>
    public static bool ImPolygon(IReadOnlyList<double[]> polygon, double breite, double laenge)
    {
        ArgumentNullException.ThrowIfNull(polygon);
        var drin = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            var (bi, li, bj, lj) = (polygon[i][0], polygon[i][1], polygon[j][0], polygon[j][1]);
            if ((bi > breite) != (bj > breite) && laenge < ((lj - li) * (breite - bi) / (bj - bi)) + li)
            {
                drin = !drin;
            }
        }

        return drin;
    }

    /// <summary>Kürzester Abstand in Metern vom Punkt zu einer Linie.</summary>
    public static double AbstandZurLinie(IReadOnlyList<double[]> linie, double breite, double laenge)
    {
        ArgumentNullException.ThrowIfNull(linie);
        var k = Math.Cos(breite * Math.PI / 180);
        (double X, double Y) Eben(double[] p) => ((p[1] - laenge) * k * Math.PI / 180 * Erdradius, (p[0] - breite) * Math.PI / 180 * Erdradius);
        var best = double.MaxValue;
        for (var i = 0; i < linie.Count; i++)
        {
            var a = Eben(linie[i]);
            if (linie.Count == 1)
            {
                return Math.Sqrt((a.X * a.X) + (a.Y * a.Y));
            }

            if (i == 0)
            {
                continue;
            }

            var b = Eben(linie[i - 1]);
            var (dx, dy) = (b.X - a.X, b.Y - a.Y);
            var l2 = (dx * dx) + (dy * dy);
            var t = l2 == 0 ? 0 : Math.Clamp(-((a.X * dx) + (a.Y * dy)) / l2, 0, 1);
            var (x, y) = (a.X + (t * dx), a.Y + (t * dy));
            best = Math.Min(best, Math.Sqrt((x * x) + (y * y)));
        }

        return best;
    }
}
