using System.Globalization;
using System.Text.RegularExpressions;
using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Domain;

/// <summary>Art einer Zeile der abgesuchten Strecken.</summary>
public enum Absucheart
{
    /// <summary>Standortmeldung, gerundet auf das Raster.</summary>
    Standort,

    /// <summary>Abschnitt, von der Einsatzleitung von Hand markiert.</summary>
    Abschnitt,
}

/// <summary>
/// Grundlage der abgesuchten Strecken (SG-20, SG-22): besuchte Rasterzellen aus Standortmeldungen und von Hand
/// markierte Abschnitte. Der Server kennt das Gewässernetz nicht; die Abdeckung rechnet das Gerät (ADR 0020).
/// Eine Zeile je Einsatz, Art und Schlüssel.
/// </summary>
public sealed partial class Absuche : Entity<Guid>, IMandantGebunden
{
    /// <summary>Dezimalstellen des Rasters (ca. 11 m Nord-Süd).</summary>
    public const int Raster = 4;

    /// <summary>Ungenauere Standortmeldungen (Meter) zählen nicht.</summary>
    public const double MaxGenauigkeit = 50;

    /// <summary>Abschnitte je Markierung.</summary>
    public const int MaxAbschnitte = 5000;

    public const int SchluesselMaxLaenge = 64;

    private Absuche(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Absuche()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Absucheart Art { get; private set; }

    /// <summary>Rasterzelle «Breite,Länge» bzw. Abschnitt «OSM-Weg-ID:Nummer».</summary>
    public string Schluessel { get; private set; } = string.Empty;

    public double? Breite { get; private set; }

    public double? Laenge { get; private set; }

    /// <summary>Letzte Meldung in der Zelle bzw. Zeitpunkt der Markierung.</summary>
    public DateTimeOffset Zeit { get; private set; }

    /// <summary>Wer zuletzt; null nach dem Löschen des Kontos.</summary>
    public Guid? KontoId { get; private set; }

    /// <summary>Abschnitt abgesucht (true) oder auf «nicht abgesucht» zurückgesetzt (false); Standorte immer true.</summary>
    public bool Abgesucht { get; private set; } = true;

    /// <summary>Zählt die Meldung? Nicht von Hand gesetzt, genau genug, gültig.</summary>
    public static bool Zaehlt(double breite, double laenge, double? genauigkeit, bool manuell) =>
        !manuell && genauigkeit is not > MaxGenauigkeit && new Koordinate(breite, laenge).Gueltig && !(breite == 0 && laenge == 0);

    /// <summary>Rasterzelle einer Standortmeldung.</summary>
    public static (string Schluessel, double Breite, double Laenge) Zelle(double breite, double laenge)
    {
        var b = Math.Round(breite, Raster, MidpointRounding.AwayFromZero);
        var l = Math.Round(laenge, Raster, MidpointRounding.AwayFromZero);
        return (string.Create(CultureInfo.InvariantCulture, $"{b:F4},{l:F4}"), b, l);
    }

    public static bool AbschnittGueltig(string? schluessel) => schluessel is not null && AbschnittMuster().IsMatch(schluessel);

    public static Absuche Standort(Guid einsatzId, double breite, double laenge, Guid kontoId, DateTimeOffset jetzt)
    {
        var (s, b, l) = Zelle(breite, laenge);
        return new Absuche(Guid.CreateVersion7()) { EinsatzId = einsatzId, Art = Absucheart.Standort, Schluessel = s, Breite = b, Laenge = l, Zeit = jetzt, KontoId = kontoId };
    }

    public static Absuche Abschnitt(Guid einsatzId, string schluessel, bool abgesucht, Guid kontoId, DateTimeOffset jetzt) =>
        new(Guid.CreateVersion7()) { EinsatzId = einsatzId, Art = Absucheart.Abschnitt, Schluessel = schluessel, Zeit = jetzt, KontoId = kontoId, Abgesucht = abgesucht };

    public void Aktualisieren(bool abgesucht, Guid kontoId, DateTimeOffset jetzt)
    {
        Abgesucht = Art == Absucheart.Standort || abgesucht;
        KontoId = kontoId;
        Zeit = jetzt;
    }

    public void Anonymisieren() => KontoId = null;

    [GeneratedRegex(@"^-?\d{1,19}:\d{1,6}$")]
    private static partial Regex AbschnittMuster();
}
