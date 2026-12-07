using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Domain.Gruppen;

/// <summary>
/// Einsatzgruppe einer Organisation mit Name, Farbe und Mitgliedern (EI-13). Deaktivierte Gruppen bleiben für
/// bisherige Einsätze erhalten; löschen geht nur, solange kein Einsatz sie verwendet (ab Etappe 4 geprüft).
/// </summary>
public sealed class Einsatzgruppe : Entity<Guid>, IMandantGebunden
{
    public const int NameMaxLaenge = 100;

    private readonly List<Guid> _mitglieder = [];

    private Einsatzgruppe(string name, string farbe)
        : base(Guid.CreateVersion7())
    {
        Name = name;
        Farbe = farbe;
        Aktiv = true;
        FarbeBeimNamen = true;
    }

    // Für EF Core
    private Einsatzgruppe()
        : base(Guid.Empty)
    {
        Name = null!;
        Farbe = null!;
    }

    public MandantId TenantId { get; private set; }

    public string Name { get; private set; }

    /// <summary>Farbe als <c>#rrggbb</c>.</summary>
    public string Farbe { get; private set; }

    /// <summary>EI-24: Farbpunkt beim Namen der Mitglieder in der Verwaltung (Standard an).</summary>
    public bool FarbeBeimNamen { get; private set; }

    public bool Aktiv { get; private set; }

    /// <summary>Konten der Mitglieder.</summary>
    public IReadOnlyList<Guid> Mitglieder => _mitglieder;

    public static Result<Einsatzgruppe> Anlegen(string? name, string farbe, bool farbeBeimNamen, IEnumerable<Guid> mitglieder)
    {
        var gruppe = new Einsatzgruppe(string.Empty, farbe);
        var ergebnis = gruppe.Aendern(name, farbe, farbeBeimNamen, gruppe.Aktiv, mitglieder);
        return ergebnis.IstErfolg ? gruppe : ergebnis.Fehler;
    }

    public Result Aendern(string? name, string? farbe, bool farbeBeimNamen, bool aktiv, IEnumerable<Guid> mitglieder)
    {
        ArgumentNullException.ThrowIfNull(mitglieder);
        var wert = name?.Trim() ?? string.Empty;
        if (wert.Length is 0 or > NameMaxLaenge)
        {
            return Fehler.Validierung("gruppe.name_ungueltig", $"Der Name ist Pflicht und höchstens {NameMaxLaenge} Zeichen lang.");
        }

        if (!Domain.Farbe.IstGueltig(farbe))
        {
            return Fehler.Validierung("gruppe.farbe_ungueltig", "Die Farbe muss als #rrggbb angegeben sein.");
        }

        Name = wert;
        Farbe = farbe!.ToLowerInvariant();
        FarbeBeimNamen = farbeBeimNamen;
        Aktiv = aktiv;
        _mitglieder.Clear();
        _mitglieder.AddRange(mitglieder.Distinct());
        return Result.Erfolg();
    }

    /// <summary>Person verlässt die Organisation endgültig (gelöscht).</summary>
    public void MitgliedEntfernen(Guid kontoId) => _mitglieder.Remove(kontoId);
}
