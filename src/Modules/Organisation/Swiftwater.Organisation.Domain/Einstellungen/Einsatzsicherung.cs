using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Domain.Einstellungen;

/// <summary>
/// Vollständige Sicherung eines Einsatzes vor der ersten endgültigen Stufe der Anonymisierung (LO-23): ZIP mit allen
/// Daten des Einsatzes samt Namen, Standortverläufen und Aufnahmen. Bleibt bis zum endgültigen Löschen des Einsatzes;
/// nie Teil von Auszug oder Datenexport, nur über den Einsatzarchiv-Export zugänglich.
/// </summary>
public sealed class Einsatzsicherung : Entity<Guid>, IMandantGebunden, INichtExportiert
{
    private Einsatzsicherung()
        : base(Guid.CreateVersion7())
    {
        Daten = [];
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public DateTimeOffset Erstellt { get; private set; }

    /// <summary>ZIP wie beim Datenexport (je Tabelle JSON und CSV, Dateien, Standorte als GeoJSON).</summary>
    public byte[] Daten { get; private set; }

    public long Groesse { get; private set; }

    public static Einsatzsicherung Neu(Guid einsatzId, byte[] daten, DateTimeOffset jetzt) =>
        new() { EinsatzId = einsatzId, Daten = daten, Groesse = daten.LongLength, Erstellt = jetzt };
}
