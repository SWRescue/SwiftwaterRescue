using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Domain;

/// <summary>
/// Markierung (Punkt), Bereich oder Linie der Einsatzleitung im Einsatz (MB-01, MB-12, MB-13). Entfernte bleiben für
/// Log und Auswertung gespeichert.
/// </summary>
public sealed class Markierung : Entity<Guid>, IMandantGebunden
{
    public const int NameMaxLaenge = 80;
    public const string StandardFarbe = "#ff9f1c";

    private List<Koordinate> _punkte = [];

    private Markierung(Guid id)
        : base(id)
    {
    }

    // Für EF Core
    private Markierung()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Form Form { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Farbe { get; private set; } = StandardFarbe;

    /// <summary>Einsatzsymbol (nur bei Punkten).</summary>
    public string? Symbol { get; private set; }

    public IReadOnlyList<Koordinate> Punkte => _punkte;

    public Guid? ErstelltVon { get; private set; }

    public DateTimeOffset Erstellt { get; private set; }

    public DateTimeOffset? Entfernt { get; private set; }

    /// <summary>Aus einem Einsatzkonzept geladen (KZ-06).</summary>
    public Guid? KonzeptId { get; private set; }

    public Guid? KonzeptElementId { get; private set; }

    /// <summary>Posten eines Einsatzkonzepts: Spezialrolle als Auftrag (KZ-03).</summary>
    public Guid? AuftragRolleId { get; private set; }

    /// <summary>Setzt eine Markierung; ein Symbol gibt ohne Namen dessen Bezeichnung.</summary>
    public static Result<Markierung> Setzen(Guid einsatzId, Form form, string? name, string? farbe, Einsatzsymbol? symbol, IReadOnlyList<Koordinate>? punkte, Guid? kontoId, DateTimeOffset jetzt)
    {
        var geprueft = Geometrie.Pruefen(form, punkte);
        if (!geprueft.IstErfolg)
        {
            return geprueft.Fehler!;
        }

        if (symbol is not null && form != Form.Punkt)
        {
            return Fehler.Validierung("lage.symbol_nur_punkt", "Symbole gibt es nur bei Markierungen.");
        }

        var n = Texte.Kurz(name, NameMaxLaenge) ?? symbol?.Name;
        if (n is null)
        {
            return Fehler.Validierung("lage.name_fehlt", "Bezeichnung fehlt.");
        }

        return new Markierung(Guid.CreateVersion7())
        {
            EinsatzId = einsatzId,
            Form = form,
            Name = n.Length > NameMaxLaenge ? n[..NameMaxLaenge] : n,
            Farbe = Texte.Farbe(farbe) ?? StandardFarbe,
            Symbol = symbol?.Schluessel,
            _punkte = [.. geprueft.Wert],
            ErstelltVon = kontoId,
            Erstellt = jetzt,
        };
    }

    /// <summary>Herkunft aus einem Einsatzkonzept merken (KZ-06).</summary>
    public void AusKonzept(Guid konzeptId, Guid elementId, Guid? auftragRolleId)
    {
        KonzeptId = konzeptId;
        KonzeptElementId = elementId;
        AuftragRolleId = auftragRolleId;
    }

    public void Entfernen(DateTimeOffset jetzt) => Entfernt ??= jetzt;

    /// <summary>Konto gelöscht: Personenbezug entfernen.</summary>
    public void Anonymisieren() => ErstelltVon = null;
}
