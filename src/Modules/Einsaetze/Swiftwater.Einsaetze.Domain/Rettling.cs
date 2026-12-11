using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Domain;

/// <summary>
/// Vermisste oder gerettete Person (RE-01, RE-02). Ohne Namen zeigt die Oberfläche «Unbekannter Rettling» mit der
/// fortlaufenden Nummer.
/// </summary>
public sealed class Rettling : Entity<Guid>, IMandantGebunden
{
    public const int NameMaxLaenge = 100;
    public const int BeschreibungMaxLaenge = 1000;

    private Rettling(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Rettling()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public int Nummer { get; private set; }

    public string? Name { get; private set; }

    public string? Beschreibung { get; private set; }

    /// <summary>Fundort bzw. bekannter Standort.</summary>
    public double? Breite { get; private set; }

    public double? Laenge { get; private set; }

    public DateTimeOffset? Gerettet { get; private set; }

    public bool Entfernt { get; private set; }

    /// <summary>Gemeinsame Kennung in einem Einsatz mit Partnerorganisationen (PO-08); leer, solange nicht geteilt.</summary>
    public Guid? VerbundKennung { get; private set; }

    /// <summary>Vermisst, StandortBekannt oder Gerettet (RE-03).</summary>
    public string Stand => Gerettet is not null ? "Gerettet" : Breite is not null ? "StandortBekannt" : "Vermisst";

    public static Result<Rettling> Erfassen(Guid einsatzId, int nummer, string? name, string? beschreibung)
    {
        var rettling = new Rettling(Guid.CreateVersion7()) { EinsatzId = einsatzId, Nummer = nummer };
        var ergebnis = rettling.Aendern(name, beschreibung);
        return ergebnis.IstErfolg ? rettling : ergebnis.Fehler;
    }

    public Result Aendern(string? name, string? beschreibung)
    {
        if (!Pruefen.Optional(name, NameMaxLaenge, out var n) || !Pruefen.Optional(beschreibung, BeschreibungMaxLaenge, out var b))
        {
            return Fehler.Validierung("rettling.angaben_ungueltig", $"Name höchstens {NameMaxLaenge}, Beschreibung höchstens {BeschreibungMaxLaenge} Zeichen.");
        }

        Name = n;
        Beschreibung = b;
        return Result.Erfolg();
    }

    public Result FundortSetzen(double? breite, double? laenge)
    {
        if (!Pruefen.Koordinaten(breite, laenge))
        {
            return Fehler.Validierung("einsatz.standort_ungueltig", "Ungültiger Standort.");
        }

        Breite = breite;
        Laenge = laenge;
        return Result.Erfolg();
    }

    /// <summary>«Gerettet» melden oder zurücknehmen.</summary>
    public void GerettetSetzen(bool gerettet, DateTimeOffset jetzt) => Gerettet = gerettet ? Gerettet ?? jetzt : null;

    public void Entfernen() => Entfernt = true;

    /// <summary>Für den gemeinsamen Einsatz kennzeichnen; die erste Kennung bleibt.</summary>
    public Guid Teilen(Guid? kennung = null) => VerbundKennung ??= kennung ?? Id;

    /// <summary>Name durch «Rettling n» ersetzen, Beschreibung entfernen (Stufe «Personenangaben und Freitexte entfernen»).</summary>
    public void Anonymisieren()
    {
        Name = $"Rettling {Nummer}";
        Beschreibung = null;
    }
}
