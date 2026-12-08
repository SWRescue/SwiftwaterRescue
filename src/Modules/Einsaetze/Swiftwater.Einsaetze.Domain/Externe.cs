using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Domain;

/// <summary>Einsatzkraft ohne App-Konto mit festem Standort, z. B. Posten einer anderen Organisation (EX-01).</summary>
public sealed class Externe : Entity<Guid>, IMandantGebunden
{
    public const int NameMaxLaenge = 100;
    public const int BeschreibungMaxLaenge = 500;
    public const int KuerzelMaxLaenge = 6;
    public const string StandardFarbe = "#6c757d";

    private Externe(Guid id)
        : base(id)
    {
        Name = string.Empty;
        Farbe = StandardFarbe;
    }

    // Für EF Core
    private Externe()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public string Name { get; private set; }

    public string? Beschreibung { get; private set; }

    public Guid? SpezialrolleId { get; private set; }

    public string? Kuerzel { get; private set; }

    public string Farbe { get; private set; }

    public double? Breite { get; private set; }

    public double? Laenge { get; private set; }

    public bool Entfernt { get; private set; }

    public static Result<Externe> Erfassen(Guid einsatzId, ExterneAngaben angaben)
    {
        var externe = new Externe(Guid.CreateVersion7()) { EinsatzId = einsatzId };
        var ergebnis = externe.Aendern(angaben);
        return ergebnis.IstErfolg ? externe : ergebnis.Fehler;
    }

    public Result Aendern(ExterneAngaben angaben)
    {
        ArgumentNullException.ThrowIfNull(angaben);
        if (Pruefen.Pflicht(angaben.Name, NameMaxLaenge) is not { } name)
        {
            return Fehler.Validierung("externe.name_ungueltig", $"Der Name ist Pflicht und höchstens {NameMaxLaenge} Zeichen lang.");
        }

        if (!Pruefen.Optional(angaben.Beschreibung, BeschreibungMaxLaenge, out var beschreibung) || !Pruefen.Optional(angaben.Kuerzel, KuerzelMaxLaenge, out var kuerzel))
        {
            return Fehler.Validierung("externe.angaben_ungueltig", $"Beschreibung höchstens {BeschreibungMaxLaenge}, Kürzel höchstens {KuerzelMaxLaenge} Zeichen.");
        }

        if (!Pruefen.Koordinaten(angaben.Breite, angaben.Laenge))
        {
            return Fehler.Validierung("einsatz.standort_ungueltig", "Ungültiger Standort.");
        }

        var farbe = string.IsNullOrWhiteSpace(angaben.Farbe) ? StandardFarbe : Pruefen.Farbe(angaben.Farbe);
        if (farbe is null)
        {
            return Fehler.Validierung("externe.farbe_ungueltig", "Die Farbe muss die Form #rrggbb haben.");
        }

        Name = name;
        Beschreibung = beschreibung;
        Kuerzel = kuerzel;
        Farbe = farbe;
        SpezialrolleId = angaben.SpezialrolleId;
        Breite = angaben.Breite;
        Laenge = angaben.Laenge;
        return Result.Erfolg();
    }

    public void Entfernen() => Entfernt = true;

    /// <summary>Name durch eine Bezeichnung ersetzen, Beschreibung entfernen (Stufe «Personenangaben und Freitexte entfernen»).</summary>
    public void Anonymisieren(string bezeichnung)
    {
        Name = bezeichnung;
        Beschreibung = null;
    }
}

/// <summary>Angaben zu einer externen Einsatzkraft.</summary>
public sealed record ExterneAngaben(string? Name, string? Beschreibung, Guid? SpezialrolleId, string? Kuerzel, string? Farbe, double? Breite, double? Laenge);
