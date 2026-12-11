using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Domain.Ausbildung;

/// <summary>Ausbildung bzw. Auffrischung einer Person in einer Fähigkeit (AU-02); es gilt der neuste Eintrag.</summary>
public sealed class Ausbildungseintrag : Entity<Guid>, IMandantGebunden
{
    public const int BemerkungMaxLaenge = 500;

    private Ausbildungseintrag(Guid kontoId, Guid faehigkeitId, DateOnly datum, string? bemerkung, bool selbstErfasst, Guid erfasstVon, DateTimeOffset jetzt)
        : base(Guid.CreateVersion7())
    {
        KontoId = kontoId;
        FaehigkeitId = faehigkeitId;
        Datum = datum;
        Bemerkung = bemerkung;
        SelbstErfasst = selbstErfasst;
        ErfasstVon = erfasstVon;
        ErfasstAm = jetzt;
    }

    // Für EF Core
    private Ausbildungseintrag()
        : base(Guid.Empty)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid KontoId { get; private set; }

    public Guid FaehigkeitId { get; private set; }

    public DateOnly Datum { get; private set; }

    public string? Bemerkung { get; private set; }

    /// <summary>Von der Person selbst erfasst; nur solche darf sie selbst wieder entfernen.</summary>
    public bool SelbstErfasst { get; private set; }

    public Guid ErfasstVon { get; private set; }

    public DateTimeOffset ErfasstAm { get; private set; }

    public static Result<Ausbildungseintrag> Erfassen(
        Guid kontoId, Faehigkeit faehigkeit, DateOnly datum, string? bemerkung, Guid erfasstVon, DateTimeOffset jetzt)
    {
        ArgumentNullException.ThrowIfNull(faehigkeit);
        if (!faehigkeit.Aktiv)
        {
            return Fehler.Konflikt("ausbildung.faehigkeit_inaktiv", "Die Fähigkeit ist deaktiviert.");
        }

        if (datum > DateOnly.FromDateTime(jetzt.UtcDateTime).AddDays(1))
        {
            return Fehler.Validierung("ausbildung.datum_zukunft", "Das Datum darf nicht in der Zukunft liegen.");
        }

        var text = string.IsNullOrWhiteSpace(bemerkung) ? null : bemerkung.Trim();
        if (text?.Length > BemerkungMaxLaenge)
        {
            return Fehler.Validierung("ausbildung.bemerkung_zu_lang", $"Die Bemerkung ist höchstens {BemerkungMaxLaenge} Zeichen lang.");
        }

        return new Ausbildungseintrag(kontoId, faehigkeit.Id, datum, text, kontoId == erfasstVon, erfasstVon, jetzt);
    }
}
