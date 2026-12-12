using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Domain;

/// <summary>Zustände der Aufzeichnung eines Einsatzes (AR-02).</summary>
public static class Aufzeichnungszustand
{
    public const string Aus = "Aus";
    public const string Laeuft = "Laeuft";
    public const string Pausiert = "Pausiert";
}

/// <summary>Aktionen der Einsatzleitung an der Aufzeichnung (AR-02).</summary>
public static class Aufzeichnungsaktion
{
    public const string Start = "start";
    public const string Pause = "pause";
    public const string Fortsetzen = "fortsetzen";
    public const string Stopp = "stopp";

    public static IReadOnlyList<string> Alle { get; } = [Start, Pause, Fortsetzen, Stopp];
}

/// <summary>Arten aufgezeichneter Spuren (AR-03).</summary>
public static class Spurart
{
    public const string Person = "Person";
    public const string Rettling = "Rettling";
    public const string Helikopter = "Helikopter";
    public const string Fahrzeug = "Fahrzeug";
}

/// <summary>Ein aufgezeichneter Zeitraum (AR-04: Balken unter dem Zeitregler); offen, solange die Aufzeichnung läuft.</summary>
public sealed class Aufzeichnungsabschnitt : Entity<Guid>, IMandantGebunden
{
    private Aufzeichnungsabschnitt(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Aufzeichnungsabschnitt()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public DateTimeOffset Von { get; private set; }

    public DateTimeOffset? Bis { get; private set; }

    public static Aufzeichnungsabschnitt Beginnen(Guid einsatzId, DateTimeOffset jetzt) =>
        new(Guid.CreateVersion7()) { EinsatzId = einsatzId, Von = jetzt };

    public void Schliessen(DateTimeOffset jetzt) => Bis ??= jetzt < Von ? Von : jetzt;
}

/// <summary>
/// Ein aufgezeichneter Standort (AR-03): Standortmeldung einer Person, Fundort eines Rettlings oder Position eines
/// Helikopters. Nur gespeichert, solange die Aufzeichnung läuft.
/// </summary>
public sealed class Spurpunkt : Entity<long>, IMandantGebunden
{
    public const int BezugMaxLaenge = 40;
    public const int NameMaxLaenge = 60;

    private Spurpunkt()
        : base(0)
    {
        Art = string.Empty;
        Bezug = string.Empty;
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    /// <summary>Person, Rettling oder Helikopter (<see cref="Spurart"/>).</summary>
    public string Art { get; private set; }

    /// <summary>Konto, Rettling oder ICAO-Adresse.</summary>
    public string Bezug { get; private set; }

    /// <summary>Anzeigename bei Helikoptern (Rettungsname, Rufzeichen oder Kennzeichen).</summary>
    public string? Name { get; private set; }

    public DateTimeOffset Zeit { get; private set; }

    public double Breite { get; private set; }

    public double Laenge { get; private set; }

    public static Spurpunkt? Erfassen(Guid einsatzId, string art, string bezug, string? name, double breite, double laenge, DateTimeOffset zeit)
    {
        if (!Pruefen.Koordinaten(breite, laenge) || string.IsNullOrWhiteSpace(bezug))
        {
            return null;
        }

        return new Spurpunkt
        {
            EinsatzId = einsatzId,
            Art = art,
            Bezug = bezug.Length > BezugMaxLaenge ? bezug[..BezugMaxLaenge] : bezug,
            Name = name is { Length: > NameMaxLaenge } ? name[..NameMaxLaenge] : name,
            Zeit = zeit,
            Breite = breite,
            Laenge = laenge,
        };
    }

    /// <summary>Bezug durch ein Pseudonym ersetzen (Stufe «Replay pseudonymisieren»).</summary>
    public void BezugErsetzen(string bezug) => Bezug = bezug;
}
