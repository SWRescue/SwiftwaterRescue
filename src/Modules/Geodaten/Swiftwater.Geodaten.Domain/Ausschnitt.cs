using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Swiftwater.SharedKernel;

namespace Swiftwater.Geodaten.Domain;

/// <summary>
/// Ausschnitt einer Abfrage des Gewässernetzes (SG-10): Umkreis um einen Punkt oder Rechteck, auf fünf Nachkommastellen
/// gerundet, damit gleiche Abfragen aller Geräte eines Einsatzes denselben Zwischenspeicher treffen.
/// </summary>
public sealed record Ausschnitt
{
    public const int RadiusMin = 100;
    public const int RadiusMax = 30_000;

    private Ausschnitt(int? radius, double breite, double laenge, double sued, double west, double nord, double ost)
    {
        Radius = radius;
        Breite = breite;
        Laenge = laenge;
        Sued = sued;
        West = west;
        Nord = nord;
        Ost = ost;
    }

    /// <summary>Radius in Metern beim Umkreis, sonst null (Rechteck).</summary>
    public int? Radius { get; }

    public double Breite { get; }

    public double Laenge { get; }

    public double Sued { get; }

    public double West { get; }

    public double Nord { get; }

    public double Ost { get; }

    public bool IstUmkreis => Radius is not null;

    public static Result<Ausschnitt> Umkreis(double radius, double breite, double laenge)
    {
        if (!double.IsFinite(radius) || radius < RadiusMin || radius > RadiusMax || !new Punkt(breite, laenge).Gueltig)
        {
            return Fehler.Validierung("geodaten.umkreis_ungueltig", "Ungültiger Umkreis (100 m bis 30 km).");
        }

        return new Ausschnitt((int)Math.Round(radius, MidpointRounding.AwayFromZero), R(breite), R(laenge), 0, 0, 0, 0);
    }

    public static Result<Ausschnitt> Rechteck(double sued, double west, double nord, double ost)
    {
        if (!new Punkt(sued, west).Gueltig || !new Punkt(nord, ost).Gueltig || sued >= nord || west >= ost || nord - sued > 1 || ost - west > 1.5)
        {
            return Fehler.Validierung("geodaten.ausschnitt_ungueltig", "Ungültiger Ausschnitt (höchstens 1° × 1,5°).");
        }

        return new Ausschnitt(null, 0, 0, R(sued), R(west), R(nord), R(ost));
    }

    /// <summary>Abfrage an Overpass; nur aus geprüften Parametern, nie frei vom Gerät.</summary>
    public string OverpassAbfrage =>
        "[out:json][timeout:25];way(" + (Radius is { } r ? $"around:{r},{F(Breite)},{F(Laenge)}" : $"{F(Sued)},{F(West)},{F(Nord)},{F(Ost)}")
        + ")[\"waterway\"~\"^(river|stream|canal)$\"];out geom;";

    /// <summary>Schlüssel im Zwischenspeicher (SHA-256 der Abfrage).</summary>
    public string Schluessel => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(OverpassAbfrage)));

    /// <summary>Begrenzendes Rechteck mit Rand in Metern.</summary>
    public (double Sued, double West, double Nord, double Ost) Begrenzung(double randMeter = 0)
    {
        var rand = randMeter / 111_320;
        if (Radius is { } r)
        {
            var dy = (r / 111_320.0) + rand;
            var dx = dy / Math.Max(0.01, Math.Cos(Breite * Math.PI / 180));
            return (Breite - dy, Laenge - dx, Breite + dy, Laenge + dx);
        }

        var randX = rand / Math.Max(0.01, Math.Cos((Sued + Nord) / 2 * Math.PI / 180));
        return (Sued - rand, West - randX, Nord + rand, Ost + randX);
    }

    public bool Enthaelt(Punkt p, double randMeter)
    {
        var (s, w, n, o) = Begrenzung(randMeter);
        return p.Breite >= s && p.Breite <= n && p.Laenge >= w && p.Laenge <= o;
    }

    private static double R(double x) => Math.Round(x, 5, MidpointRounding.AwayFromZero);

    private static string F(double x) => x.ToString("F5", CultureInfo.InvariantCulture);
}
