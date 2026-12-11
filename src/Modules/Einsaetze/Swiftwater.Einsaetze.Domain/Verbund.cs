using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Domain;

/// <summary>Partner in einem gemeinsamen Einsatz aus Sicht der auslösenden Organisation (PO-05).</summary>
/// <param name="PartnerId">Vereinbarung mit dem Partner.</param>
/// <param name="Name">Name des Partners.</param>
/// <param name="EinsatzId">Verknüpfter Einsatz beim Partner, sobald er angelegt ist.</param>
/// <param name="Fehler">Fehlercode der letzten Anfrage oder null.</param>
/// <param name="Gruppen">Beim Partner aufgebotene Einsatzgruppen.</param>
/// <param name="Beendet">Der Partner hat seinen Einsatz beendet.</param>
public sealed record Verbundpartner(Guid PartnerId, string Name, string? EinsatzId, string? Fehler, IReadOnlyList<string> Gruppen, bool Beendet = false);

/// <summary>
/// Verknüpfung eines Einsatzes mit Einsätzen von Partnerorganisationen (PO-04 bis PO-09). Die auslösende Organisation
/// (Gastgeber) vermittelt zwischen allen (Stern); die übrigen kennen nur sie.
/// </summary>
public sealed class Verbund : Entity<Guid>, IMandantGebunden
{
    public const int NameMaxLaenge = 200;

    private List<Verbundpartner> _partner = [];
    private List<string> _beteiligte = [];

    private Verbund(Guid id)
        : base(id)
    {
        GastgeberName = string.Empty;
    }

    // Für EF Core
    private Verbund()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    /// <summary>Gemeinsame Kennung des Verbunds bei allen Beteiligten.</summary>
    public Guid Schluessel { get; private set; }

    /// <summary>Diese Organisation hat den gemeinsamen Einsatz ausgelöst.</summary>
    public bool Gastgeber { get; private set; }

    /// <summary>Beim Mitglied: Vereinbarung mit der auslösenden Organisation.</summary>
    public Guid? GastgeberPartnerId { get; private set; }

    /// <summary>Beim Mitglied: Name der auslösenden Organisation.</summary>
    public string GastgeberName { get; private set; }

    /// <summary>Beim Gastgeber: die Partner mit ihrem verknüpften Einsatz.</summary>
    public IReadOnlyList<Verbundpartner> Partner => _partner;

    /// <summary>Beim Mitglied: Namen der übrigen Organisationen (vom Gastgeber gemeldet).</summary>
    public IReadOnlyList<string> Beteiligte => _beteiligte;

    public DateTimeOffset? Beendet { get; private set; }

    public static Verbund AlsGastgeber(Guid einsatzId) =>
        new(Guid.CreateVersion7()) { EinsatzId = einsatzId, Schluessel = Guid.CreateVersion7(), Gastgeber = true };

    public static Verbund AlsMitglied(Guid einsatzId, Guid schluessel, Guid gastgeberPartnerId, string gastgeberName) =>
        new(Guid.CreateVersion7())
        {
            EinsatzId = einsatzId,
            Schluessel = schluessel,
            GastgeberPartnerId = gastgeberPartnerId,
            GastgeberName = Kuerzen(gastgeberName),
        };

    /// <summary>Ergebnis einer Anfrage an einen Partner festhalten (Gastgeber); Gruppen kommen dazu.</summary>
    public void PartnerSetzen(Guid partnerId, string name, string? einsatzId, string? fehler, IEnumerable<string> gruppen)
    {
        var alt = _partner.FirstOrDefault(p => p.PartnerId == partnerId);
        var alle = (alt?.Gruppen ?? []).Concat(gruppen).Distinct().ToList();
        var neu = new Verbundpartner(partnerId, Kuerzen(name), einsatzId ?? alt?.EinsatzId, fehler, alle, alt?.Beendet == true);
        _partner = [.. _partner.Where(p => p.PartnerId != partnerId), neu];
    }

    /// <summary>Der Partner hat seinen verknüpften Einsatz beendet (Gastgeber).</summary>
    public void PartnerBeendet(Guid partnerId) =>
        _partner = [.. _partner.Select(p => p.PartnerId == partnerId ? p with { Beendet = true } : p)];

    public bool HatPartner(Guid partnerId) => _partner.Any(p => p.PartnerId == partnerId && p.EinsatzId is not null);

    public void BeteiligteSetzen(IEnumerable<string> namen) =>
        _beteiligte = [.. namen.Select(Kuerzen).Where(n => n.Length > 0).Distinct().Take(50)];

    public void Beenden(DateTimeOffset jetzt) => Beendet ??= jetzt;

    private static string Kuerzen(string? text)
    {
        var t = text?.Trim() ?? string.Empty;
        return t.Length > NameMaxLaenge ? t[..NameMaxLaenge] : t;
    }
}

/// <summary>Nachricht im gemeinsamen Kanal (PO-09): bei allen Beteiligten gespeichert, ohne Benachrichtigung.</summary>
public sealed class Verbundnachricht : Entity<Guid>, IMandantGebunden
{
    public const int TextMaxLaenge = 2000;

    private Verbundnachricht(Guid id)
        : base(id)
    {
        Organisation = string.Empty;
        Name = string.Empty;
        Text = string.Empty;
    }

    // Für EF Core
    private Verbundnachricht()
        : this(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    /// <summary>Kennung der Nachricht bei allen Beteiligten (gegen doppeltes Speichern).</summary>
    public Guid Kennung { get; private set; }

    public string Organisation { get; private set; }

    public string Name { get; private set; }

    /// <summary>Sendende Person, wenn sie zu dieser Organisation gehört.</summary>
    public Guid? KontoId { get; private set; }

    public string Text { get; private set; }

    public DateTimeOffset Zeit { get; private set; }

    public static Result<Verbundnachricht> Neu(Guid einsatzId, Guid kennung, string organisation, string name, Guid? kontoId, string? text, DateTimeOffset zeit)
    {
        if (Pruefen.Pflicht(text, TextMaxLaenge) is not { } wert)
        {
            return Fehler.Validierung("nachricht.text_ungueltig", $"Der Text ist Pflicht und höchstens {TextMaxLaenge} Zeichen lang.");
        }

        return new Verbundnachricht(Guid.CreateVersion7())
        {
            EinsatzId = einsatzId,
            Kennung = kennung,
            Organisation = Kurz(organisation),
            Name = Kurz(name),
            KontoId = kontoId,
            Text = wert,
            Zeit = zeit,
        };
    }

    /// <summary>Anonymisierung (LO-07): Konto und Name durch Pseudonyme, Text bereinigt.</summary>
    public void Anonymisieren(Guid? kontoId, string name, string text)
    {
        KontoId = kontoId;
        Name = Kurz(name);
        Text = text.Length > TextMaxLaenge ? text[..TextMaxLaenge] : text;
    }

    private static string Kurz(string? text)
    {
        var t = text?.Trim() ?? string.Empty;
        return t.Length > Verbund.NameMaxLaenge ? t[..Verbund.NameMaxLaenge] : t;
    }
}
