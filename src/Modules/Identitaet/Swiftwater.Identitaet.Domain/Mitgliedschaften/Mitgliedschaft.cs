using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Domain.Mitgliedschaften;

public enum MitgliedschaftStatus
{
    /// <summary>Ein bestehendes Konto wurde eingeladen und hat noch nicht angenommen.</summary>
    Eingeladen = 1,

    Aktiv = 2,

    /// <summary>BE-06: deaktiviert, kein Zugriff auf die Organisation; Daten bleiben, reaktivierbar.</summary>
    Deaktiviert = 3,
}

/// <summary>
/// Zugehörigkeit eines Kontos zu einer Organisation. Liegt im Katalog (gemeinsame Datenbank), damit die
/// Mandantenwahl alle Organisationen eines Kontos findet, auch solche mit eigener Datenbank. Rollen der
/// Mitgliedschaft liegen beim Mandanten (<c>Rollenzuweisung</c>).
/// </summary>
[Mandantenuebergreifend("Verzeichnis der Organisationen eines Kontos; Grundlage der Mandantenwahl")]
public sealed class Mitgliedschaft : Entity<Guid>
{
    private Mitgliedschaft(KontoId kontoId, MandantId mandantId, MitgliedschaftStatus status, DateTimeOffset jetzt)
        : base(Guid.CreateVersion7())
    {
        KontoId = kontoId;
        MandantId = mandantId;
        Status = status;
        ErstelltAm = jetzt;
    }

    // Für EF Core
    private Mitgliedschaft()
        : base(Guid.Empty)
    {
    }

    public KontoId KontoId { get; private set; }

    public MandantId MandantId { get; private set; }

    public MitgliedschaftStatus Status { get; private set; }

    public DateTimeOffset ErstelltAm { get; private set; }

    public bool IstAktiv => Status == MitgliedschaftStatus.Aktiv;

    /// <summary>Neues Konto: sofort aktiv.</summary>
    public static Mitgliedschaft Aktiv(KontoId kontoId, MandantId mandantId, DateTimeOffset jetzt) =>
        new(kontoId, mandantId, MitgliedschaftStatus.Aktiv, jetzt);

    /// <summary>
    /// Bestehendes Konto: Die Person muss annehmen. Erst danach dürfen Administratoren der Organisation
    /// ihr Passwort zurücksetzen; sonst könnte eine Organisation fremde Konten übernehmen.
    /// </summary>
    public static Mitgliedschaft Einladung(KontoId kontoId, MandantId mandantId, DateTimeOffset jetzt) =>
        new(kontoId, mandantId, MitgliedschaftStatus.Eingeladen, jetzt);

    public void Annehmen() => Status = MitgliedschaftStatus.Aktiv;

    public DateTimeOffset? DeaktiviertAm { get; private set; }

    /// <summary>BE-06: Zugriff auf die Organisation entziehen; eine offene Einladung bleibt eine Einladung.</summary>
    public void Deaktivieren(DateTimeOffset jetzt)
    {
        if (Status == MitgliedschaftStatus.Aktiv)
        {
            Status = MitgliedschaftStatus.Deaktiviert;
            DeaktiviertAm = jetzt;
        }
    }

    public void Reaktivieren()
    {
        if (Status == MitgliedschaftStatus.Deaktiviert)
        {
            Status = MitgliedschaftStatus.Aktiv;
            DeaktiviertAm = null;
        }
    }
}
