using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Domain;

/// <summary>
/// Eintrag im Einsatzlog. <see cref="Art"/> ist ein fester Schlüssel (z. B. «annahme»), <see cref="Daten"/> JSON mit
/// den Angaben; den Text setzt die Oberfläche in der Sprache der lesenden Person zusammen.
/// </summary>
public sealed class Logeintrag : Entity<long>, IMandantGebunden
{
    public const int DatenMaxLaenge = 4000;

    private Logeintrag()
        : base(0)
    {
        Art = string.Empty;
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public DateTimeOffset Zeit { get; private set; }

    /// <summary>Wer es ausgelöst hat; null bei Automatik.</summary>
    public Guid? KontoId { get; private set; }

    public string Art { get; private set; }

    public string? Daten { get; private set; }

    public static Logeintrag Schreiben(Guid einsatzId, DateTimeOffset zeit, Guid? kontoId, string art, string? daten) =>
        new()
        {
            EinsatzId = einsatzId,
            Zeit = zeit,
            KontoId = kontoId,
            Art = art,
            Daten = daten is { Length: > DatenMaxLaenge } ? daten[..DatenMaxLaenge] : daten,
        };

    /// <summary>Konto durch Pseudonym und Angaben durch anonymisierte ersetzen (LO-07).</summary>
    public void Anonymisieren(Guid? kontoId, string? daten)
    {
        KontoId = kontoId;
        Daten = daten is { Length: > DatenMaxLaenge } ? daten[..DatenMaxLaenge] : daten;
    }
}
