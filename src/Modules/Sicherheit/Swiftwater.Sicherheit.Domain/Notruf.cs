using Swiftwater.SharedKernel;

namespace Swiftwater.Sicherheit.Domain;

/// <summary>Notruf einer Einsatzkraft (SO-01 bis SO-05).</summary>
public sealed class Notruf : Entity<Guid>, IMandantGebunden
{
    private Notruf(Guid id, Guid einsatzId, Guid kontoId, DateTimeOffset ausgeloest, double? breite, double? laenge, bool automatisch)
        : base(id)
    {
        EinsatzId = einsatzId;
        KontoId = kontoId;
        Ausgeloest = ausgeloest;
        Breite = breite;
        Laenge = laenge;
        Automatisch = automatisch;
    }

    // Für EF Core
    private Notruf()
        : this(Guid.Empty, Guid.Empty, Guid.Empty, default, null, null, false)
    {
    }

    public MandantId TenantId { get; private set; }

    public Guid EinsatzId { get; private set; }

    public Guid KontoId { get; private set; }

    public DateTimeOffset Ausgeloest { get; private set; }

    public double? Breite { get; private set; }

    public double? Laenge { get; private set; }

    /// <summary>Vom Totmann ausgelöst (TM-04).</summary>
    public bool Automatisch { get; private set; }

    /// <summary>Erste Person, die quittiert hat.</summary>
    public Guid? QuittiertVon { get; private set; }

    public DateTimeOffset? Quittiert { get; private set; }

    public DateTimeOffset? Beendet { get; private set; }

    public Guid? BeendetVon { get; private set; }

    public bool Laeuft => Beendet is null;

    public static Result<Notruf> Ausloesen(Guid einsatzId, Guid kontoId, double? breite, double? laenge, DateTimeOffset jetzt, bool automatisch = false)
    {
        if (breite is not null != laenge is not null || (breite is { } b && (b is < -90 or > 90 || laenge is < -180 or > 180)))
        {
            return Fehler.Validierung("sicherheit.ort", "Ungültiger Standort.");
        }

        return new Notruf(Guid.CreateVersion7(), einsatzId, kontoId, jetzt, breite, laenge, automatisch);
    }

    /// <summary>Quittieren; nicht der eigene. Gibt true, wenn es die erste Quittung ist.</summary>
    public Result<bool> Quittieren(Guid kontoId, DateTimeOffset jetzt)
    {
        if (!Laeuft)
        {
            return Fehler.Konflikt("sicherheit.notruf_beendet", "Der Notruf ist bereits beendet.");
        }

        if (kontoId == KontoId)
        {
            return Fehler.Validierung("sicherheit.notruf_eigener", "Den eigenen Notruf kann man nicht quittieren.");
        }

        if (QuittiertVon is not null)
        {
            return false;
        }

        QuittiertVon = kontoId;
        Quittiert = jetzt;
        return true;
    }

    /// <summary>Beenden; <paramref name="kontoId"/> leer = automatisch (Austritt, Einsatzende).</summary>
    public bool Beenden(Guid? kontoId, DateTimeOffset jetzt)
    {
        if (!Laeuft)
        {
            return false;
        }

        Beendet = jetzt;
        BeendetVon = kontoId;
        return true;
    }
}
