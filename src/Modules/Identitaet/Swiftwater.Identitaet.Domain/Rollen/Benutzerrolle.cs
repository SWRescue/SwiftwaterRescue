using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Domain.Rollen;

/// <summary>
/// Frei definierbare Benutzerrolle einer Organisation mit einer Auswahl an Rechten (BE-01). Die Rolle
/// Systemadministrator hat immer alle Rechte, auch künftige, und ist weder änderbar noch entfernbar (BE-03).
/// </summary>
public sealed class Benutzerrolle : Entity<Guid>, IMandantGebunden
{
    public const int NameMaxLaenge = 100;
    public const string SystemadministratorName = "Systemadministrator";

    private readonly List<string> _rechte = [];
    private readonly List<Guid> _aufbietbareGruppen = [];

    private Benutzerrolle(string name, bool istSystemadministrator)
        : base(Guid.CreateVersion7())
    {
        Name = name;
        IstSystemadministrator = istSystemadministrator;
    }

    // Für EF Core
    private Benutzerrolle()
        : base(Guid.Empty) => Name = null!;

    public MandantId TenantId { get; private set; }

    public string Name { get; private set; }

    public bool IstSystemadministrator { get; private set; }

    /// <summary>BE-05: bei neuen Benutzern vorausgewählt.</summary>
    public bool Vorausgewaehlt { get; private set; }

    /// <summary>Gespeicherte Rechte; beim Systemadministrator leer, er hat alle.</summary>
    public IReadOnlyList<string> Rechte => _rechte;

    public static Benutzerrolle Systemadministrator() => new(SystemadministratorName, istSystemadministrator: true);

    public static Result<Benutzerrolle> Anlegen(string? name, IEnumerable<string> rechte, bool vorausgewaehlt, IReadOnlySet<string> katalog)
    {
        var rolle = new Benutzerrolle(string.Empty, istSystemadministrator: false);
        var geaendert = rolle.Aendern(name, rechte, vorausgewaehlt, katalog);
        return geaendert.IstErfolg ? rolle : geaendert.Fehler;
    }

    public Result Aendern(string? name, IEnumerable<string> rechte, bool vorausgewaehlt, IReadOnlySet<string> katalog)
    {
        ArgumentNullException.ThrowIfNull(rechte);
        ArgumentNullException.ThrowIfNull(katalog);
        if (IstSystemadministrator)
        {
            return Fehler.Validierung("rolle.systemadministrator_fest", "Die Rolle Systemadministrator kann nicht geändert werden.");
        }

        var wert = name?.Trim() ?? string.Empty;
        if (wert.Length is 0 or > NameMaxLaenge)
        {
            return Fehler.Validierung("rolle.name_ungueltig", $"Der Name ist Pflicht und höchstens {NameMaxLaenge} Zeichen lang.");
        }

        var liste = rechte.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        var unbekannt = liste.FirstOrDefault(r => !katalog.Contains(r));
        if (unbekannt is not null)
        {
            return Fehler.Validierung("rolle.recht_unbekannt", $"Das Recht «{unbekannt}» gibt es nicht.");
        }

        Name = wert;
        Vorausgewaehlt = vorausgewaehlt;
        _rechte.Clear();
        _rechte.AddRange(liste);
        return Result.Erfolg();
    }

    /// <summary>EI-15: darf alle Einsatzgruppen und «Alle aufbietbaren Personen» aufbieten (Systemadministrator immer).</summary>
    public bool AlleGruppenAufbieten => IstSystemadministrator || AlleGruppen;

    /// <summary>Gespeicherte Wahl «alle Gruppen» (ohne Systemadministrator).</summary>
    public bool AlleGruppen { get; private set; }

    /// <summary>EI-15: Einsatzgruppen, die Personen mit dieser Rolle aufbieten dürfen.</summary>
    public IReadOnlyList<Guid> AufbietbareGruppen => _aufbietbareGruppen;

    /// <summary>Welche Einsatzgruppen die Rolle aufbieten darf (EI-15); beim Systemadministrator ohne Wirkung.</summary>
    public void AufgebotSetzen(bool alle, IEnumerable<Guid> gruppen)
    {
        ArgumentNullException.ThrowIfNull(gruppen);
        if (IstSystemadministrator)
        {
            return;
        }

        AlleGruppen = alle;
        _aufbietbareGruppen.Clear();
        if (!alle)
        {
            _aufbietbareGruppen.AddRange(gruppen.Distinct());
        }
    }

    /// <summary>Wirksame Rechte: beim Systemadministrator der ganze Katalog.</summary>
    public IEnumerable<string> WirksameRechte(IReadOnlySet<string> katalog) => IstSystemadministrator ? katalog : _rechte;
}
